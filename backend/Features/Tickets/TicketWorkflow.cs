namespace OfficeHelpdesk.Api.Features.Tickets;

public sealed record Actor(string UserId, bool IsTechnician);
public enum WorkflowOutcome { Ok, Forbidden, InvalidState, InvalidInput }
public enum SlaState { OnTrack, AtRisk, Breached, Paused, None }

/// <summary>
/// Pure ticket rules. Methods mutate the ticket on <see cref="WorkflowOutcome.Ok"/> only;
/// the caller owns Version, activities, and persistence.
/// </summary>
public static class TicketWorkflow
{
    public static readonly TimeSpan AutoCloseAfter = TimeSpan.FromDays(3);

    public static TimeSpan Target(TicketPriority priority) => priority switch
    {
        TicketPriority.High => TimeSpan.FromHours(4),
        TicketPriority.Normal => TimeSpan.FromHours(24),
        _ => TimeSpan.FromHours(72)
    };

    public static TicketPriority PriorityFor(TicketImpact impact) => impact switch
    {
        TicketImpact.WholeOffice => TicketPriority.High,
        TicketImpact.MyTeam => TicketPriority.Normal,
        _ => TicketPriority.Low
    };

    public static void Open(Ticket ticket, string reporterId, TicketImpact impact, DateTime now)
    {
        ticket.CreatedById = reporterId;
        ticket.Impact = impact;
        ticket.Priority = PriorityFor(impact);
        ticket.Status = TicketStatus.New;
        ticket.CreatedAt = ticket.UpdatedAt = now;
        ticket.SlaStartedAt = now;
        ticket.DueAt = now + Target(ticket.Priority);
    }

    public static WorkflowOutcome Claim(Ticket ticket, Actor actor, DateTime now)
    {
        if (!actor.IsTechnician) return WorkflowOutcome.Forbidden;
        if (ticket.Status != TicketStatus.New || ticket.AssignedToId is not null) return WorkflowOutcome.InvalidState;
        ticket.AssignedToId = actor.UserId;
        ticket.Status = TicketStatus.InProgress;
        return WorkflowOutcome.Ok;
    }

    public static WorkflowOutcome Assign(Ticket ticket, Actor actor, string technicianId, DateTime now)
    {
        if (!actor.IsTechnician) return WorkflowOutcome.Forbidden;
        if (ticket.Status is not (TicketStatus.New or TicketStatus.InProgress or TicketStatus.WaitingOnEmployee))
            return WorkflowOutcome.InvalidState;
        ticket.AssignedToId = technicianId;
        if (ticket.Status == TicketStatus.New) ticket.Status = TicketStatus.InProgress;
        return WorkflowOutcome.Ok;
    }

    public static WorkflowOutcome Unassign(Ticket ticket, Actor actor, DateTime now)
    {
        if (!actor.IsTechnician) return WorkflowOutcome.Forbidden;
        if (ticket.AssignedToId is null || ticket.Status is not (TicketStatus.InProgress or TicketStatus.WaitingOnEmployee))
            return WorkflowOutcome.InvalidState;
        Resume(ticket, now);
        ticket.AssignedToId = null;
        ticket.Status = TicketStatus.New;
        return WorkflowOutcome.Ok;
    }

    public static WorkflowOutcome Triage(Ticket ticket, Actor actor, TicketPriority? priority, TicketCategory? category, DateTime now)
    {
        if (!actor.IsTechnician) return WorkflowOutcome.Forbidden;
        if (ticket.Status is TicketStatus.Resolved or TicketStatus.Closed) return WorkflowOutcome.InvalidState;
        if (priority is null && category is null) return WorkflowOutcome.InvalidInput;
        if (priority is { } newPriority && newPriority != ticket.Priority)
        {
            ticket.Priority = newPriority;
            ticket.DueAt = ticket.SlaStartedAt + Target(newPriority) + TimeSpan.FromTicks(ticket.TotalPausedTicks);
        }
        if (category is { } newCategory) ticket.Category = newCategory;
        return WorkflowOutcome.Ok;
    }

    public static WorkflowOutcome RequestInfo(Ticket ticket, Actor actor, DateTime now)
    {
        if (!IsAssignee(ticket, actor)) return WorkflowOutcome.Forbidden;
        if (ticket.Status != TicketStatus.InProgress) return WorkflowOutcome.InvalidState;
        ticket.Status = TicketStatus.WaitingOnEmployee;
        ticket.PausedSince = now;
        return WorkflowOutcome.Ok;
    }

