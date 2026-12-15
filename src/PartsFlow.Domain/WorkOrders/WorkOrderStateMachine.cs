namespace PartsFlow.Domain.WorkOrders;

public static class WorkOrderStateMachine
{
    public static readonly IReadOnlyDictionary<WorkOrderStatus, WorkOrderStatus[]> Allowed =
        new Dictionary<WorkOrderStatus, WorkOrderStatus[]>
        {
            [WorkOrderStatus.Created] = new[] { WorkOrderStatus.Inspecting, WorkOrderStatus.Working, WorkOrderStatus.Settling, WorkOrderStatus.Cancelled },
            [WorkOrderStatus.Inspecting] = new[] { WorkOrderStatus.Quoted, WorkOrderStatus.Working, WorkOrderStatus.Cancelled },
            [WorkOrderStatus.Quoted] = new[] { WorkOrderStatus.Confirming, WorkOrderStatus.LossAssessed, WorkOrderStatus.Cancelled },
            [WorkOrderStatus.LossAssessed] = new[] { WorkOrderStatus.Confirming, WorkOrderStatus.Cancelled },
            [WorkOrderStatus.Confirming] = new[] { WorkOrderStatus.Working, WorkOrderStatus.WaitingParts, WorkOrderStatus.Quoted, WorkOrderStatus.Cancelled },
            [WorkOrderStatus.WaitingParts] = new[] { WorkOrderStatus.Working, WorkOrderStatus.Cancelled },
            [WorkOrderStatus.Working] = new[] { WorkOrderStatus.Adding, WorkOrderStatus.WaitingSupplement, WorkOrderStatus.Completed, WorkOrderStatus.Cancelled },
            [WorkOrderStatus.Adding] = new[] { WorkOrderStatus.Working, WorkOrderStatus.Cancelled },
            [WorkOrderStatus.WaitingSupplement] = new[] { WorkOrderStatus.Working, WorkOrderStatus.Cancelled },
            [WorkOrderStatus.Completed] = new[] { WorkOrderStatus.Qc },
            [WorkOrderStatus.Qc] = new[] { WorkOrderStatus.Settling, WorkOrderStatus.Working },
            [WorkOrderStatus.Settling] = new[] { WorkOrderStatus.Settled },
            [WorkOrderStatus.Settled] = new[] { WorkOrderStatus.Delivered, WorkOrderStatus.Settling },
            [WorkOrderStatus.Delivered] = new[] { WorkOrderStatus.Closed },
            [WorkOrderStatus.Closed] = Array.Empty<WorkOrderStatus>(),
            [WorkOrderStatus.Cancelled] = Array.Empty<WorkOrderStatus>(),
        };

    public static bool CanTransition(WorkOrderStatus from, WorkOrderStatus to) =>
        Allowed.TryGetValue(from, out var nexts) && nexts.Contains(to);

    public static readonly WorkOrderStatus[] Suspended =
    {
        WorkOrderStatus.Confirming, WorkOrderStatus.WaitingParts,
        WorkOrderStatus.Adding, WorkOrderStatus.WaitingSupplement
    };
}
