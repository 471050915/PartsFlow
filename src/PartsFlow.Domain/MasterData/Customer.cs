using PartsFlow.Domain.Common;

namespace PartsFlow.Domain.MasterData;

public enum CustomerType { Individual, Fleet, Insurer, Peer }

public class Customer : BaseEntity
{
    public string CustomerNo { get; set; } = null!;
    public CustomerType CustType { get; set; }
    public string Name { get; set; } = null!;
    public string Phone { get; set; } = null!;
    public string? IdCardNo { get; set; }
    public string? Addr { get; set; }
    public decimal CreditLimit { get; set; }
    public long? MemberLevelId { get; set; }
    public string? Tags { get; set; }
    public string? Remark { get; set; }
    public long? MergedIntoId { get; set; }
}

public class Vehicle : BaseEntity
{
    public long CustomerId { get; set; }
    public string PlateNo { get; set; } = null!;
    public string? Vin { get; set; }
    public string? Brand { get; set; }
    public string? Series { get; set; }
    public string? ModelYear { get; set; }
    public string? EngineNo { get; set; }
    public string? Displacement { get; set; }
    public string? CarType { get; set; }
    public string? CarLevel { get; set; }
    public DateOnly? InsureExpireDate { get; set; }
    public DateOnly? InspectExpireDate { get; set; }
    public string? Remark { get; set; }
}
