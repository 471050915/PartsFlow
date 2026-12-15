namespace PartsFlow.Domain.WorkOrders;

public enum WorkOrderType { Repair, Maintain, Carwash, Insurance, Rework }

public enum WorkOrderStatus
{
    Created, Inspecting, Quoted, LossAssessed, Confirming,
    WaitingParts, Working, Adding, WaitingSupplement,
    Completed, Qc, Settling, Settled, Delivered, Closed, Cancelled
}

public enum WorkOrderItemType { Part, Labor, AuxMaterial, ManageFee, Other, Outsource }

public enum WorkOrderItemSource { Intake, Add, Supplement }

public enum WorkOrderConfirmStatus { Pending, Confirmed, Rejected }

public enum WorkOrderItemStatus { Open, Done, Cancelled }
