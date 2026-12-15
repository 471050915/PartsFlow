using System.Text.Json;
using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.Inventory;
using PartsFlow.Domain.SalesOrders;
using PartsFlow.Domain.WorkOrders;

namespace PartsFlow.Application.Services;

public record SoItemInput(long PartId, decimal Qty, decimal UnitPrice, string? OeNo = null,
    string? QualityGrade = null, decimal DiscountRate = 100m, List<string>? SerialNos = null);

public record CreateSoInput(string SoType, long CustomerId, long WarehouseId, long? SalesmanId = null,
    decimal DiscountAmount = 0m, string? Remark = null, List<SoItemInput> Items = null!);

public record SoItemDto(long Id, long PartId, string PartName, string? OeNo, string? QualityGrade,
    decimal Qty, decimal UnitPrice, decimal DiscountRate, decimal LineAmount, string? SerialNos,
    decimal ReturnedQty = 0m);

public record SalesOrderDto(long Id, string SoNo, string SoType, long CustomerId, long WarehouseId,
    string Status, long? SalesmanId, decimal GrossAmount, decimal DiscountAmount, decimal TotalAmount,
    string? Remark, long? SettlementId, List<SoItemDto> Items);

public record ShipResultDto(string SoNo, string Status, List<StockMoveDto> Moves);