    public static WorkflowOutcome Reply(Ticket ticket, Actor actor, bool isInternal, DateTime now)
    {
        var allowed = isInternal ? actor.IsTechnician : IsReporter(ticket, actor) || IsAssignee(ticket, actor);
        if (!allowed) return WorkflowOutcome.Forbidden;
        if (ticket.Status == TicketStatus.Closed) return WorkflowOutcome.InvalidState;
        if (!isInternal && IsReporter(ticket, actor) && ticket.Status == TicketStatus.WaitingOnEmployee)
        {
            Resume(ticket, now);
            ticket.Status = TicketStatus.InProgress;
        }
        return WorkflowOutcome.Ok;
    }

    public static WorkflowOutcome Resolve(Ticket ticket, Actor actor, DateTime now)
    {
        if (!IsAssignee(ticket, actor)) return WorkflowOutcome.Forbidden;
        if (ticket.Status is not (TicketStatus.InProgress or TicketStatus.WaitingOnEmployee)) return WorkflowOutcome.InvalidState;
        Resume(ticket, now);
        ticket.Status = TicketStatus.Resolved;
        ticket.ResolvedAt = now;
        return WorkflowOutcome.Ok;
    }

    public static WorkflowOutcome Confirm(Ticket ticket, Actor actor, DateTime now)
    {
        if (!IsReporter(ticket, actor)) return WorkflowOutcome.Forbidden;
        if (ticket.Status != TicketStatus.Resolved) return WorkflowOutcome.InvalidState;
        Close(ticket, now);
        return WorkflowOutcome.Ok;
    }

    public static WorkflowOutcome Reopen(Ticket ticket, Actor actor, DateTime now)
    {
        if (!IsReporter(ticket, actor)) return WorkflowOutcome.Forbidden;
        if (ticket.Status != TicketStatus.Resolved) return WorkflowOutcome.InvalidState;
        ticket.Status = TicketStatus.InProgress;
        ticket.SlaStartedAt = now;
        ticket.DueAt = now + Target(ticket.Priority);
        ticket.TotalPausedTicks = 0;
        ticket.PausedSince = null;
        return WorkflowOutcome.Ok;
    }

    public static bool TryAutoClose(Ticket ticket, DateTime now)
    {
        if (ticket.Status != TicketStatus.Resolved || ticket.ResolvedAt is not { } resolvedAt || resolvedAt + AutoCloseAfter > now)
            return false;
        Close(ticket, now);
        return true;
    }

    public static SlaState Sla(Ticket ticket, DateTime now)
    {
        if (ticket.Status is TicketStatus.Resolved or TicketStatus.Closed || ticket.DueAt is not { } dueAt) return SlaState.None;
        if (ticket.PausedSince is not null) return SlaState.Paused;
        if (now > dueAt) return SlaState.Breached;
        return dueAt - now < Target(ticket.Priority) / 4 ? SlaState.AtRisk : SlaState.OnTrack;
    }

    public static IReadOnlyList<string> AllowedActions(Ticket ticket, Actor actor)
    {
        var actions = new List<string>();
        var working = ticket.Status is TicketStatus.InProgress or TicketStatus.WaitingOnEmployee;
        var triageable = working || ticket.Status == TicketStatus.New;
        var open = ticket.Status != TicketStatus.Closed;
        var assignee = IsAssignee(ticket, actor);
        var reporter = IsReporter(ticket, actor);
        var resolved = ticket.Status == TicketStatus.Resolved;

        if (actor.IsTechnician && ticket.Status == TicketStatus.New && ticket.AssignedToId is null) actions.Add("claim");
        if (actor.IsTechnician && triageable) actions.Add("assign");
        if (actor.IsTechnician && working && ticket.AssignedToId is not null) actions.Add("unassign");
        if (actor.IsTechnician && triageable) actions.Add("triage");
        if (assignee && ticket.Status == TicketStatus.InProgress) actions.Add("requestInfo");
        if (open && (reporter || assignee)) actions.Add("reply");
        if (open && actor.IsTechnician) actions.Add("internalNote");
        if (assignee && working) actions.Add("resolve");
        if (reporter && resolved) actions.AddRange(["confirm", "reopen"]);
        return actions;
    }

    private static bool IsReporter(Ticket ticket, Actor actor) => ticket.CreatedById == actor.UserId;
    private static bool IsAssignee(Ticket ticket, Actor actor) => actor.IsTechnician && ticket.AssignedToId == actor.UserId;

    private static void Close(Ticket ticket, DateTime now)
    {
        ticket.Status = TicketStatus.Closed;
        ticket.ClosedAt = now;
    }

    private static void Resume(Ticket ticket, DateTime now)
    {
        if (ticket.PausedSince is not { } since) return;
        var paused = now - since;
        ticket.DueAt += paused;
        ticket.TotalPausedTicks += paused.Ticks;
        ticket.PausedSince = null;
    }
}
