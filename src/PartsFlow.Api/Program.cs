using Microsoft.EntityFrameworkCore;
using PartsFlow.Application.Abstractions;
using PartsFlow.Application.Services;
using PartsFlow.Domain.Common;
using PartsFlow.Domain.WorkOrders;
using PartsFlow.Infrastructure;
using PartsFlow.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

// 本地服务默认只绑回环地址
builder.WebHost.UseUrls("http://127.0.0.1:5080");

builder.Services.AddInfrastructure(builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("缺少 ConnectionStrings:Default"));
builder.Services.AddScoped<WorkOrderAppService>();
builder.Services.AddScoped<CardRedemptionAppService>();
builder.Services.AddScoped<QuotationAppService>();
builder.Services.AddScoped<SettlementAppService>();
builder.Services.AddScoped<PurchaseAppService>();
builder.Services.AddScoped<InventoryAppService>();
builder.Services.AddScoped<ApprovalAppService>();
builder.Services.AddScoped<SalesOrderAppService>();
builder.Services.AddScoped<ReportsAppService>();
builder.Services.AddScoped<MasterDataAppService>();
builder.Services.AddScoped<PartArchiveAppService>();
builder.Services.AddScoped<MemberCardAppService>();
builder.Services.AddScoped<InsuranceAppService>();
builder.Services.AddScoped<HardRulesAppService>();
builder.Services.AddScoped<CommissionAppService>();

var app = builder.Build();

// 前端 SPA 静态托管（web/dist 复制到 wwwroot）；开发态走 Vite 代理
app.UseDefaultFiles();
app.UseStaticFiles();

// ===== 门店上下文（C-01 数据归属 / C-06 跨店默认只读）=====
app.Use(async (ctx, next) =>
{
    if (!ctx.Request.Path.StartsWithSegments("/api"))
    {
        await next();
        return;
    }

    var sc = ctx.RequestServices.GetRequiredService<StoreContext>();

    // 无身份头：只读端点（当前只开放 GET），按请求头指定门店、默认高新店
    if (!long.TryParse(ctx.Request.Headers["X-Operator-Id"], out var uid))
    {
        sc.StoreId = long.TryParse(ctx.Request.Headers["X-Store-Id"], out var anonStore) && anonStore > 0
            ? anonStore : 1;
        await next();
        return;
    }

    var storeRepo = ctx.RequestServices.GetRequiredService<IStoreRepository>();
    if (!await storeRepo.IsActiveUserAsync(uid, ctx.RequestAborted))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { error = "用户不存在或已停用" });
        return;
    }

    var accessible = await storeRepo.ListAccessibleStoresAsync(uid, ctx.RequestAborted);
    var home = await storeRepo.GetHomeStoreIdAsync(uid, ctx.RequestAborted);
    var requested = long.TryParse(ctx.Request.Headers["X-Store-Id"], out var sid) && sid > 0
        ? sid
        : home ?? accessible.FirstOrDefault()?.Id ?? 1;

    var access = accessible.FirstOrDefault(s => s.Id == requested);

    // 门店列表本身不因当前门店授权失效而拒绝，便于前端纠正到有权限的门店
    if (ctx.Request.Path.StartsWithSegments("/api/stores")
        || ctx.Request.Path.StartsWithSegments("/api/me"))
    {
        sc.UserId = uid;
        sc.StoreId = access?.Id ?? home ?? accessible.FirstOrDefault()?.Id ?? 1;
        sc.CanWrite = access is null
            || !string.Equals(access.Access, "read", StringComparison.OrdinalIgnoreCase);
        await next();
        return;
    }

    if (access is null)
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { error = "无权访问该门店" });
        return;
    }

    sc.UserId = uid;
    sc.StoreId = requested;
    sc.CanWrite = !string.Equals(access.Access, "read", StringComparison.OrdinalIgnoreCase);

    if (!sc.CanWrite && !HttpMethods.IsGet(ctx.Request.Method) && !HttpMethods.IsHead(ctx.Request.Method))
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        await ctx.Response.WriteAsJsonAsync(new { error = $"{access.Name} 为跨店只读授权，不能写入" });
        return;
    }

    await next();
});

IResult Ok(object data) => Results.Ok(data);
IResult Fail(DomainException ex) => Results.BadRequest(new { error = ex.Message });

static (int Page, int Size) ParsePaging(int? page, int? size) => (page ?? 1, size ?? 20);

static PartArchiveQuery BuildPartQuery(string? keyword, long? categoryId, string? brand, string? qualityGrade,
    string? fitmentBrand, string? fitmentSeries, int? fitmentYear, string? engineSpec, long? supplierId,
    string? stockScope, bool? includeInactive, int? page, int? size)
{
    var (p, s) = ParsePaging(page, size);
    return new PartArchiveQuery
    {
        Keyword = keyword,
        CategoryId = categoryId,
        Brand = brand,
        QualityGrade = qualityGrade,
        FitmentBrand = fitmentBrand,
        FitmentSeries = fitmentSeries,
        FitmentYear = fitmentYear,
        EngineSpec = engineSpec,
        SupplierId = supplierId,
        StockScope = stockScope,
        IncludeInactive = includeInactive ?? false,
        Page = p,
        Size = s,
    };
}

static PagedResult<PartArchiveRow> MaskPartRows(PagedResult<PartArchiveRow> result)
{
    foreach (var row in result.Rows)
    {
        row.PurchasePrice = null;
        row.PrimarySupplyPrice = null;
    }
    return result;
}

static PartArchiveDetail MaskPartDetail(PartArchiveDetail detail)
{
    detail.Part.PurchasePrice = null;
    foreach (var supplier in detail.Suppliers) supplier.SupplyPrice = null;
    foreach (var stock in detail.Stocks)
    {
        stock.CostAmount = null;
        stock.AvgCost = null;
    }
    return detail;
}

// 行级数据权限：按 X-Operator-Id 的身份判定敏感字段可见性（无身份/无权限→脱敏）
async Task<bool> HasPermissionAsync(HttpContext http, string code)
{
    if (!long.TryParse(http.Request.Headers["X-Operator-Id"], out var uid)) return false;
    var auth = http.RequestServices.GetRequiredService<IAuthService>();
    return await auth.HasPermissionAsync(uid, code, http.RequestAborted);
}

// 非全店视角（无 data:wo:all:view）仅允许访问本人被派工的工单
async Task<IResult?> DenyIfNotAssignedAsync(HttpContext http, long woId, WorkOrderAppService woSvc, CancellationToken ct)
{
    if (await HasPermissionAsync(http, "data:wo:all:view")) return null;
    if (!long.TryParse(http.Request.Headers["X-Operator-Id"], out var uid))
        return Results.Json(new { error = "缺少 X-Operator-Id 身份头" }, statusCode: 401);
    var dto = await woSvc.GetDetailAsync(woId, ct);
    if (dto is null) return null;
    var assigned = dto.MainTechId == uid || dto.Items.Any(i => i.TechId == uid);
    return assigned ? null : Results.Json(new { error = "只能访问本人被派工的工单" }, statusCode: 403);
}

static string MaskPhone(string phone) =>
    phone.Length >= 7 ? phone[..3] + "****" + phone[^4..] : "****";

static (DateOnly From, DateOnly To) ParseDateRange(string? from, string? to)
{
    var toD = DateOnly.TryParse(to, out var t) ? t : DateOnly.FromDateTime(DateTime.Today);
    var fromD = DateOnly.TryParse(from, out var f) ? f : toD.AddDays(-30);
    return (fromD, toD);
}

static DateOnly? ParseOptDate(string? value) =>
    DateOnly.TryParse(value, out var d) ? d : null;

app.MapGet("/api/health", async (PartsFlowDbContext db) =>
{
    await db.Database.ExecuteSqlRawAsync("SELECT 1");
    var tables = await db.Database.SqlQueryRaw<string>(
        "SELECT table_name AS Value FROM information_schema.tables WHERE table_schema='partsflow' AND table_type='BASE TABLE'")
        .ToListAsync();
    return Results.Ok(new { status = "ok", database = "partsflow", table_count = tables.Count });
});

