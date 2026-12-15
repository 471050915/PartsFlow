using PartsFlow.Application.Abstractions;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.MasterData;

namespace PartsFlow.Application.Services;

public record CreateCustomerInput(string Name, string Phone, string? CustType = null,
    string? IdCardNo = null, string? Addr = null, decimal? CreditLimit = null);

public record UpdateCustomerInput(string Name, string Phone, string? CustType = null,
    string? IdCardNo = null, string? Addr = null, decimal? CreditLimit = null,
    string? Tags = null, string? Remark = null);

public record CreateVehicleInput(long CustomerId, string PlateNo, string? Brand = null,
    string? Series = null, string? ModelYear = null, string? Vin = null, string? EngineNo = null,
    string? Displacement = null, string? CarType = null, string? CarLevel = null);

public record UpdateVehicleInput(string PlateNo, string? Brand = null, string? Series = null,
    string? ModelYear = null, string? Vin = null, string? EngineNo = null, string? Displacement = null,
    string? CarType = null, string? CarLevel = null, DateOnly? InsureExpireDate = null,
    DateOnly? InspectExpireDate = null, string? Remark = null);

public record SaveSupplierInput(string Name, string? Contact = null, string? Phone = null,
    string? Addr = null, string? SettleType = null, int? CreditPeriodDays = null, string? Remark = null,
    string? CreditCode = null);

public record SaveWarehouseInput(string? WarehouseCode, string Name, string? Addr = null,
    bool IsDefault = false, bool Status = true);

public record SaveServiceItemInput(string? ItemCode, string Name, decimal StdHours = 1m,
    decimal HourPrice = 0m, bool NeedQc = false);

public record SavePartPricePolicyInput(long StoreId, DateOnly EffectiveFrom, decimal? RetailPrice = null,
    decimal? WholesalePrice = null, decimal? MemberPrice = null, decimal? MinSalePrice = null,
    bool IsActive = true, string? Remark = null);

public record SaveServiceItemStorePriceInput(long StoreId, decimal HourPrice);

public record EmployeeStoreAssignment(long StoreId, string? AccessLevel = null);

public record UpdateEmployeeStoresInput(long PrimaryStoreId, List<EmployeeStoreAssignment>? Stores = null);

public record MasterStoreOptionRow(long Id, string StoreNo, string Name, bool Status);

public record SavePartInput(string PartNo, string Name, string? PinyinCode = null, string? Brand = null,
    string? QualityGrade = null, string? Spec = null, string? Unit = null, string? Barcode = null,
    decimal? PurchasePrice = null, decimal? RetailPrice = null, decimal? WholesalePrice = null,
    decimal? MemberPrice = null, int? StockLower = null, int? StockUpper = null,
    bool? SerialManaged = null, bool? IsActive = null);

