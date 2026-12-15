using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.MasterData;
using PartsFlow.Domain.Purchasing;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record PoItemInput(long PartId, decimal Qty, decimal UnitPrice, decimal TaxRate = 13m);

public record CreatePoInput(long SupplierId, long? WarehouseId = null, long? BuyerId = null,
    DateOnly? OrderDate = null, DateOnly? ExpectedAt = null, string? Remark = null,
    List<PoItemInput> Items = null!);

public record ReceiveLineInput(long ItemId, decimal Qty, List<string>? SerialNos = null);

public record ReceiveInput(long OperatorId, List<ReceiveLineInput> Receives = null!);

public record PurchaseOrderDto(long Id, string PoNo, string Status, long SupplierId, string SupplierName,
    long WarehouseId, string WarehouseName, DateOnly OrderDate, DateOnly? ExpectedAt, decimal OrderAmount,
    decimal ReceivedAmount, string? Remark, DateTime CreatedAt, List<PoItemDto> Items,
    decimal OrderTaxAmount = 0m);

public record PoItemDto(long Id, long TempKey, long PartId, string PartName, string Unit, bool SerialManaged,
    decimal Qty, decimal UnitPrice, decimal ReceivedQty, decimal TaxRate = 13m);

public class PurchaseAppService(
    IPurchaseOrderRepository poRepo, IPartRepository partRepo, IStockRepository stockRepo,
    IMasterDataRepository masterRepo, IUnitOfWork uow, HardRulesAppService hard)
{
    public async Task<PurchaseOrderDto> CreateAsync(CreatePoInput input, CancellationToken ct = default)
    {
        var warehouseId = input.WarehouseId ?? await stockRepo.GetDefaultWarehouseIdAsync(ct)
            ?? throw new DomainException("未指定入库仓且无默认仓");
        _ = await masterRepo.GetSupplierAsync(input.SupplierId, ct)
            ?? throw new DomainException($"供应商 {input.SupplierId} 不存在");
        if (input.Items is null or { Count: 0 })
            throw new DomainException("采购单至少一条明细");
        var poNo = await poRepo.NextPoNoAsync(ct);
        var po = PurchaseOrder.Create(poNo, input.SupplierId, warehouseId, input.BuyerId,
            input.OrderDate ?? DateOnly.FromDateTime(DateTime.Now), input.ExpectedAt);
        po.Remark = input.Remark;
        foreach (var i in input.Items)
            po.AddItem(i.PartId, i.Qty, i.UnitPrice, i.TaxRate);
        await poRepo.AddAsync(po, ct);
        await uow.SaveChangesAsync(ct);
        return await ToDtoAsync(po, ct);
    }

    public async Task<PurchaseOrderDto> ConfirmAsync(long id, CancellationToken ct = default)
    {
        var po = await LoadAsync(id, ct);
        po.Confirm();
        await uow.SaveChangesAsync(ct);
        return await ToDtoAsync(po, ct);
    }

    public async Task<PurchaseOrderDto> CancelAsync(long id, CancellationToken ct = default)
    {
        var po = await LoadAsync(id, ct);
        po.Cancel();
        await uow.SaveChangesAsync(ct);
        return await ToDtoAsync(po, ct);
    }

    public async Task<PurchaseOrderDto> ReceiveAsync(long id, ReceiveInput input, CancellationToken ct = default)
    {
        var po = await LoadAsync(id, ct);
        await hard.EnsureWarehouseNotFrozenAsync(po.WarehouseId, ct);
        var serialTxnPairs = new List<(PartSerial Serial, StockTxn Txn)>();
        foreach (var r in input.Receives ?? new List<ReceiveLineInput>())
        {
            var item = po.ReceiveLine(r.ItemId, r.Qty);
            var part = await partRepo.GetByIdAsync(item.PartId, ct)
                ?? throw new DomainException($"配件 {item.PartId} 不存在");
            if (part.BatchManaged)
                throw new DomainException($"{part.Name} 为批次管理配件，请走到货验收→采购入库单流程登记批次");

            var stock = await GetOrCreateStockAsync(po.WarehouseId, item.PartId, ct);

            if (part.SerialManaged)
            {
                // 序列号件：逐件登记，单件实际成本
                var serialNos = r.SerialNos ?? new List<string>();
                if (serialNos.Count != (int)r.Qty)
                    throw new DomainException($"序列号件收货必须逐件提供序列号（需{r.Qty}个）");
                foreach (var sn in serialNos)
                {
                    if (await stockRepo.GetSerialAsync(item.PartId, sn, ct) is not null)
                        throw new DomainException($"序列号 {sn} 已登记过");
                    var serial = PartSerial.Register(item.PartId, sn, po.WarehouseId, item.UnitPrice);
                    stock.ApplySerialInbound(item.UnitPrice);
                    await stockRepo.AddSerialAsync(serial, ct);
                    var txn = StockTxn.Create(StockTxnType.PurchaseIn, item.PartId,
                        po.WarehouseId, 1, item.UnitPrice, input.OperatorId,
                        "purchase_order", po.Id, item.Id, sn, $"采购入库 {po.PoNo}");
                    await stockRepo.AddTxnAsync(txn, ct);
                    serialTxnPairs.Add((serial, txn));
                }
            }
            else
            {
                stock.ApplyInbound(r.Qty, item.UnitPrice);
                await stockRepo.AddTxnAsync(StockTxn.Create(StockTxnType.PurchaseIn, item.PartId,
                    po.WarehouseId, r.Qty, item.UnitPrice, input.OperatorId,
                    "purchase_order", po.Id, item.Id, null, $"采购入库 {po.PoNo}"), ct);
            }
        }
        await uow.SaveChangesAsync(ct);
        foreach (var (serial, txn) in serialTxnPairs)
            serial.InTxnId = txn.Id;
        if (serialTxnPairs.Count > 0)
            await uow.SaveChangesAsync(ct);
        return await ToDtoAsync(po, ct);
    }

    public async Task<PurchaseOrderDto?> GetAsync(long id, CancellationToken ct = default)
    {
        var po = await poRepo.GetWithItemsAsync(id, ct);
        return po is null ? null : await ToDtoAsync(po, ct);
    }

    private async Task<Stock> GetOrCreateStockAsync(long warehouseId, long partId, CancellationToken ct)
    {
        var stock = await stockRepo.GetAsync(warehouseId, partId, ct);
        if (stock is null)
        {
            stock = Stock.Create(warehouseId, partId);
            await stockRepo.AddAsync(stock, ct);
        }
        return stock;
    }

    private async Task<PurchaseOrder> LoadAsync(long id, CancellationToken ct) =>
        await poRepo.GetWithItemsAsync(id, ct) ?? throw new DomainException($"采购单 {id} 不存在");

    private async Task<PurchaseOrderDto> ToDtoAsync(PurchaseOrder po, CancellationToken ct)
    {
        var supplier = await masterRepo.GetSupplierAsync(po.SupplierId, ct);
        var warehouse = await masterRepo.GetWarehouseAsync(po.WarehouseId, ct);
        var items = new List<PoItemDto>();
        foreach (var i in po.Items)
        {
            var part = await partRepo.GetByIdAsync(i.PartId, ct);
            items.Add(new PoItemDto(i.Id, i.TempKey, i.PartId, part?.Name ?? $"#{i.PartId}",
                part?.Unit ?? "", part?.SerialManaged ?? false, i.Qty, i.UnitPrice, i.ReceivedQty, i.TaxRate));
        }
        return new PurchaseOrderDto(po.Id, po.PoNo, WorkOrder.Db(po.Status), po.SupplierId,
            supplier?.Name ?? $"#{po.SupplierId}", po.WarehouseId, warehouse?.Name ?? $"#{po.WarehouseId}",
            po.OrderDate, po.ExpectedAt, po.OrderAmount, po.ReceivedAmount, po.Remark, po.CreatedAt, items,
            po.OrderTaxAmount);
    }
}