public class SalesOrderAppService(
    ISalesOrderRepository soRepo, IPartRepository partRepo, IStockRepository stockRepo, IUnitOfWork uow,
    HardRulesAppService hard)
{
    public async Task<SalesOrderDto> CreateAsync(CreateSoInput input, CancellationToken ct = default)
    {
        if (!Enum.TryParse<SalesOrderType>(QuotationAppService.Normalize(input.SoType), out var type))
            throw new DomainException($"未知销售单类型：{input.SoType}");
        if (input.Items is null or { Count: 0 }) throw new DomainException("销售单至少一条明细");
        if (input.DiscountAmount < 0) throw new DomainException("优惠金额不能为负");

        var soNo = await soRepo.NextSoNoAsync(ct);
        var so = SalesOrder.Create(soNo, type, input.CustomerId, input.WarehouseId, input.SalesmanId);
        so.DiscountAmount = input.DiscountAmount;
        so.Remark = input.Remark;
        foreach (var i in input.Items)
        {
            var part = await partRepo.GetByIdAsync(i.PartId, ct)
                ?? throw new DomainException($"配件 {i.PartId} 不存在");
            var item = so.AddItem(i.PartId, part.Name, i.Qty, i.UnitPrice, i.OeNo,
                i.QualityGrade ?? part.QualityGrade, i.DiscountRate);
            if (i.SerialNos is { Count: > 0 })
                item.SerialNos = JsonSerializer.Serialize(i.SerialNos);
        }
        await soRepo.AddAsync(so, ct);
        await uow.SaveChangesAsync(ct);
        return ToDto(so);
    }

    public async Task<SalesOrderDto?> GetAsync(long id, CancellationToken ct = default) =>
        await soRepo.GetWithItemsAsync(id, ct) is { } so ? ToDto(so) : null;

    public async Task<SalesOrderDto> ConfirmAsync(long id, CancellationToken ct = default)
    {
        var so = await LoadAsync(id, ct);
        so.Confirm();
        await uow.SaveChangesAsync(ct);
        return ToDto(so);
    }

    public async Task<ShipResultDto> ShipAsync(long id, long operatorId, CancellationToken ct = default)
    {
        var so = await LoadAsync(id, ct);
        await hard.EnsureWarehouseNotFrozenAsync(so.WarehouseId, ct);
        var moves = new List<StockMoveDto>();
        var serialTxns = new List<(PartSerial Serial, StockTxn Txn)>();

        foreach (var item in so.Items)
        {
            var part = await partRepo.GetByIdAsync(item.PartId, ct)
                ?? throw new DomainException($"配件 {item.PartId} 不存在");
            var stock = await stockRepo.GetAsync(so.WarehouseId, item.PartId, ct)
                ?? throw new DomainException($"仓库 {so.WarehouseId} 无配件 {part.Name} 的库存记录");

            if (part.SerialManaged)
            {
                if (item.Qty != Math.Floor(item.Qty))
                    throw new DomainException($"{part.Name} 为序列号件，数量必须为整数");
                var serialNos = string.IsNullOrEmpty(item.SerialNos)
                    ? new List<string>()
                    : JsonSerializer.Deserialize<List<string>>(item.SerialNos) ?? new List<string>();
                if (serialNos.Count != (int)item.Qty)
                    throw new DomainException($"{part.Name} 需登记 {item.Qty} 个序列号（当前 {serialNos.Count} 个）");
                foreach (var no in serialNos)
                {
                    var serial = await stockRepo.GetSerialAsync(item.PartId, no, ct)
                        ?? throw new DomainException($"序列号 {no} 未登记");
                    if (serial.Status != SerialStatus.InStock)
                        throw new DomainException($"序列号 {no} 不在库（{WorkOrder.Db(serial.Status)}）");
                    serial.MarkOut(SerialStatus.Sold);
                    stock.ApplySerialOutbound(serial.CostPrice);
                    var txn = StockTxn.Create(StockTxnType.SaleOut, item.PartId, so.WarehouseId, -1,
                        serial.CostPrice, operatorId, "sales_order", so.Id, item.Id, no, $"销售出库 {so.SoNo}");
                    await stockRepo.AddTxnAsync(txn, ct);
                    serialTxns.Add((serial, txn));
                    moves.Add(new StockMoveDto(WorkOrder.Db(txn.TxnType), item.PartId, so.WarehouseId,
                        txn.QtyChange, txn.CostPrice, Math.Abs(txn.QtyChange) * txn.CostPrice, no));
                }
            }
            else if (part.BatchManaged)
            {
                var consumed = await hard.ConsumeBatchesAsync(so.WarehouseId, item.PartId, item.Qty, null, ct);
                stock.ApplyOutbound(item.Qty);
                foreach (var c in consumed)
                {
                    var txn = StockTxn.Create(StockTxnType.SaleOut, item.PartId, so.WarehouseId, -c.Qty,
                        c.CostPrice, operatorId, "sales_order", so.Id, item.Id, null,
                        $"销售出库 {so.SoNo}（FIFO 批次 {c.BatchNo}）", c.BatchNo);
                    await stockRepo.AddTxnAsync(txn, ct);
                    moves.Add(new StockMoveDto(WorkOrder.Db(txn.TxnType), item.PartId, so.WarehouseId,
                        txn.QtyChange, txn.CostPrice, Math.Abs(txn.QtyChange) * txn.CostPrice, null));
                }
            }
            else
            {
                var cost = stock.ApplyOutbound(item.Qty);
                var txn = StockTxn.Create(StockTxnType.SaleOut, item.PartId, so.WarehouseId, -item.Qty,
                    cost, operatorId, "sales_order", so.Id, item.Id, null, $"销售出库 {so.SoNo}");
                await stockRepo.AddTxnAsync(txn, ct);
                moves.Add(new StockMoveDto(WorkOrder.Db(txn.TxnType), item.PartId, so.WarehouseId,
                    txn.QtyChange, txn.CostPrice, Math.Abs(txn.QtyChange) * txn.CostPrice, null));
            }
        }

        so.Ship();
        await uow.SaveChangesAsync(ct);
        foreach (var (serial, txn) in serialTxns) serial.OutTxnId = txn.Id;
        await uow.SaveChangesAsync(ct);
        return new ShipResultDto(so.SoNo, WorkOrder.Db(so.Status), moves);
    }

    private async Task<SalesOrder> LoadAsync(long id, CancellationToken ct) =>
        await soRepo.GetWithItemsAsync(id, ct) ?? throw new DomainException($"销售单 {id} 不存在");

    private static SalesOrderDto ToDto(SalesOrder so) => new(
        so.Id, so.SoNo, WorkOrder.Db(so.SoType), so.CustomerId, so.WarehouseId, WorkOrder.Db(so.Status),
        so.SalesmanId, so.GrossAmount, so.DiscountAmount, so.TotalAmount, so.Remark, so.SettlementId,
        so.Items.Select(i => new SoItemDto(i.Id, i.PartId, i.PartName, i.OeNo, i.QualityGrade,
            i.Qty, i.UnitPrice, i.DiscountRate, i.LineAmount, i.SerialNos, i.ReturnedQty)).ToList());
}