// 当前身份可访问的门店（顶部门店切换器数据源，REQ-WB-06）
app.MapGet("/api/stores", async (IStoreRepository repo, IStoreContext sc, CancellationToken ct) =>
{
    if (sc.UserId is null)
        return Results.Json(new { error = "缺少 X-Operator-Id 身份头" }, statusCode: 401);
    var stores = await repo.ListAccessibleStoresAsync(sc.UserId.Value, ct);
    return Results.Ok(new
    {
        currentStoreId = sc.StoreId,
        canWrite = sc.CanWrite,
        stores = stores.Select(s => new { s.Id, s.StoreNo, s.Name, access = s.Access }),
    });
});

// 当前身份的门店上下文与操作码集合（前端菜单/按钮/路由门禁数据源）
app.MapGet("/api/me", async (IAuthService auth, IStoreContext sc, CancellationToken ct) =>
{
    if (sc.UserId is not long uid)
        return Results.Json(new { error = "缺少 X-Operator-Id 身份头" }, statusCode: 401);
    var permissions = await auth.GetPermissionsAsync(uid, ct);
    return Results.Ok(new
    {
        userId = uid,
        storeId = sc.StoreId,
        canWrite = sc.CanWrite,
        permissions,
    });
});

// ===== 工单 =====

app.MapGet("/api/work-orders", async (string? status, string? keyword, int? page, int? size,
    HttpContext http, IStoreContext sc, ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    long? techId = await HasPermissionAsync(http, "data:wo:all:view") ? null : sc.UserId;
    return Ok(await repo.ListWorkOrdersAsync(status, keyword, p, s, techId, ct));
}).RequirePermission("wo:view");