public class MasterDataAppService(
    ICustomerRepository custRepo, IVehicleRepository vehRepo, IPartRepository partRepo,
    IMasterDataRepository masterRepo, IUnitOfWork uow)
{
    private static readonly string[] SettleTypes = { "cash", "monthly", "per_bill" };

    public async Task<Customer> CreateCustomerAsync(CreateCustomerInput input, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) throw new DomainException("客户姓名必填");
        if (string.IsNullOrWhiteSpace(input.Phone)) throw new DomainException("联系电话必填");

        var customer = new Customer
        {
            CustomerNo = await custRepo.NextCustomerNoAsync(ct),
            CustType = ParseCustomerType(input.CustType),
            Name = input.Name.Trim(),
            Phone = input.Phone.Trim(),
            IdCardNo = input.IdCardNo,
            Addr = input.Addr,
            CreditLimit = input.CreditLimit ?? 0m,
        };
        await custRepo.AddAsync(customer, ct);
        await uow.SaveChangesAsync(ct);
        return customer;
    }

    public async Task<Customer> UpdateCustomerAsync(long id, UpdateCustomerInput input,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) throw new DomainException("客户姓名必填");
        if (string.IsNullOrWhiteSpace(input.Phone)) throw new DomainException("联系电话必填");
        var customer = await custRepo.GetByIdAsync(id, ct)
            ?? throw new DomainException($"客户 {id} 不存在");
        customer.Name = input.Name.Trim();
        customer.Phone = input.Phone.Trim();
        customer.CustType = ParseCustomerType(input.CustType);
        customer.IdCardNo = input.IdCardNo;
        customer.Addr = input.Addr;
        if (input.CreditLimit is decimal credit) customer.CreditLimit = credit;
        customer.Tags = input.Tags;
        customer.Remark = input.Remark;
        await uow.SaveChangesAsync(ct);
        return customer;
    }

    public async Task<Vehicle> CreateVehicleAsync(CreateVehicleInput input, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input.PlateNo)) throw new DomainException("车牌号必填");
        _ = await custRepo.GetByIdAsync(input.CustomerId, ct)
            ?? throw new DomainException($"客户 {input.CustomerId} 不存在");
        var vehicle = new Vehicle
        {
            CustomerId = input.CustomerId,
            PlateNo = input.PlateNo.Trim().ToUpperInvariant(),
            Brand = input.Brand,
            Series = input.Series,
            ModelYear = input.ModelYear,
            Vin = input.Vin,
            EngineNo = input.EngineNo,
            Displacement = input.Displacement,
            CarType = input.CarType,
            CarLevel = input.CarLevel,
        };
        await vehRepo.AddAsync(vehicle, ct);
        await uow.SaveChangesAsync(ct);
        return vehicle;
    }

    public async Task<Vehicle> UpdateVehicleAsync(long id, UpdateVehicleInput input,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input.PlateNo)) throw new DomainException("车牌号必填");
        var vehicle = await vehRepo.GetByIdAsync(id, ct)
            ?? throw new DomainException($"车辆 {id} 不存在");
        vehicle.PlateNo = input.PlateNo.Trim().ToUpperInvariant();
        vehicle.Brand = input.Brand;
        vehicle.Series = input.Series;
        vehicle.ModelYear = input.ModelYear;
        vehicle.Vin = input.Vin;
        vehicle.EngineNo = input.EngineNo;
        vehicle.Displacement = input.Displacement;
        vehicle.CarType = input.CarType;
        vehicle.CarLevel = input.CarLevel;
        vehicle.InsureExpireDate = input.InsureExpireDate;
        vehicle.InspectExpireDate = input.InspectExpireDate;
        vehicle.Remark = input.Remark;
        await uow.SaveChangesAsync(ct);
        return vehicle;
    }

    public async Task<Supplier> CreateSupplierAsync(SaveSupplierInput input, CancellationToken ct = default)
    {
        ValidateSupplier(input);
        var creditCode = NormalizeCreditCode(input.CreditCode);
        if (creditCode is not null && await masterRepo.SupplierCreditCodeExistsAsync(creditCode, null, ct))
            throw new DomainException($"统一社会信用代码 {creditCode} 已存在");
        var supplier = new Supplier
        {
            SupplierNo = await masterRepo.NextSupplierNoAsync(ct),
            Name = input.Name.Trim(),
            CreditCode = creditCode,
            Contact = input.Contact,
            Phone = input.Phone,
            Addr = input.Addr,
            SettleType = NormalizeSettleType(input.SettleType),
            CreditPeriodDays = input.CreditPeriodDays ?? 0,
            Remark = input.Remark,
        };
        await masterRepo.AddSupplierAsync(supplier, ct);
        await uow.SaveChangesAsync(ct);
        return supplier;
    }

    public async Task<Supplier> UpdateSupplierAsync(long id, SaveSupplierInput input,
        CancellationToken ct = default)
    {
        ValidateSupplier(input);
        var supplier = await masterRepo.GetSupplierAsync(id, ct)
            ?? throw new DomainException($"供应商 {id} 不存在");
        var creditCode = NormalizeCreditCode(input.CreditCode);
        if (creditCode is not null && await masterRepo.SupplierCreditCodeExistsAsync(creditCode, id, ct))
            throw new DomainException($"统一社会信用代码 {creditCode} 已存在");
        supplier.Name = input.Name.Trim();
        supplier.CreditCode = creditCode;
        supplier.Contact = input.Contact;
        supplier.Phone = input.Phone;
        supplier.Addr = input.Addr;
        supplier.SettleType = NormalizeSettleType(input.SettleType);
        supplier.CreditPeriodDays = input.CreditPeriodDays ?? 0;
        supplier.Remark = input.Remark;
        await uow.SaveChangesAsync(ct);
        return supplier;
    }

    public async Task<Warehouse> CreateWarehouseAsync(SaveWarehouseInput input, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) throw new DomainException("仓库名称必填");
        var warehouse = new Warehouse
        {
            WarehouseCode = string.IsNullOrWhiteSpace(input.WarehouseCode)
                ? await masterRepo.NextWarehouseCodeAsync(ct)
                : input.WarehouseCode.Trim().ToUpperInvariant(),
            Name = input.Name.Trim(),
            Addr = input.Addr,
            IsDefault = input.IsDefault,
            Status = input.Status,
        };
        await masterRepo.AddWarehouseAsync(warehouse, ct);
        if (warehouse.IsDefault) await masterRepo.ClearDefaultWarehouseAsync(warehouse.Id, ct);
        await uow.SaveChangesAsync(ct);
        return warehouse;
    }

    public async Task<Warehouse> UpdateWarehouseAsync(long id, SaveWarehouseInput input,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) throw new DomainException("仓库名称必填");
        var warehouse = await masterRepo.GetWarehouseAsync(id, ct)
            ?? throw new DomainException($"仓库 {id} 不存在");
        if (warehouse.Status && !input.Status)
        {
            var blocks = await masterRepo.GetWarehouseDeactivationBlocksAsync(id, ct);
            if (blocks.Count > 0)
                throw new DomainException($"仓库存在业务占用，不能停用：{string.Join("；", blocks)}");
        }
        if (!string.IsNullOrWhiteSpace(input.WarehouseCode))
            warehouse.WarehouseCode = input.WarehouseCode.Trim().ToUpperInvariant();
        warehouse.Name = input.Name.Trim();
        warehouse.Addr = input.Addr;
        warehouse.IsDefault = input.IsDefault;
        warehouse.Status = input.Status;
        if (warehouse.IsDefault) await masterRepo.ClearDefaultWarehouseAsync(warehouse.Id, ct);
        await uow.SaveChangesAsync(ct);
        return warehouse;
    }

    public async Task<ServiceItem> CreateServiceItemAsync(SaveServiceItemInput input,
        CancellationToken ct = default)
    {
        ValidateServiceItem(input);
        var item = new ServiceItem
        {
            ItemCode = string.IsNullOrWhiteSpace(input.ItemCode)
                ? await masterRepo.NextServiceItemCodeAsync(ct)
                : input.ItemCode.Trim().ToUpperInvariant(),
            Name = input.Name.Trim(),
            StdHours = input.StdHours,
            HourPrice = input.HourPrice,
            NeedQc = input.NeedQc,
        };
        await masterRepo.AddServiceItemAsync(item, ct);
        await uow.SaveChangesAsync(ct);
        return item;
    }

    public async Task<ServiceItem> UpdateServiceItemAsync(long id, SaveServiceItemInput input,
        CancellationToken ct = default)
    {
        ValidateServiceItem(input);
        var item = await masterRepo.GetServiceItemAsync(id, ct)
            ?? throw new DomainException($"服务项目 {id} 不存在");
        if (!string.IsNullOrWhiteSpace(input.ItemCode))
            item.ItemCode = input.ItemCode.Trim().ToUpperInvariant();
        item.Name = input.Name.Trim();
        item.StdHours = input.StdHours;
        item.HourPrice = input.HourPrice;
        item.NeedQc = input.NeedQc;
        await uow.SaveChangesAsync(ct);
        return item;
    }

    public async Task<Part> CreatePartAsync(SavePartInput input, CancellationToken ct = default)
    {
        ValidatePart(input);
        if (await partRepo.ExistsPartNoAsync(input.PartNo.Trim(), null, ct))
            throw new DomainException($"配件编码 {input.PartNo} 已存在");
        var part = new Part { PartNo = input.PartNo.Trim(), Name = input.Name.Trim() };
        ApplyPart(part, input, isCreate: true);
        await partRepo.AddAsync(part, ct);
        await uow.SaveChangesAsync(ct);
        return part;
    }

    public async Task<Part> UpdatePartAsync(long id, SavePartInput input, CancellationToken ct = default)
    {
        ValidatePart(input);
        var part = await partRepo.GetByIdAsync(id, ct)
            ?? throw new DomainException($"配件 {id} 不存在");
        if (await partRepo.ExistsPartNoAsync(input.PartNo.Trim(), id, ct))
            throw new DomainException($"配件编码 {input.PartNo} 已存在");
        if (part.IsActive && input.IsActive == false)
            await EnsurePartCanDeactivateAsync(id, ct);
        part.PartNo = input.PartNo.Trim();
        part.Name = input.Name.Trim();
        ApplyPart(part, input, isCreate: false);
        await uow.SaveChangesAsync(ct);
        return part;
    }

    public async Task EnsurePartCanDeactivateAsync(long partId, CancellationToken ct = default)
    {
        var blocks = await masterRepo.GetPartDeactivationBlocksAsync(partId, ct);
        if (blocks.Count > 0)
            throw new DomainException($"配件存在业务占用，不能停用：{string.Join("；", blocks)}");
    }

    // ===== 配件价格政策（门店价 / 生效日期 / 最低售价）=====

    public async Task<List<PartPricePolicyRow>> ListPartPricePoliciesAsync(long partId,
        CancellationToken ct = default)
    {
        _ = await partRepo.GetByIdAsync(partId, ct) ?? throw new DomainException($"配件 {partId} 不存在");
        var policies = await masterRepo.ListPartPricePoliciesAsync(partId, ct);
        return await MapPoliciesAsync(policies, ct);
    }

    public async Task<PartPricePolicyRow> SavePartPricePolicyAsync(long? id, long partId,
        SavePartPricePolicyInput input, CancellationToken ct = default)
    {
        _ = await partRepo.GetByIdAsync(partId, ct) ?? throw new DomainException($"配件 {partId} 不存在");
        if (input.EffectiveFrom == default) throw new DomainException("生效日期必填");
        if (input.StoreId < 0) throw new DomainException("门店参数不正确");
        var stores = await masterRepo.ListAllStoresAsync(ct);
        if (input.StoreId > 0 && stores.All(s => s.Id != input.StoreId || !s.Status))
            throw new DomainException($"门店 {input.StoreId} 不存在或已停用");
        if (input.RetailPrice is < 0 || input.WholesalePrice is < 0
            || input.MemberPrice is < 0 || input.MinSalePrice is < 0)
            throw new DomainException("价格不能为负");
        if (input.RetailPrice is null && input.WholesalePrice is null
            && input.MemberPrice is null && input.MinSalePrice is null)
            throw new DomainException("零售价/批发价/会员价/最低售价至少填写一项");
        if (await masterRepo.PartPricePolicyExistsAsync(partId, input.StoreId, input.EffectiveFrom, id, ct))
            throw new DomainException($"该配件 {input.EffectiveFrom:yyyy-MM-dd} 在 " +
                $"{(input.StoreId == 0 ? "全网默认" : stores.First(s => s.Id == input.StoreId).Name)} 已有价格政策");

        PartPricePolicy policy;
        if (id.HasValue)
        {
            policy = await masterRepo.GetPartPricePolicyAsync(id.Value, ct)
                ?? throw new DomainException($"价格政策 {id} 不存在");
            if (policy.PartId != partId) throw new DomainException("价格政策不属于该配件");
        }
        else
        {
            policy = new PartPricePolicy { PartId = partId };
            await masterRepo.AddPartPricePolicyAsync(policy, ct);
        }
        policy.StoreId = input.StoreId;
        policy.RetailPrice = input.RetailPrice;
        policy.WholesalePrice = input.WholesalePrice;
        policy.MemberPrice = input.MemberPrice;
        policy.MinSalePrice = input.MinSalePrice;
        policy.EffectiveFrom = input.EffectiveFrom;
        policy.IsActive = input.IsActive;
        policy.Remark = string.IsNullOrWhiteSpace(input.Remark) ? null : input.Remark.Trim();
        await uow.SaveChangesAsync(ct);
        return (await MapPoliciesAsync([policy], ct))[0];
    }

    public async Task<PartPricePolicyRow> UpdatePartPricePolicyAsync(long id, SavePartPricePolicyInput input,
        CancellationToken ct = default)
    {
        var policy = await masterRepo.GetPartPricePolicyAsync(id, ct)
            ?? throw new DomainException($"价格政策 {id} 不存在");
        return await SavePartPricePolicyAsync(id, policy.PartId, input, ct);
    }

    public async Task DeletePartPricePolicyAsync(long id, CancellationToken ct = default)
    {
        var policy = await masterRepo.GetPartPricePolicyAsync(id, ct)
            ?? throw new DomainException($"价格政策 {id} 不存在");
        policy.DeletedAt = DateTime.Now;
        await uow.SaveChangesAsync(ct);
    }

    private async Task<List<PartPricePolicyRow>> MapPoliciesAsync(List<PartPricePolicy> policies,
        CancellationToken ct)
    {
        var storeNames = (await masterRepo.ListAllStoresAsync(ct)).ToDictionary(s => s.Id, s => s.Name);
        return policies.Select(p => new PartPricePolicyRow
        {
            Id = p.Id, PartId = p.PartId, StoreId = p.StoreId,
            StoreName = p.StoreId == 0
                ? "全网默认"
                : storeNames.GetValueOrDefault(p.StoreId, $"门店#{p.StoreId}"),
            RetailPrice = p.RetailPrice, WholesalePrice = p.WholesalePrice,
            MemberPrice = p.MemberPrice, MinSalePrice = p.MinSalePrice,
            EffectiveFrom = p.EffectiveFrom, IsActive = p.IsActive, Remark = p.Remark,
        }).ToList();
    }

    // ===== 服务项目门店工时价 =====

    public async Task<List<ServiceItemStorePriceRow>> ListServiceItemStorePricesAsync(long serviceItemId,
        CancellationToken ct = default)
    {
        _ = await masterRepo.GetServiceItemAsync(serviceItemId, ct)
            ?? throw new DomainException($"服务项目 {serviceItemId} 不存在");
        var rows = await masterRepo.ListServiceItemStorePricesAsync(serviceItemId, ct);
        return await MapServicePricesAsync(rows, ct);
    }

    public async Task<ServiceItemStorePriceRow> SetServiceItemStorePriceAsync(long serviceItemId,
        SaveServiceItemStorePriceInput input, CancellationToken ct = default)
    {
        _ = await masterRepo.GetServiceItemAsync(serviceItemId, ct)
            ?? throw new DomainException($"服务项目 {serviceItemId} 不存在");
        if (input.StoreId <= 0) throw new DomainException("门店必填");
        var stores = await masterRepo.ListAllStoresAsync(ct);
        if (stores.All(s => s.Id != input.StoreId || !s.Status))
            throw new DomainException($"门店 {input.StoreId} 不存在或已停用");
        if (input.HourPrice < 0) throw new DomainException("工时单价不能为负");
        var price = await masterRepo.FindServiceItemStorePriceAsync(serviceItemId, input.StoreId, ct);
        if (price is null)
        {
            price = new ServiceItemStorePrice
            {
                ServiceItemId = serviceItemId,
                StoreId = input.StoreId,
                HourPrice = input.HourPrice,
            };
            await masterRepo.AddServiceItemStorePriceAsync(price, ct);
        }
        else
        {
            price.HourPrice = input.HourPrice;
        }
        await uow.SaveChangesAsync(ct);
        return (await MapServicePricesAsync([price], ct))[0];
    }

    public async Task DeleteServiceItemStorePriceAsync(long id, CancellationToken ct = default)
    {
        var price = await masterRepo.GetServiceItemStorePriceAsync(id, ct)
            ?? throw new DomainException($"门店工时价 {id} 不存在");
        masterRepo.RemoveServiceItemStorePrice(price);
        await uow.SaveChangesAsync(ct);
    }

    private async Task<List<ServiceItemStorePriceRow>> MapServicePricesAsync(
        List<ServiceItemStorePrice> rows, CancellationToken ct)
    {
        var storeNames = (await masterRepo.ListAllStoresAsync(ct)).ToDictionary(s => s.Id, s => s.Name);
        return rows.Select(p => new ServiceItemStorePriceRow
        {
            Id = p.Id, ServiceItemId = p.ServiceItemId, StoreId = p.StoreId,
            StoreName = storeNames.GetValueOrDefault(p.StoreId, $"门店#{p.StoreId}"),
            HourPrice = p.HourPrice,
        }).ToList();
    }

    // ===== 员工主属门店 / 兼管门店 =====

    public async Task<List<EmployeeStoreRow>> ListEmployeesAsync(CancellationToken ct = default) =>
        await masterRepo.ListEmployeesAsync(ct);

    public async Task<List<MasterStoreOptionRow>> ListStoreOptionsAsync(CancellationToken ct = default)
    {
        var stores = await masterRepo.ListAllStoresAsync(ct);
        return stores.Select(s => new MasterStoreOptionRow(s.Id, s.StoreNo, s.Name, s.Status)).ToList();
    }

    public async Task<EmployeeStoreRow> UpdateEmployeeStoresAsync(long userId,
        UpdateEmployeeStoresInput input, CancellationToken ct = default)
    {
        var stores = await masterRepo.ListAllStoresAsync(ct);
        var active = stores.Where(s => s.Status).ToDictionary(s => s.Id);
        if (!active.ContainsKey(input.PrimaryStoreId))
            throw new DomainException($"主属门店 {input.PrimaryStoreId} 不存在或已停用");
        var assignments = new Dictionary<long, string> { [input.PrimaryStoreId] = "write" };
        foreach (var s in input.Stores ?? [])
        {
            if (!active.ContainsKey(s.StoreId))
                throw new DomainException($"门店 {s.StoreId} 不存在或已停用");
            var level = string.IsNullOrWhiteSpace(s.AccessLevel)
                ? "write"
                : s.AccessLevel.Trim().ToLowerInvariant();
            if (level is not ("write" or "read"))
                throw new DomainException($"未知门店权限级别：{s.AccessLevel}");
            if (s.StoreId == input.PrimaryStoreId) continue;
            assignments[s.StoreId] = level;
        }
        await masterRepo.ReplaceUserStoresAsync(userId, input.PrimaryStoreId,
            assignments.Select(kv => (kv.Key, kv.Value)), ct);
        await uow.SaveChangesAsync(ct);
        var employees = await masterRepo.ListEmployeesAsync(ct);
        return employees.FirstOrDefault(e => e.Id == userId)
            ?? throw new DomainException($"员工 {userId} 不存在");
    }

    private static void ApplyPart(Part part, SavePartInput input, bool isCreate)
    {
        part.PinyinCode = input.PinyinCode;
        part.Brand = input.Brand;
        if (!string.IsNullOrWhiteSpace(input.QualityGrade)) part.QualityGrade = input.QualityGrade;
        if (isCreate || input.Spec is not null) part.Spec = input.Spec;
        if (!string.IsNullOrWhiteSpace(input.Unit)) part.Unit = input.Unit;
        part.Barcode = input.Barcode;
        part.PurchasePrice = input.PurchasePrice;
        part.RetailPrice = input.RetailPrice;
        part.WholesalePrice = input.WholesalePrice;
        part.MemberPrice = input.MemberPrice;
        if (input.StockLower is int lower) part.StockLower = lower;
        if (input.StockUpper is int upper) part.StockUpper = upper;
        if (input.SerialManaged is bool serial) part.SerialManaged = serial;
        if (input.IsActive is bool active) part.IsActive = active;
    }

    private static CustomerType ParseCustomerType(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return CustomerType.Individual;
        var normalized = string.Concat(raw.Split('_')
            .Select(s => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..]));
        if (!Enum.TryParse(normalized, true, out CustomerType custType))
            throw new DomainException($"未知客户类型：{raw}");
        return custType;
    }

    private static string NormalizeSettleType(string? raw)
    {
        var value = string.IsNullOrWhiteSpace(raw) ? "cash" : raw.Trim();
        if (!SettleTypes.Contains(value)) throw new DomainException($"未知结算方式：{raw}");
        return value;
    }

    private static string? NormalizeCreditCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var code = raw.Trim().ToUpperInvariant();
        if (code.Length != 18 || !code.All(c => char.IsAsciiDigit(c) || (c >= 'A' && c <= 'Z')))
            throw new DomainException("统一社会信用代码必须为18位数字或大写字母");
        return code;
    }

    private static void ValidateSupplier(SaveSupplierInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) throw new DomainException("供应商名称必填");
        if (input.CreditPeriodDays is < 0) throw new DomainException("账期天数不能为负");
    }

    private static void ValidateServiceItem(SaveServiceItemInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) throw new DomainException("服务项目名称必填");
        if (input.StdHours <= 0) throw new DomainException("标准工时必须大于0");
        if (input.HourPrice < 0) throw new DomainException("工时单价不能为负");
    }

    private static void ValidatePart(SavePartInput input)
    {
        if (string.IsNullOrWhiteSpace(input.PartNo)) throw new DomainException("配件编码必填");
        if (string.IsNullOrWhiteSpace(input.Name)) throw new DomainException("配件名称必填");
        if (input.PurchasePrice is < 0 || input.RetailPrice is < 0
            || input.WholesalePrice is < 0 || input.MemberPrice is < 0)
            throw new DomainException("价格不能为负");
    }
}