app.MapPost("/api/work-orders", async (CreateIntakeInput input, WorkOrderAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateIntakeAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("wo:create");

app.MapGet("/api/work-orders/{id:long}", async (long id, HttpContext http, WorkOrderAppService svc, CancellationToken ct) =>
{
    var dto = await svc.GetDetailAsync(id, ct);
    if (dto is null) return Results.NotFound();
    if (!await HasPermissionAsync(http, "data:wo:all:view"))
    {
        long.TryParse(http.Request.Headers["X-Operator-Id"], out var uid);
        var assigned = dto.MainTechId == uid || dto.Items.Any(i => i.TechId == uid);
        if (!assigned)
            return Results.Json(new { error = "只能查看本人被派工的工单" }, statusCode: 403);
    }
    if (await HasPermissionAsync(http, "data:phone:view")) return Ok(dto);
    return Ok(dto with
    {
        CustomerPhone = string.IsNullOrEmpty(dto.CustomerPhone) ? dto.CustomerPhone : MaskPhone(dto.CustomerPhone),
    });
}).RequirePermission("wo:view");

app.MapPost("/api/work-orders/{id:long}/transition",
    async (long id, TransitionInput input, HttpContext http, WorkOrderAppService svc, CancellationToken ct) =>
    {
        if (await DenyIfNotAssignedAsync(http, id, svc, ct) is { } denied) return denied;
        try { return Ok(await svc.TransitionAsync(id, input.To, input.Action, input.OperatorId, input.Remark, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("wo:transition");

app.MapPost("/api/work-orders/{id:long}/items",
    async (long id, AddItemInput input, WorkOrderAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.AddItemAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("wo:item:add");

app.MapPost("/api/work-orders/{id:long}/add-on-items",
    async (long id, AddItemInput input, HttpContext http, WorkOrderAppService svc, CancellationToken ct) =>
    {
        if (await DenyIfNotAssignedAsync(http, id, svc, ct) is { } denied) return denied;
        try { return Ok(await svc.AddOnItemAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("wo:addon");

app.MapPost("/api/work-orders/{id:long}/items/{itemId:long}/confirm",
    async (long id, long itemId, ConfirmAddOnInput input, HttpContext http, WorkOrderAppService svc, CancellationToken ct) =>
    {
        if (await DenyIfNotAssignedAsync(http, id, svc, ct) is { } denied) return denied;
        try { return Ok(await svc.ConfirmAddOnAsync(id, itemId, input.Evidence, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("wo:item:add");

// ===== 工单硬规则（环检/委托书/三级质检/作废前置） =====

app.MapGet("/api/work-orders/{id:long}/inspections", async (long id, HttpContext http,
    HardRulesAppService hard, CancellationToken ct) =>
{
    if (await DenyIfNotAssignedAsync(http, id, http.RequestServices.GetRequiredService<WorkOrderAppService>(), ct) is { } denied)
        return denied;
    return Ok(await hard.GetInspectionAsync(id, ct));
}).RequirePermission("wo:view");

app.MapPost("/api/work-orders/{id:long}/inspections", async (long id, InspectionInput input,
    HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.SaveInspectionAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("wo:inspect");

app.MapPost("/api/work-orders/{id:long}/poa", async (long id, PoaInput input,
    HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.SignPoaAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("wo:inspect");

app.MapGet("/api/work-orders/{id:long}/qc", async (long id, HttpContext http,
    HardRulesAppService hard, CancellationToken ct) =>
{
    if (await DenyIfNotAssignedAsync(http, id, http.RequestServices.GetRequiredService<WorkOrderAppService>(), ct) is { } denied)
        return denied;
    return Ok(await hard.ListQcAsync(id, ct));
}).RequirePermission("wo:view");

app.MapPost("/api/work-orders/{id:long}/qc", async (long id, QcInput input, HttpContext http,
    HardRulesAppService hard, CancellationToken ct) =>
{
    var operatorId = long.TryParse(http.Request.Headers["X-Operator-Id"], out var uid) ? uid : input.CheckerId;
    try { return Ok(await hard.AddQcAsync(id, input, operatorId, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("wo:qc");

app.MapGet("/api/work-orders/{id:long}/void-check", async (long id,
    HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.CheckVoidAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("wo:view", "wo:void");

app.MapPost("/api/work-orders/{id:long}/void", async (long id, VoidInput input, HttpContext http,
    HardRulesAppService hard, CancellationToken ct) =>
{
    var operatorId = input.OperatorId ?? (long.TryParse(http.Request.Headers["X-Operator-Id"], out var uid) ? uid : 1);
    try { return Ok(await hard.VoidAsync(id, input.Reason, operatorId, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("wo:void");

// ===== 会员卡核销 =====

app.MapPost("/api/cards/{cardNo}/redeem",
    async (string cardNo, RedeemInput input, CardRedemptionAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.RedeemAsync(cardNo, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("card:redeem");

// ===== 会员卡（模板/发卡/充值/查询） =====

app.MapGet("/api/card-templates", async (bool? includeInactive, MemberCardAppService svc, CancellationToken ct) =>
    Ok(await svc.ListTemplatesAsync(includeInactive ?? false, ct))).RequirePermission("card:view");

app.MapPost("/api/card-templates", async (SaveCardTemplateInput input, MemberCardAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateTemplateAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("card:template");

app.MapPut("/api/card-templates/{id:long}",
    async (long id, SaveCardTemplateInput input, MemberCardAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.UpdateTemplateAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("card:template");

app.MapGet("/api/cards", async (string? status, string? keyword, int? page, int? size,
    MemberCardAppService svc, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    return Ok(await svc.ListAsync(status, keyword, p, s, ct));
}).RequirePermission("card:view");

app.MapGet("/api/cards/{cardNo}", async (string cardNo, HttpContext http,
    MemberCardAppService svc, CancellationToken ct) =>
{
    var dto = await svc.GetAsync(cardNo, null, ct);
    if (dto is null) return Results.NotFound();
    if (await HasPermissionAsync(http, "data:phone:view")) return Ok(dto);
    return Ok(dto with
    {
        CustomerPhone = string.IsNullOrEmpty(dto.CustomerPhone) ? dto.CustomerPhone : MaskPhone(dto.CustomerPhone),
    });
}).RequirePermission("card:view");

app.MapPost("/api/cards/sell", async (SellCardInput input, MemberCardAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.SellAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("card:manage");

app.MapPost("/api/cards/{cardNo}/recharge",
    async (string cardNo, RechargeCardInput input, MemberCardAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.RechargeAsync(cardNo, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("card:manage");

// ===== 报价单 =====

app.MapGet("/api/quotations", async (string? status, string? keyword, int? page, int? size,
    ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    return Ok(await repo.ListQuotationsAsync(status, keyword, p, s, ct));
}).RequirePermission("quotation:view");

app.MapPost("/api/quotations", async (CreateQuotationInput input, QuotationAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("quotation:manage");

app.MapGet("/api/quotations/{id:long}", async (long id, QuotationAppService svc, CancellationToken ct) =>
{
    var dto = await svc.GetAsync(id, ct);
    return dto is null ? Results.NotFound() : Ok(dto);
}).RequirePermission("quotation:view");

app.MapPost("/api/quotations/{id:long}/send", async (long id, QuotationAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.SendAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("quotation:manage");

app.MapPut("/api/quotations/{id:long}", async (long id, UpdateQuotationInput input, QuotationAppService svc,
    CancellationToken ct) =>
{
    try { return Ok(await svc.UpdateAsync(id, input.Items, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("quotation:manage");

app.MapGet("/api/quotations/{id:long}/versions", async (long id, QuotationAppService svc, CancellationToken ct) =>
    Ok(await svc.GetVersionsAsync(id, ct))).RequirePermission("quotation:view");

app.MapGet("/api/quotations/{id:long}/lock-check", async (long id, QuotationAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.LockCheckAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("quotation:view");

app.MapPost("/api/quotations/{id:long}/release-locks", async (long id, QuotationAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.ReleaseLocksAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("quotation:manage");

app.MapPost("/api/quotations/{id:long}/confirm",
    async (long id, EvidenceInput input, QuotationAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.ConfirmAsync(id, input.Evidence, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("quotation:manage");

app.MapPost("/api/quotations/{id:long}/reject",
    async (long id, EvidenceInput input, QuotationAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.RejectAsync(id, input.Evidence, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("quotation:manage");

app.MapPost("/api/quotations/{id:long}/convert",
    async (long id, ConvertInput input, QuotationAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.ConvertAsync(id, input.IntakeMileage, input.OperatorId, input.WoType ?? "repair", ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("quotation:manage");

// ===== 结算单 =====

app.MapGet("/api/settlements", async (string? status, string? keyword, int? page, int? size,
    ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    return Ok(await repo.ListSettlementsAsync(status, keyword, p, s, ct));
}).RequirePermission("settle:view");

app.MapPost("/api/settlements/from-work-order/{woId:long}",
    async (long woId, CreateSettlementInput input, SettlementAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.CreateFromWorkOrderAsync(woId, input.OperatorId, input.DeductibleAmount ?? 0m, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("settle:create");

app.MapGet("/api/settlements/{id:long}", async (long id, SettlementAppService svc, CancellationToken ct) =>
{
    var dto = await svc.GetAsync(id, ct);
    return dto is null ? Results.NotFound() : Ok(dto);
}).RequirePermission("settle:view");

app.MapPost("/api/settlements/{id:long}/payments",
    async (long id, PayInput input, SettlementAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.PayAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("settle:pay");

app.MapPost("/api/settlements/{id:long}/credit",
    async (long id, CashierInput input, SettlementAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.CreditAsync(id, input.CashierId, input.ApprovalId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("settle:credit");

// ===== 结算硬规则（税目行/红冲/日结） =====

app.MapPost("/api/settlements/{id:long}/red-flush",
    async (long id, RedflushInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.RedflushAsync(id, input.Reason, input.OperatorId, input.ApprovalId, null, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("settle:redflush");

app.MapPost("/api/settlements/{id:long}/red-flush-requests",
    async (long id, ReasonInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.SubmitVoidRedflushAsync(id, input.Reason, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("settle:redflush", "approval:submit");

app.MapGet("/api/settlement-redflush", async (long? settlementId, HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListRedflushAsync(settlementId, ct))).RequirePermission("settle:view");

app.MapGet("/api/daily-close/preview", async (string? date, string? shift, HardRulesAppService hard,
    CancellationToken ct) =>
{
    var d = DateOnly.TryParse(date, out var parsed) ? parsed : DateOnly.FromDateTime(DateTime.Today);
    try { return Ok(await hard.PreviewDailyCloseAsync(d, string.IsNullOrWhiteSpace(shift) ? "全天" : shift, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("settle:daily-close");

app.MapPost("/api/daily-close", async (DailyCloseInput input, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.CreateDailyCloseAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("settle:daily-close");

app.MapGet("/api/daily-close", async (HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListDailyClosesAsync(ct))).RequirePermission("settle:view");

// ===== 采购 / 库存 =====

app.MapGet("/api/purchase-orders", async (string? status, string? keyword, int? page, int? size,
    ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    return Ok(await repo.ListPurchaseOrdersAsync(status, keyword, p, s, ct));
}).RequirePermission("purchase:view");

app.MapPost("/api/purchase-orders", async (CreatePoInput input, PurchaseAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("purchase:manage", "purchase:request");

app.MapGet("/api/purchase-orders/{id:long}", async (long id, PurchaseAppService svc, CancellationToken ct) =>
{
    var dto = await svc.GetAsync(id, ct);
    return dto is null ? Results.NotFound() : Ok(dto);
}).RequirePermission("purchase:view");

app.MapPost("/api/purchase-orders/{id:long}/confirm", async (long id, PurchaseAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.ConfirmAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("purchase:manage");

app.MapPost("/api/purchase-orders/{id:long}/cancel", async (long id, PurchaseAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CancelAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("purchase:manage");

app.MapPost("/api/purchase-orders/{id:long}/receive",
    async (long id, ReceiveInput input, PurchaseAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.ReceiveAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("purchase:receive");

// ===== 采购单据链（申请/到货验收/入库/发票/应付/付款/退货/三单匹配） =====

app.MapGet("/api/purchase-requisitions", async (HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListRequisitionsAsync(ct))).RequirePermission("purchase:view");

app.MapPost("/api/purchase-requisitions", async (ReqInput input, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.CreateRequisitionAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("purchase:request", "purchase:manage");

app.MapGet("/api/purchase-requisitions/{id:long}", async (long id, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.GetRequisitionAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("purchase:view");

app.MapPost("/api/purchase-requisitions/{id:long}/submit",
    async (long id, OperatorReasonInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.SubmitRequisitionAsync(id, input.Reason, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("purchase:request", "purchase:manage");

app.MapPost("/api/purchase-requisitions/{id:long}/convert",
    async (long id, ConvertRequisitionInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.ConvertRequisitionAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("purchase:manage");

app.MapPost("/api/purchase-receipts", async (CreateReceiptInput input, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.CreateReceiptAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("purchase:receive");

app.MapGet("/api/purchase-receipts/{id:long}", async (long id, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.GetReceiptAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("purchase:view");

app.MapPost("/api/purchase-receipts/{id:long}/inbound",
    async (long id, InboundInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.CreateInboundAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("purchase:receive");

app.MapGet("/api/purchase-inbounds/{id:long}", async (long id, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.GetInboundAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("purchase:view");

app.MapGet("/api/purchase-orders/{id:long}/receipts", async (long id, HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListReceiptsByPoAsync(id, ct))).RequirePermission("purchase:view");

app.MapGet("/api/purchase-orders/{id:long}/inbounds", async (long id, HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListInboundsByPoAsync(id, ct))).RequirePermission("purchase:view");

app.MapGet("/api/purchase-orders/{id:long}/invoices", async (long id, HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListInvoicesByPoAsync(id, ct))).RequirePermission("purchase:view");

app.MapPost("/api/purchase-orders/{id:long}/invoices",
    async (long id, InvoiceInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.CreateInvoiceAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("purchase:manage");

app.MapGet("/api/purchase-payables", async (long? poId, HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListPayablesAsync(poId, ct))).RequirePermission("purchase:view");

app.MapGet("/api/purchase-payables/{id:long}/payments",
    async (long id, HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListPaymentsAsync(id, ct))).RequirePermission("purchase:view");

app.MapPost("/api/purchase-payables/{id:long}/payments",
    async (long id, PayPayableInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.PayPayableAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("purchase:pay");

app.MapPost("/api/purchase-orders/{id:long}/mismatch-approvals",
    async (long id, ReasonInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.SubmitPurchaseMismatchAsync(id, input.Reason, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("purchase:pay", "purchase:manage", "approval:submit");

app.MapGet("/api/purchase-returns", async (HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListPurchaseReturnsAsync(ct))).RequirePermission("purchase:view");

app.MapPost("/api/purchase-returns",
    async (PurchaseReturnInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.CreatePurchaseReturnAsync(input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("purchase:return");

app.MapGet("/api/purchase-returns/{id:long}", async (long id, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.GetPurchaseReturnAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("purchase:view");

app.MapGet("/api/sys-config/purchase-tolerance", async (HardRulesAppService hard, CancellationToken ct) =>
    Ok(new { tolerancePct = await hard.GetToleranceAsync(ct) })).RequirePermission("purchase:view");

app.MapPut("/api/sys-config/purchase-tolerance",
    async (ToleranceInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(new { tolerancePct = await hard.SetToleranceAsync(input.Pct, ct) }); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("purchase:pay", "purchase:manage");

// ===== 库存批量查询增强（批次/调拨/盘点/内部结算） =====

app.MapGet("/api/stock-batches", async (long? warehouseId, long? partId, HardRulesAppService hard,
    CancellationToken ct) =>
{
    try { return Ok(await hard.ListBatchesAsync(warehouseId, partId, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("stock:view");

app.MapGet("/api/stock-transfers", async (HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListTransfersAsync(ct))).RequirePermission("stock:view");

app.MapGet("/api/stock-transfer-warehouses", async (HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListTransferWarehouseOptionsAsync(ct))).RequirePermission("stock:view");

app.MapPost("/api/stock-transfers", async (CreateTransferInput input, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.CreateTransferAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("stock:transfer");

app.MapGet("/api/stock-transfers/{id:long}", async (long id, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.GetTransferAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("stock:view");

app.MapPost("/api/stock-transfers/{id:long}/submit",
    async (long id, OperatorReasonInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.SubmitTransferAsync(id, input.Reason, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("stock:transfer");

app.MapPost("/api/stock-transfers/{id:long}/outbound",
    async (long id, OperatorInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.OutboundTransferAsync(id, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("stock:transfer");

app.MapPost("/api/stock-transfers/{id:long}/inbound",
    async (long id, OperatorInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.InboundTransferAsync(id, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("stock:transfer");

app.MapGet("/api/internal-settlements", async (HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListInternalSettlementsAsync(ct))).RequirePermission("stock:view", "settle:view");

app.MapPost("/api/internal-settlements/{id:long}/sign",
    async (long id, HttpContext http, HardRulesAppService hard, CancellationToken ct) =>
    {
        var uid = long.TryParse(http.Request.Headers["X-Operator-Id"], out var parsed) ? parsed : 1;
        try { return Ok(await hard.SignInternalSettlementAsync(id, uid, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("stock:transfer", "settle:create", "settle:pay");

app.MapGet("/api/stocktakes", async (HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListStocktakesAsync(ct))).RequirePermission("stock:view");

app.MapPost("/api/stocktakes", async (StocktakeInput input, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.CreateStocktakeAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("stock:stocktake");

app.MapGet("/api/stocktakes/{id:long}", async (long id, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.GetStocktakeAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("stock:view");

app.MapPut("/api/stocktakes/{id:long}/items/{itemId:long}",
    async (long id, long itemId, StocktakeItemUpdateInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.RecordStocktakeItemAsync(id, itemId, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("stock:stocktake");

app.MapPost("/api/stocktakes/{id:long}/submit",
    async (long id, OperatorInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.SubmitStocktakeAsync(id, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("stock:stocktake");

app.MapGet("/api/parts/{id:long}/stock", async (long id, HttpContext http, InventoryAppService svc, CancellationToken ct) =>
{
    var rows = await svc.GetPartStockAsync(id, ct);
    if (await HasPermissionAsync(http, "data:cost:view"))
        return Results.Ok(rows);
    return Results.Ok(rows.Select(r => new
    {
        r.WarehouseId, r.WarehouseName, r.Qty, r.LockedQty, r.Available,
        CostAmount = (decimal?)null, AvgCost = (decimal?)null,
    }));
}).RequirePermission("stock:view");

// ===== 库存查询（实时库存/流水/可售序列号；成本按 data:cost:view 脱敏） =====

app.MapGet("/api/stocks", async (long? warehouseId, string? keyword, bool? onlyInStock, int? page, int? size,
    HttpContext http, ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    var result = await repo.ListStocksAsync(warehouseId, keyword, onlyInStock ?? false, p, s, ct);
    if (await HasPermissionAsync(http, "data:cost:view")) return Ok(result);
    return Ok(result with
    {
        Rows = result.Rows.Select(r => new StockListRow
        {
            PartId = r.PartId, PartNo = r.PartNo, Name = r.Name, Brand = r.Brand, Spec = r.Spec,
            Unit = r.Unit, WarehouseId = r.WarehouseId, WarehouseName = r.WarehouseName,
            Qty = r.Qty, LockedQty = r.LockedQty, Available = r.Available,
            CostAmount = null, AvgCost = null, InTransitQty = r.InTransitQty,
        }).ToList(),
    });
}).RequirePermission("stock:view");

app.MapGet("/api/stock-txns", async (long? warehouseId, string? txnType, string? keyword, string? from, string? to,
    int? page, int? size, HttpContext http, ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    DateOnly? fromD = DateOnly.TryParse(from, out var f) ? f : null;
    DateOnly? toD = DateOnly.TryParse(to, out var t) ? t : null;
    var result = await repo.ListStockTxnsAsync(warehouseId, txnType, keyword, fromD, toD, p, s, ct);
    if (await HasPermissionAsync(http, "data:cost:view")) return Ok(result);
    return Ok(result with
    {
        Rows = result.Rows.Select(r => new StockTxnRow
        {
            Id = r.Id, TxnType = r.TxnType, PartId = r.PartId, PartNo = r.PartNo, PartName = r.PartName,
            WarehouseName = r.WarehouseName, QtyChange = r.QtyChange, CostPrice = null, CostAmount = null,
            BizType = r.BizType, BizId = r.BizId, SerialNo = r.SerialNo, OperatorName = r.OperatorName,
            Remark = r.Remark, CreatedAt = r.CreatedAt,
        }).ToList(),
    });
}).RequirePermission("stock:view");

app.MapGet("/api/stock-serials", async (long partId, long? warehouseId,
    HttpContext http, ISearchRepository repo, CancellationToken ct) =>
{
    var rows = await repo.ListInStockSerialsAsync(partId, warehouseId, ct);
    if (await HasPermissionAsync(http, "data:cost:view")) return Ok(rows);
    return Ok(rows.Select(r => new SerialOptionRow
    {
        Id = r.Id, SerialNo = r.SerialNo, CostPrice = null, CreatedAt = r.CreatedAt,
    }));
}).RequirePermission("stock:view");

// ===== 客户档案（手机号/证件号按 data:phone:view 脱敏） =====

app.MapGet("/api/customers", async (string? keyword, int? page, int? size,
    HttpContext http, ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    var result = await repo.SearchCustomersAsync(keyword, p, s, ct);
    if (await HasPermissionAsync(http, "data:phone:view")) return Ok(result);
    return Ok(result with
    {
        Rows = result.Rows.Select(r => new CustomerSearchRow
        {
            Id = r.Id, CustomerNo = r.CustomerNo, Name = r.Name,
            Phone = MaskPhone(r.Phone), CustType = r.CustType, CreditLimit = r.CreditLimit,
        }).ToList(),
    });
}).RequirePermission("intake:view","wo:view","quotation:view","settle:view","card:view","insurance:view","sales:view","master:view");

app.MapPost("/api/customers", async (CreateCustomerInput input, MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateCustomerAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("wo:create");

app.MapPut("/api/customers/{id:long}", async (long id, UpdateCustomerInput input, MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.UpdateCustomerAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("wo:create");

app.MapGet("/api/customers/{id:long}", async (long id, HttpContext http, ICustomerRepository repo, CancellationToken ct) =>
{
    var c = await repo.GetByIdAsync(id, ct);
    if (c is null) return Results.NotFound();
    var canSee = await HasPermissionAsync(http, "data:phone:view");
    return Results.Ok(new
    {
        c.Id, c.CustomerNo, CustType = WorkOrder.Db(c.CustType), c.Name,
        Phone = canSee ? c.Phone : MaskPhone(c.Phone),
        IdCardNo = canSee ? c.IdCardNo : (c.IdCardNo is null ? null : "****"),
        c.Addr, c.CreditLimit, c.Tags, c.Remark,
    });
}).RequirePermission("intake:view","wo:view","quotation:view","settle:view","card:view","insurance:view","sales:view","master:view");

// ===== 车辆档案（接车选择/新建） =====

app.MapGet("/api/vehicles", async (long? customerId, string? keyword, int? page, int? size,
    ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    return Ok(await repo.SearchVehiclesAsync(customerId, keyword, p, s, ct));
}).RequirePermission("intake:view","wo:view","quotation:view","settle:view","card:view","insurance:view","sales:view","master:view");

app.MapGet("/api/vehicles/{id:long}", async (long id, ISearchRepository repo, CancellationToken ct) =>
{
    var row = await repo.GetVehicleAsync(id, ct);
    return row is null ? Results.NotFound() : Ok(row);
}).RequirePermission("intake:view","wo:view","quotation:view","settle:view","card:view","insurance:view","sales:view","master:view");

app.MapPost("/api/vehicles", async (CreateVehicleInput input, MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateVehicleAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("wo:create");

app.MapPut("/api/vehicles/{id:long}", async (long id, UpdateVehicleInput input, MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.UpdateVehicleAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("wo:create");

// ===== 供应商 / 仓库 / 服务项目（基础资料；master:manage） =====

app.MapGet("/api/suppliers", async (string? keyword, int? page, int? size,
    ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    return Ok(await repo.ListSuppliersAsync(keyword, p, s, ct));
}).RequirePermission("master:view","purchase:view");

app.MapPost("/api/suppliers", async (SaveSupplierInput input, MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateSupplierAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapPut("/api/suppliers/{id:long}", async (long id, SaveSupplierInput input, MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.UpdateSupplierAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapGet("/api/warehouses", async (ISearchRepository repo, CancellationToken ct) =>
    Ok(await repo.ListWarehousesAsync(ct))).RequirePermission("stock:view","purchase:view","sales:view","master:view");

app.MapPost("/api/warehouses", async (SaveWarehouseInput input, MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateWarehouseAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapPut("/api/warehouses/{id:long}", async (long id, SaveWarehouseInput input, MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.UpdateWarehouseAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapGet("/api/service-items", async (string? keyword, int? page, int? size,
    ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    return Ok(await repo.ListServiceItemsAsync(keyword, p, s, ct));
}).RequirePermission("master:view","quotation:view","wo:view","card:view");

app.MapPost("/api/service-items", async (SaveServiceItemInput input, MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateServiceItemAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapPut("/api/service-items/{id:long}", async (long id, SaveServiceItemInput input, MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.UpdateServiceItemAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

// ===== 服务项目门店工时价 =====

app.MapGet("/api/service-items/{id:long}/store-prices", async (long id, MasterDataAppService svc,
    CancellationToken ct) =>
{
    try { return Ok(await svc.ListServiceItemStorePricesAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:view","quotation:view","wo:view","card:view");

app.MapPut("/api/service-items/{id:long}/store-prices/{storeId:long}",
    async (long id, long storeId, SaveServiceItemStorePriceInput input, MasterDataAppService svc,
        CancellationToken ct) =>
{
    try
    {
        return Ok(await svc.SetServiceItemStorePriceAsync(id,
            input with { StoreId = storeId }, ct));
    }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapDelete("/api/service-item-store-prices/{id:long}", async (long id, MasterDataAppService svc,
    CancellationToken ct) =>
{
    try { await svc.DeleteServiceItemStorePriceAsync(id, ct); return Ok(new { deleted = true }); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

// ===== 配件价格政策（门店价 / 生效日期 / 最低售价）=====

app.MapGet("/api/parts/{id:long}/price-policies", async (long id, MasterDataAppService svc,
    CancellationToken ct) =>
{
    try { return Ok(await svc.ListPartPricePoliciesAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:view");

app.MapPost("/api/parts/{id:long}/price-policies", async (long id, SavePartPricePolicyInput input,
    MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.SavePartPricePolicyAsync(null, id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapPut("/api/price-policies/{id:long}", async (long id, SavePartPricePolicyInput input,
    MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.UpdatePartPricePolicyAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapDelete("/api/price-policies/{id:long}", async (long id, MasterDataAppService svc,
    CancellationToken ct) =>
{
    try { await svc.DeletePartPricePolicyAsync(id, ct); return Ok(new { deleted = true }); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

// ===== 员工主属门店 / 兼管门店 =====

app.MapGet("/api/master/stores", async (MasterDataAppService svc, CancellationToken ct) =>
    Ok(await svc.ListStoreOptionsAsync(ct)))
    .RequirePermission("master:view","master:manage");

app.MapGet("/api/employees", async (MasterDataAppService svc, CancellationToken ct) =>
    Ok(await svc.ListEmployeesAsync(ct)))
    .RequirePermission("master:view");

app.MapPut("/api/employees/{id:long}/stores", async (long id, UpdateEmployeeStoresInput input,
    MasterDataAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.UpdateEmployeeStoresAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

// ===== 配件查询（选择器；支持 OE/别名检索；采购价按 data:cost:view 脱敏） =====

app.MapGet("/api/parts", async (string? keyword, int? page, int? size,
    HttpContext http, ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    var result = await repo.SearchPartsAsync(keyword, p, s, ct);
    if (await HasPermissionAsync(http, "data:cost:view")) return Ok(result);
    return Ok(result with
    {
        Rows = result.Rows.Select(r => new PartSearchRow
        {
            Id = r.Id, PartNo = r.PartNo, Name = r.Name, PinyinCode = r.PinyinCode, Brand = r.Brand,
            Spec = r.Spec, Unit = r.Unit, QualityGrade = r.QualityGrade, SerialManaged = r.SerialManaged,
            RetailPrice = r.RetailPrice, MemberPrice = r.MemberPrice, WholesalePrice = r.WholesalePrice,
            MinSalePrice = r.MinSalePrice, PurchasePrice = null, StockQty = r.StockQty,
        }).ToList(),
    });
}).RequirePermission("master:view","wo:view","quotation:view","purchase:view","sales:view","stock:view");

// ===== 配件档案（分类/主档/多码/车型适配/供货关系/图片/导入导出） =====

app.MapGet("/api/part-archive", async (string? keyword, long? categoryId, string? brand, string? qualityGrade,
    string? fitmentBrand, string? fitmentSeries, int? fitmentYear, string? engineSpec, long? supplierId,
    string? stockScope, bool? includeInactive, int? page, int? size,
    HttpContext http, PartArchiveAppService svc, CancellationToken ct) =>
{
    var query = BuildPartQuery(keyword, categoryId, brand, qualityGrade, fitmentBrand, fitmentSeries,
        fitmentYear, engineSpec, supplierId, stockScope, includeInactive, page, size);
    var result = await svc.QueryAsync(query, ct);
    if (await HasPermissionAsync(http, "data:cost:view")) return Ok(result);
    return Ok(MaskPartRows(result));
}).RequirePermission("master:manage");

app.MapGet("/api/part-archive/export", async (string? keyword, long? categoryId, string? brand,
    string? qualityGrade, string? fitmentBrand, string? fitmentSeries, int? fitmentYear, string? engineSpec,
    long? supplierId, string? stockScope, bool? includeInactive, HttpContext http,
    PartArchiveAppService svc, CancellationToken ct) =>
{
    var query = BuildPartQuery(keyword, categoryId, brand, qualityGrade, fitmentBrand, fitmentSeries,
        fitmentYear, engineSpec, supplierId, stockScope, includeInactive, 1, 10000);
    var includeCost = await HasPermissionAsync(http, "data:cost:view");
    var bytes = await svc.ExportAsync(query, includeCost, ct);
    return Results.File(bytes,
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        $"配件档案_{DateTime.Now:yyyyMMddHHmm}.xlsx");
}).RequirePermission("master:manage");

app.MapGet("/api/part-archive/import-template", async (PartArchiveAppService svc, CancellationToken ct) =>
{
    var bytes = await svc.BuildTemplateAsync(ct);
    return Results.File(bytes,
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "配件导入模板.xlsx");
}).RequirePermission("master:manage");

app.MapPost("/api/part-archive/import", async (IFormFile file, PartArchiveAppService svc,
    CancellationToken ct) =>
{
    if (file.Length == 0) return Results.BadRequest(new { error = "请上传 Excel 文件" });
    if (file.Length > 20 * 1024 * 1024)
        return Results.BadRequest(new { error = "文件超过 20MB" });
    await using var stream = file.OpenReadStream();
    try { return Ok(await svc.ImportAsync(stream, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage").DisableAntiforgery();

app.MapGet("/api/part-brands", async (PartArchiveAppService svc, CancellationToken ct) =>
    Ok(await svc.ListBrandsAsync(ct))).RequirePermission("master:manage");

app.MapGet("/api/part-supplier-options", async (PartArchiveAppService svc, CancellationToken ct) =>
    Ok(await svc.ListSuppliersAsync(ct))).RequirePermission("master:manage");

app.MapGet("/api/part-categories", async (bool? includeInactive, PartArchiveAppService svc,
    CancellationToken ct) =>
    Ok(await svc.ListCategoriesAsync(includeInactive ?? true, ct))).RequirePermission("master:manage");

app.MapPost("/api/part-categories", async (SavePartCategoryInput input, PartArchiveAppService svc,
    CancellationToken ct) =>
{
    try { return Ok(await svc.SaveCategoryAsync(null, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapPut("/api/part-categories/{id:long}", async (long id, SavePartCategoryInput input,
    PartArchiveAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.SaveCategoryAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapPost("/api/parts", async (SavePartArchiveInput input, HttpContext http,
    PartArchiveAppService svc, CancellationToken ct) =>
{
    try
    {
        var detail = await svc.CreateAsync(input, ct);
        return Ok(await HasPermissionAsync(http, "data:cost:view") ? detail : MaskPartDetail(detail));
    }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapPut("/api/parts/{id:long}", async (long id, SavePartArchiveInput input, HttpContext http,
    PartArchiveAppService svc, CancellationToken ct) =>
{
    try
    {
        var detail = await svc.UpdateAsync(id, input, ct);
        return Ok(await HasPermissionAsync(http, "data:cost:view") ? detail : MaskPartDetail(detail));
    }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapGet("/api/parts/{id:long}", async (long id, HttpContext http, PartArchiveAppService svc,
    CancellationToken ct) =>
{
    var detail = await svc.GetDetailAsync(id, ct);
    if (detail is null) return Results.NotFound();
    if (await HasPermissionAsync(http, "data:cost:view")) return Ok(detail);
    return Ok(MaskPartDetail(detail));
}).RequirePermission("master:view","wo:view","stock:view","purchase:view");

app.MapPost("/api/parts/{id:long}/images", async (long id, bool? setMain, IFormFile file,
    PartArchiveAppService svc, CancellationToken ct) =>
{
    const long maxBytes = 5 * 1024 * 1024;
    if (file.Length == 0) return Results.BadRequest(new { error = "图片为空" });
    if (file.Length > maxBytes) return Results.BadRequest(new { error = "图片不能超过 5MB" });
    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp" or ".gif"))
        return Results.BadRequest(new { error = "仅支持 jpg/png/webp/gif 图片" });

    var root = app.Environment.WebRootPath
        ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
    var dir = Path.Combine(root, "uploads", "parts", id.ToString());
    Directory.CreateDirectory(dir);
    var fileName = Guid.NewGuid().ToString("N") + ext;
    await using (var output = File.Create(Path.Combine(dir, fileName)))
        await file.CopyToAsync(output, ct);

    var url = $"/uploads/parts/{id}/{fileName}";
    try
    {
        return Ok(await svc.AddImageAsync(id, url, file.FileName, setMain ?? false, ct));
    }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage").DisableAntiforgery();

app.MapPost("/api/parts/{id:long}/images/{imageId:long}/main", async (long id, long imageId,
    PartArchiveAppService svc, CancellationToken ct) =>
{
    try { await svc.SetMainImageAsync(id, imageId, ct); return Ok(new { ok = true }); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("master:manage");

app.MapDelete("/api/parts/{id:long}/images/{imageId:long}", async (long id, long imageId,
    PartArchiveAppService svc, CancellationToken ct) =>
{
    var removed = await svc.RemoveImageAsync(id, imageId, ct);
    if (removed is null) return Results.NotFound();
    DeleteUploadedFile(removed.Url);
    return Ok(new { deleted = true });
}).RequirePermission("master:manage");

void DeleteUploadedFile(string url)
{
    if (!url.StartsWith("/uploads/", StringComparison.Ordinal)) return;
    var root = app.Environment.WebRootPath
        ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
    var rootFull = Path.GetFullPath(root);
    var full = Path.GetFullPath(Path.Combine(root, url.TrimStart('/')));
    if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)) return;
    try { if (File.Exists(full)) File.Delete(full); } catch { /* 文件删除失败不影响记录 */ }
}

// ===== 用户（技师下拉等；仅需登录身份） =====

app.MapGet("/api/users", async (string? role, HttpContext http, ISearchRepository repo, CancellationToken ct) =>
{
    if (!long.TryParse(http.Request.Headers["X-Operator-Id"], out _))
        return Results.Json(new { error = "缺少 X-Operator-Id 身份头" }, statusCode: 401);
    return Results.Ok(await repo.ListUsersAsync(role, ct));
});

app.MapPost("/api/work-orders/{id:long}/issue-materials",
    async (long id, IssueInput input, HttpContext http, InventoryAppService svc,
        WorkOrderAppService woSvc, CancellationToken ct) =>
    {
        if (await DenyIfNotAssignedAsync(http, id, woSvc, ct) is { } denied) return denied;
        try { return Ok(await svc.IssueForWorkOrderAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("stock:issue");

app.MapPost("/api/work-orders/{id:long}/return-materials",
    async (long id, ReturnInput input, HttpContext http, InventoryAppService svc,
        WorkOrderAppService woSvc, CancellationToken ct) =>
    {
        if (await DenyIfNotAssignedAsync(http, id, woSvc, ct) is { } denied) return denied;
        try { return Ok(await svc.ReturnFromWorkOrderAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("stock:return");

// ===== 审批流（△ 项：低于底价/整单优惠超限/修改结算金额/超额度挂账/退卡退款/库存调整） =====

app.MapGet("/api/approvals", async (string? tab, string? bizType, HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListApprovalsByTabAsync(tab, bizType, ct))).RequirePermission("approval:view");

app.MapGet("/api/approvals/{id:long}/cc", async (long id, HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListCcAsync(id, ct))).RequirePermission("approval:view");

app.MapPost("/api/approvals/{id:long}/cc", async (long id, CcInput input, HttpContext http,
    HardRulesAppService hard, CancellationToken ct) =>
{
    var uid = input.OperatorId ?? (long.TryParse(http.Request.Headers["X-Operator-Id"], out var parsed) ? parsed : 1);
    try { return Ok(await hard.AddCcAsync(id, input.UserIds, uid, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("approval:submit", "approval:approve");

app.MapGet("/api/approvals/pending", async (string? bizType, ApprovalAppService svc, CancellationToken ct) =>
    Ok(await svc.GetPendingAsync(bizType, ct))).RequirePermission("approval:view");

app.MapGet("/api/approvals/{id:long}", async (long id, ApprovalAppService svc, CancellationToken ct) =>
{
    var dto = await svc.GetAsync(id, ct);
    return dto is null ? Results.NotFound() : Ok(dto);
}).RequirePermission("approval:view");

app.MapPost("/api/approvals/{id:long}/approve",
    async (long id, ApproveInput input, ApprovalAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.ApproveAsync(id, input.ApproverId, input.Comment, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("approval:approve");

app.MapPost("/api/approvals/{id:long}/reject",
    async (long id, ApproveInput input, ApprovalAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.RejectAsync(id, input.ApproverId, input.Comment, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("approval:approve");

app.MapPost("/api/quotations/{id:long}/price-approvals",
    async (long id, ReasonInput input, ApprovalAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.SubmitQuotationPriceAsync(id, input.Reason, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("quotation:manage");

app.MapPost("/api/work-orders/{id:long}/discounts",
    async (long id, DiscountInput input, ApprovalAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.SubmitWoDiscountAsync(id, input.DiscountAmount, input.Reason, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("wo:discount");

app.MapPost("/api/settlements/{id:long}/amount-adjustments",
    async (long id, AdjustInput input, ApprovalAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.SubmitSettlementAdjustAsync(id, input.NewAmount, input.Reason, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("settle:adjust");

app.MapPost("/api/settlements/{id:long}/credit-approvals",
    async (long id, ReasonInput input, ApprovalAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.SubmitCreditAsync(id, input.Reason, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("settle:credit");

app.MapPost("/api/cards/{cardNo}/refund-requests",
    async (string cardNo, ReasonInput input, ApprovalAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.SubmitCardRefundAsync(cardNo, input.Reason, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("approval:submit");

app.MapPost("/api/stock-adjustments",
    async (StockAdjustInput input, ApprovalAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.SubmitStockAdjustAsync(input.PartId, input.WarehouseId, input.NewQty, input.Reason, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("stock:adjust");

app.MapPost("/api/price-adjustments",
    async (PriceAdjustInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.SubmitPriceAdjustAsync(input, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("approval:submit", "master:manage");

app.MapPost("/api/customers/merge-requests",
    async (MergeRequestInput input, HttpContext http, HardRulesAppService hard, CancellationToken ct) =>
    {
        var uid = input.OperatorId ?? (long.TryParse(http.Request.Headers["X-Operator-Id"], out var parsed) ? parsed : 1);
        try { return Ok(await hard.SubmitCustomerMergeAsync(input.SourceId, input.TargetId, input.Reason, uid, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("approval:submit", "master:manage");

// ===== 审计日志（append-only，查看需 audit:view） =====

app.MapGet("/api/audit-logs", async (string? bizType, string? keyword, string? from, string? to,
    int? page, int? size, HardRulesAppService hard, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    DateTime? fromD = DateTime.TryParse(from, out var f) ? f : null;
    DateTime? toD = DateTime.TryParse(to, out var t) ? t.Date.AddDays(1).AddTicks(-1) : null;
    return Ok(await hard.ListAuditLogsAsync(bizType, keyword, fromD, toD, p, s, ct));
}).RequirePermission("audit:view");

// ===== 保险理赔（台账/立案定损/保司协议价） =====

app.MapGet("/api/insurers", async (InsuranceAppService svc, CancellationToken ct) =>
    Ok(await svc.ListInsurersAsync(ct))).RequirePermission("intake:view","quotation:view","insurance:view","wo:view");

app.MapGet("/api/insurance/claims", async (string? status, string? keyword, int? page, int? size,
    InsuranceAppService svc, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    return Ok(await svc.ListClaimsAsync(status, keyword, p, s, ct));
}).RequirePermission("insurance:view");

app.MapPost("/api/work-orders/{id:long}/insurance-claims",
    async (long id, RegisterClaimInput input, InsuranceAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.RegisterClaimAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("insurance:manage");

app.MapGet("/api/insurers/{id:long}/agreement", async (long id, string? carLevel,
    InsuranceAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.GetAgreementAsync(id, carLevel, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("insurance:view","quotation:view");

app.MapGet("/api/insurer-prices", async (long? insurerId, InsuranceAppService svc, CancellationToken ct) =>
    Ok(await svc.ListPricesAsync(insurerId, ct))).RequirePermission("insurance:view");

app.MapPost("/api/insurer-prices", async (SaveInsurerPriceInput input, InsuranceAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreatePriceAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("insurance:price");

app.MapPut("/api/insurer-prices/{id:long}",
    async (long id, SaveInsurerPriceInput input, InsuranceAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.UpdatePriceAsync(id, input, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("insurance:price");

app.MapDelete("/api/insurer-prices/{id:long}", async (long id, InsuranceAppService svc, CancellationToken ct) =>
{
    try { await svc.DeletePriceAsync(id, ct); return Ok(new { deleted = true }); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("insurance:price");

// ===== 销售单（单独买配件，出库联动 stock：sale_out 流水） =====
app.MapGet("/api/sales-orders", async (string? status, string? keyword, int? page, int? size,
    ISearchRepository repo, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    return Ok(await repo.ListSalesOrdersAsync(status, keyword, p, s, ct));
}).RequirePermission("sales:view");

app.MapPost("/api/sales-orders", async (CreateSoInput input, SalesOrderAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("sales:manage");

app.MapGet("/api/sales-orders/{id:long}", async (long id, SalesOrderAppService svc, CancellationToken ct) =>
{
    var dto = await svc.GetAsync(id, ct);
    return dto is null ? Results.NotFound() : Ok(dto);
}).RequirePermission("sales:view");

app.MapPost("/api/sales-orders/{id:long}/confirm", async (long id, SalesOrderAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.ConfirmAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("sales:manage");

app.MapPost("/api/sales-orders/{id:long}/ship",
    async (long id, ShipSoInput input, SalesOrderAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.ShipAsync(id, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("sales:ship");

app.MapPost("/api/sales-orders/{id:long}/settlement",
    async (long id, CreateSettlementInput input, SettlementAppService svc, CancellationToken ct) =>
    {
        try { return Ok(await svc.CreateFromSalesOrderAsync(id, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("settle:create");

// ===== 销售退货（原单退货/无单退货审批/退款） =====

app.MapGet("/api/sales-returns", async (HardRulesAppService hard, CancellationToken ct) =>
    Ok(await hard.ListSalesReturnsAsync(ct))).RequirePermission("sales:view");

app.MapPost("/api/sales-returns", async (SalesReturnInput input, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.CreateSalesReturnAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("sales:return");

app.MapPost("/api/sales-returns/no-source-requests",
    async (NoSourceReturnRequestInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.RequestNoSourceReturnAsync(input, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("sales:return");

app.MapPost("/api/sales-returns/no-source",
    async (long approvalId, NoSourceReturnRequestInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.CreateNoSourceReturnAsync(input, approvalId, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("sales:return");

app.MapGet("/api/sales-returns/{id:long}", async (long id, HardRulesAppService hard, CancellationToken ct) =>
{
    try { return Ok(await hard.GetSalesReturnAsync(id, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("sales:view");

app.MapPost("/api/sales-returns/{id:long}/refund",
    async (long id, OperatorInput input, HardRulesAppService hard, CancellationToken ct) =>
    {
        try { return Ok(await hard.RefundSalesReturnAsync(id, input.OperatorId, ct)); }
        catch (DomainException ex) { return Fail(ex); }
    }).RequirePermission("sales:return");

// ===== 报表域（report:view；呆滞件成本按 data:cost:view 脱敏） =====

app.MapGet("/api/reports/daily-revenue", async (string? from, string? to, ReportsAppService svc, CancellationToken ct) =>
{
    var (f, t) = ParseDateRange(from, to);
    return Ok(await svc.DailyRevenueAsync(f, t, ct));
}).RequirePermission("report:revenue");

app.MapGet("/api/reports/tech-performance", async (string? from, string? to, HttpContext http,
    IStoreContext sc, ReportsAppService svc, CancellationToken ct) =>
{
    var (f, t) = ParseDateRange(from, to);
    long? techId = await HasPermissionAsync(http, "data:report:all:view") ? null : sc.UserId;
    return Ok(await svc.TechPerformanceAsync(f, t, techId, ct));
}).RequirePermission("report:tech");

app.MapGet("/api/reports/slow-moving", async (int? days, HttpContext http, ReportsAppService svc, CancellationToken ct) =>
{
    var rows = await svc.SlowMovingAsync(days ?? 90, ct);
    if (await HasPermissionAsync(http, "data:cost:view")) return Ok(rows);
    return Ok(rows.Select(r => new
    {
        r.PartId, r.PartNo, r.PartName, r.WarehouseId, r.WarehouseName, r.Qty,
        CostAmount = (decimal?)null, r.LastOutAt, r.IdleDays,
    }));
}).RequirePermission("report:slow-moving");

app.MapGet("/api/reports/customer-ranking", async (string? from, string? to, int? top,
    HttpContext http, IStoreContext sc, ReportsAppService svc, CancellationToken ct) =>
{
    var (f, t) = ParseDateRange(from, to);
    long? saId = await HasPermissionAsync(http, "data:report:all:view") ? null : sc.UserId;
    return Ok(await svc.CustomerRankingAsync(f, t, top ?? 10, saId, ct));
}).RequirePermission("report:customer");

// ===== 员工提成（阶段5；本人+finance+manager 可见，规则 finance △ / manager ✓） =====

app.MapGet("/api/commissions", async (string? from, string? to, long? userId, string? status,
    string? sourceType, string? commissionType, string? keyword, int? page, int? size,
    CommissionAppService svc, CancellationToken ct) =>
{
    var (p, s) = ParsePaging(page, size);
    return Ok(await svc.ListRecordsAsync(ParseOptDate(from), ParseOptDate(to), userId, status,
        sourceType, commissionType, keyword, p, s, ct));
}).RequirePermission("commission:view");

app.MapGet("/api/commissions/my", async (string? from, string? to, string? status,
    string? sourceType, string? commissionType, string? keyword, int? page, int? size,
    HttpContext http, CommissionAppService svc, CancellationToken ct) =>
{
    var uid = long.TryParse(http.Request.Headers["X-Operator-Id"], out var parsed) ? parsed : 0;
    var (p, s) = ParsePaging(page, size);
    return Ok(await svc.ListRecordsAsync(ParseOptDate(from), ParseOptDate(to), uid, status,
        sourceType, commissionType, keyword, p, s, ct));
}).RequirePermission("commission:self");

app.MapGet("/api/commissions/summary", async (string? from, string? to, long? userId,
    string? commissionType, string? sourceType, string? keyword,
    CommissionAppService svc, CancellationToken ct) =>
    Ok(await svc.SummaryAsync(ParseOptDate(from), ParseOptDate(to), userId, commissionType,
        sourceType, keyword, ct))).RequirePermission("commission:view");

app.MapGet("/api/commissions/my-summary", async (string? from, string? to,
    string? commissionType, string? sourceType, string? keyword,
    HttpContext http, CommissionAppService svc, CancellationToken ct) =>
{
    var uid = long.TryParse(http.Request.Headers["X-Operator-Id"], out var parsed) ? parsed : 0;
    return Ok(await svc.SummaryAsync(ParseOptDate(from), ParseOptDate(to), uid, commissionType,
        sourceType, keyword, ct));
}).RequirePermission("commission:self");

app.MapPost("/api/commissions/confirm", async (CommissionBatchInput input,
    CommissionAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.ConfirmAsync(input.Ids, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("commission:settle");

app.MapPost("/api/commissions/pay", async (CommissionBatchInput input,
    CommissionAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.PayAsync(input.Ids, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("commission:settle");

app.MapGet("/api/commission-rules", async (bool? includeInactive, string? commissionType,
    CommissionAppService svc, CancellationToken ct) =>
    Ok(await svc.ListRulesAsync(includeInactive ?? false, commissionType, ct)))
    .RequirePermission("commission:view", "commission:rule");

app.MapPost("/api/commission-rules", async (SaveCommissionRuleInput input,
    CommissionAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.CreateRuleAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("commission:rule");

app.MapPut("/api/commission-rules/{id:long}", async (long id, SaveCommissionRuleInput input,
    CommissionAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.UpdateRuleAsync(id, input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("commission:rule");

app.MapDelete("/api/commission-rules/{id:long}", async (long id,
    CommissionAppService svc, CancellationToken ct) =>
{
    try
    {
        await svc.DisableRuleAsync(id, ct);
        return Ok(new { id, isActive = false });
    }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("commission:rule");

app.MapPost("/api/commission-rules/requests", async (CommissionRuleRequestInput input,
    CommissionAppService svc, CancellationToken ct) =>
{
    try { return Ok(await svc.SubmitRuleRequestAsync(input, ct)); }
    catch (DomainException ex) { return Fail(ex); }
}).RequirePermission("commission:view");

// 前端路由回退：非 /api 未命中一律回 index.html（SPA）；/api 未命中返回 JSON 404
app.MapFallback(async context =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        await context.Response.WriteAsJsonAsync(new { error = "接口不存在" });
        return;
    }
    var webRoot = app.Environment.WebRootPath
        ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
    var index = Path.Combine(webRoot, "index.html");
    if (File.Exists(index))
    {
        context.Response.ContentType = "text/html; charset=utf-8";
        await context.Response.SendFileAsync(index);
    }
    else
    {
        await context.Response.WriteAsync("前端未构建：在 web/ 目录执行 npm run build 后将 dist 复制到 src/PartsFlow.Api/wwwroot");
    }
});

app.Run();

public record TransitionInput(string To, string Action, long OperatorId, string? Remark = null);
public record ConfirmAddOnInput(string Evidence, long OperatorId);
public record EvidenceInput(string Evidence, long OperatorId = 1);
public record ConvertInput(int IntakeMileage, long OperatorId, string? WoType = null);
public record CreateSettlementInput(long OperatorId, decimal? DeductibleAmount = null);
public record CashierInput(long CashierId, long? ApprovalId = null);
public record ApproveInput(long ApproverId, string? Comment = null);
public record ReasonInput(long OperatorId, string Reason);
public record DiscountInput(decimal DiscountAmount, string Reason, long OperatorId);
public record AdjustInput(decimal NewAmount, string Reason, long OperatorId);
public record StockAdjustInput(long PartId, long? WarehouseId, decimal NewQty, string Reason, long OperatorId);
public record ShipSoInput(long OperatorId);
public record OperatorInput(long OperatorId = 1);
public record OperatorReasonInput(long OperatorId = 1, string? Reason = null);
public record VoidInput(string Reason, long? OperatorId = null);
public record UpdateQuotationInput(List<QuotationItemInput> Items);
public record CcInput(List<long> UserIds, long? OperatorId = null);
public record MergeRequestInput(long SourceId, long TargetId, string Reason, long? OperatorId = null);
public record ToleranceInput(decimal Pct);

// ===== RBAC 鉴权（操作码见 docs/permission-matrix.md）=====

public record PermissionRequirement(params string[] Codes);

public static class PermissionExtensions
{
    public static RouteHandlerBuilder RequirePermission(this RouteHandlerBuilder builder, params string[] codes) =>
        builder.AddEndpointFilter<PermissionFilter>().WithMetadata(new PermissionRequirement(codes));
}

public class PermissionFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var requirement = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<PermissionRequirement>();
        if (requirement is null)
            return await next(context);

        // 网关层身份：演示口径从 X-Operator-Id 头取用户，生产替换为登录态/JWT
        if (!long.TryParse(context.HttpContext.Request.Headers["X-Operator-Id"], out var userId))
            return Results.Json(new { error = "缺少 X-Operator-Id 身份头" }, statusCode: 401);

        var auth = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
        var codes = requirement.Codes;
        if (codes.Length == 0) return await next(context);
        if (codes.Length == 1)
        {
            if (!await auth.HasPermissionAsync(userId, codes[0], context.HttpContext.RequestAborted))
                return Results.Json(new { error = $"用户 {userId} 无权限 {codes[0]}" }, statusCode: 403);
            return await next(context);
        }
        foreach (var code in codes)
        {
            if (await auth.HasPermissionAsync(userId, code, context.HttpContext.RequestAborted))
                return await next(context);
        }
        return Results.Json(new { error = $"用户 {userId} 无权限 {string.Join(" 或 ", codes)}" }, statusCode: 403);
    }
}
