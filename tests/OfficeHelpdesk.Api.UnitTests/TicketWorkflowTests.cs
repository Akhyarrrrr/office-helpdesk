using OfficeHelpdesk.Api.Features.Tickets;

namespace OfficeHelpdesk.Api.UnitTests;

public sealed class TicketWorkflowTests
{
    private static readonly DateTime T0 = new(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly Actor Reporter = new("emp-1", false);
    private static readonly Actor OtherEmployee = new("emp-2", false);
    private static readonly Actor Tech1 = new("tech-1", true);
    private static readonly Actor Tech2 = new("tech-2", true);

    private static Ticket NewTicket(TicketImpact impact = TicketImpact.MyTeam)
    {
        var ticket = new Ticket();
        TicketWorkflow.Open(ticket, Reporter.UserId, impact, T0);
        return ticket;
    }

    private static Ticket InProgress()
    {
        var ticket = NewTicket();
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Claim(ticket, Tech1, T0));
        return ticket;
    }

    private static Ticket Waiting(DateTime at)
    {
        var ticket = InProgress();
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.RequestInfo(ticket, Tech1, at));
        return ticket;
    }

    private static Ticket Resolved(DateTime at)
    {
        var ticket = InProgress();
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Resolve(ticket, Tech1, at));
        return ticket;
    }

    private static Ticket Closed()
    {
        var ticket = Resolved(T0.AddHours(1));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Confirm(ticket, Reporter, T0.AddHours(2)));
        return ticket;
    }

    [Theory]
    [InlineData(TicketPriority.High, 4)]
    [InlineData(TicketPriority.Normal, 24)]
    [InlineData(TicketPriority.Low, 72)]
    public void Target_depends_on_priority(TicketPriority priority, int hours) =>
        Assert.Equal(TimeSpan.FromHours(hours), TicketWorkflow.Target(priority));

    [Theory]
    [InlineData(TicketImpact.JustMe, TicketPriority.Low, 72)]
    [InlineData(TicketImpact.MyTeam, TicketPriority.Normal, 24)]
    [InlineData(TicketImpact.WholeOffice, TicketPriority.High, 4)]
    public void Open_derives_priority_and_due_date_from_impact(TicketImpact impact, TicketPriority priority, int hours)
    {
        var ticket = NewTicket(impact);

        Assert.Equal(TicketStatus.New, ticket.Status);
        Assert.Equal(priority, ticket.Priority);
        Assert.Equal(impact, ticket.Impact);
        Assert.Equal(Reporter.UserId, ticket.CreatedById);
        Assert.Equal(T0, ticket.CreatedAt);
        Assert.Equal(T0.AddHours(hours), ticket.DueAt);
        Assert.Equal(TicketPriority.Low, TicketWorkflow.PriorityFor(TicketImpact.JustMe));
    }

    [Fact]
    public void Claim_assigns_a_new_unassigned_ticket_to_the_technician()
    {
        var ticket = NewTicket();
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Claim(ticket, Tech1, T0));
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(Tech1.UserId, ticket.AssignedToId);
    }

    [Fact]
    public void Claim_rejects_employees_and_tickets_that_are_not_new_or_are_already_assigned()
    {
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Claim(NewTicket(), Reporter, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Claim(InProgress(), Tech2, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Claim(Closed(), Tech2, T0));
    }

    [Fact]
    public void Assign_moves_new_to_in_progress_and_keeps_waiting()
    {
        var fresh = NewTicket();
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Assign(fresh, Tech1, Tech2.UserId, T0));
        Assert.Equal(TicketStatus.InProgress, fresh.Status);
        Assert.Equal(Tech2.UserId, fresh.AssignedToId);

        var waiting = Waiting(T0.AddHours(1));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Assign(waiting, Tech2, Tech2.UserId, T0.AddHours(2)));
        Assert.Equal(TicketStatus.WaitingOnEmployee, waiting.Status);
        Assert.Equal(Tech2.UserId, waiting.AssignedToId);
    }

    [Fact]
    public void Assign_rejects_employees_and_resolved_or_closed_tickets()
    {
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Assign(NewTicket(), Reporter, Tech1.UserId, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Assign(Resolved(T0), Tech1, Tech2.UserId, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Assign(Closed(), Tech1, Tech2.UserId, T0));
    }

    [Fact]
    public void Unassign_returns_the_ticket_to_new_and_resumes_a_pause()
    {
        var ticket = Waiting(T0.AddHours(1));
        var due = ticket.DueAt;

        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Unassign(ticket, Tech2, T0.AddHours(3)));

        Assert.Equal(TicketStatus.New, ticket.Status);
        Assert.Null(ticket.AssignedToId);
        Assert.Null(ticket.PausedSince);
        Assert.Equal(due + TimeSpan.FromHours(2), ticket.DueAt);
    }

    [Fact]
    public void Unassign_rejects_employees_unassigned_and_resolved_tickets()
    {
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Unassign(InProgress(), Reporter, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Unassign(NewTicket(), Tech1, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Unassign(Resolved(T0), Tech1, T0));
    }

    [Fact]
    public void Triage_changes_category_without_touching_the_due_date()
    {
        var ticket = NewTicket();
        var due = ticket.DueAt;
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Triage(ticket, Tech1, null, TicketCategory.Network, T0));
        Assert.Equal(TicketCategory.Network, ticket.Category);
        Assert.Equal(due, ticket.DueAt);
    }

    [Fact]
    public void Triage_priority_change_recomputes_due_date_from_creation_plus_paused_time()
    {
        var ticket = Waiting(T0.AddHours(1));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reply(ticket, Reporter, false, T0.AddHours(2)));
        Assert.Equal(TimeSpan.FromHours(1).Ticks, ticket.TotalPausedTicks);

        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Triage(ticket, Tech1, TicketPriority.High, null, T0.AddHours(3)));

        Assert.Equal(TicketPriority.High, ticket.Priority);
        Assert.Equal(T0.AddHours(4 + 1), ticket.DueAt);
    }

    [Fact]
    public void Triage_rejects_empty_input_employees_and_finished_tickets()
    {
        Assert.Equal(WorkflowOutcome.InvalidInput, TicketWorkflow.Triage(NewTicket(), Tech1, null, null, T0));
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Triage(NewTicket(), Reporter, TicketPriority.High, null, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Triage(Resolved(T0), Tech1, TicketPriority.High, null, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Triage(Closed(), Tech1, null, TicketCategory.Other, T0));
    }

    [Fact]
    public void RequestInfo_waits_on_the_employee_and_pauses_the_clock()
    {
        var ticket = InProgress();
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.RequestInfo(ticket, Tech1, T0.AddHours(1)));
        Assert.Equal(TicketStatus.WaitingOnEmployee, ticket.Status);
        Assert.Equal(T0.AddHours(1), ticket.PausedSince);
        Assert.Equal(SlaState.Paused, TicketWorkflow.Sla(ticket, T0.AddDays(10)));
    }

    [Fact]
    public void RequestInfo_rejects_non_assignees_and_wrong_states()
    {
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.RequestInfo(InProgress(), Tech2, T0));
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.RequestInfo(InProgress(), Reporter, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.RequestInfo(Resolved(T0), Tech1, T0));
    }

    [Fact]
    public void Pausing_twice_is_rejected_and_keeps_the_first_pause()
    {
        var ticket = Waiting(T0.AddHours(1));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.RequestInfo(ticket, Tech1, T0.AddHours(5)));
        Assert.Equal(T0.AddHours(1), ticket.PausedSince);
        Assert.Equal(0, ticket.TotalPausedTicks);
    }

    [Fact]
    public void Pause_of_two_hours_moves_the_due_date_by_exactly_two_hours()
    {
        var ticket = InProgress();
        var due = ticket.DueAt;
        TicketWorkflow.RequestInfo(ticket, Tech1, T0.AddHours(1));

        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reply(ticket, Reporter, false, T0.AddHours(3)));

        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Null(ticket.PausedSince);
        Assert.Equal(due + TimeSpan.FromHours(2), ticket.DueAt);
        Assert.Equal(TimeSpan.FromHours(2).Ticks, ticket.TotalPausedTicks);
    }

    [Fact]
    public void Resuming_without_a_pause_changes_nothing()
    {
        var ticket = InProgress();
        var due = ticket.DueAt;
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reply(ticket, Reporter, false, T0.AddHours(5)));
        Assert.Equal(due, ticket.DueAt);
        Assert.Equal(0, ticket.TotalPausedTicks);
        Assert.Null(ticket.PausedSince);
    }

    [Fact]
    public void Public_reply_by_the_assignee_keeps_a_waiting_ticket_waiting()
    {
        var ticket = Waiting(T0.AddHours(1));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reply(ticket, Tech1, false, T0.AddHours(2)));
        Assert.Equal(TicketStatus.WaitingOnEmployee, ticket.Status);
        Assert.Equal(T0.AddHours(1), ticket.PausedSince);
    }

    [Fact]
    public void Internal_notes_come_from_any_technician_in_any_open_status()
    {
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reply(NewTicket(), Tech2, true, T0));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reply(InProgress(), Tech2, true, T0));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reply(Resolved(T0), Tech2, true, T0));
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Reply(InProgress(), Reporter, true, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Reply(Closed(), Tech1, true, T0));
    }

    [Fact]
    public void Public_replies_come_only_from_the_reporter_and_the_assignee()
    {
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reply(InProgress(), Reporter, false, T0));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reply(InProgress(), Tech1, false, T0));
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Reply(InProgress(), Tech2, false, T0));
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Reply(InProgress(), OtherEmployee, false, T0));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Reply(Closed(), Reporter, false, T0));
    }

    [Fact]
    public void Resolve_sets_the_time_and_rejects_non_assignees_and_wrong_states()
    {
        var ticket = InProgress();
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Resolve(ticket, Tech2, T0));
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Resolve(ticket, Reporter, T0));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Resolve(ticket, Tech1, T0.AddHours(2)));
        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.Equal(T0.AddHours(2), ticket.ResolvedAt);
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Resolve(ticket, Tech1, T0.AddHours(3)));
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Resolve(Closed(), Tech1, T0));
    }

    [Fact]
    public void Resolving_from_waiting_accumulates_the_pause()
    {
        var ticket = Waiting(T0.AddHours(1));
        var due = ticket.DueAt;

        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Resolve(ticket, Tech1, T0.AddHours(4)));

        Assert.Null(ticket.PausedSince);
        Assert.Equal(TimeSpan.FromHours(3).Ticks, ticket.TotalPausedTicks);
        Assert.Equal(due + TimeSpan.FromHours(3), ticket.DueAt);
    }

    [Fact]
    public void Confirm_closes_a_resolved_ticket_for_the_reporter_only()
    {
        var ticket = Resolved(T0.AddHours(1));
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Confirm(ticket, OtherEmployee, T0));
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Confirm(ticket, Tech1, T0));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Confirm(ticket, Reporter, T0.AddHours(2)));
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.Equal(T0.AddHours(2), ticket.ClosedAt);
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Confirm(InProgress(), Reporter, T0));
    }

    [Fact]
    public void Triage_after_reopen_counts_from_the_reopen_and_forgets_earlier_pauses()
    {
        var ticket = Waiting(T0.AddHours(1));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Resolve(ticket, Tech1, T0.AddHours(3)));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reopen(ticket, Reporter, T0.AddHours(30)));
        Assert.Equal(0, ticket.TotalPausedTicks);

        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Triage(ticket, Tech1, TicketPriority.High, null, T0.AddHours(31)));

        Assert.Equal(T0.AddHours(30 + 4), ticket.DueAt);
    }

    [Fact]
    public void Reopen_restarts_the_target_and_keeps_the_assignee()
    {
        var ticket = Resolved(T0.AddHours(1));
        Assert.Equal(WorkflowOutcome.Forbidden, TicketWorkflow.Reopen(ticket, Tech1, T0));
        Assert.Equal(WorkflowOutcome.Ok, TicketWorkflow.Reopen(ticket, Reporter, T0.AddHours(30)));
        Assert.Equal(TicketStatus.InProgress, ticket.Status);
        Assert.Equal(Tech1.UserId, ticket.AssignedToId);
        Assert.Equal(T0.AddHours(30 + 24), ticket.DueAt);
        Assert.Null(ticket.PausedSince);
        Assert.Equal(WorkflowOutcome.InvalidState, TicketWorkflow.Reopen(InProgress(), Reporter, T0));
    }

    [Fact]
    public void TryAutoClose_closes_three_days_after_resolution()
    {
        var ticket = Resolved(T0);
        Assert.False(TicketWorkflow.TryAutoClose(ticket, T0.AddDays(3).AddSeconds(-1)));
        Assert.Equal(TicketStatus.Resolved, ticket.Status);
        Assert.True(TicketWorkflow.TryAutoClose(ticket, T0.AddDays(3)));
        Assert.Equal(TicketStatus.Closed, ticket.Status);
        Assert.Equal(T0.AddDays(3), ticket.ClosedAt);
        Assert.False(TicketWorkflow.TryAutoClose(ticket, T0.AddDays(30)));
        Assert.False(TicketWorkflow.TryAutoClose(InProgress(), T0.AddDays(30)));
    }

    [Theory]
    [InlineData(0, SlaState.OnTrack)]
    [InlineData(70, SlaState.OnTrack)]
    [InlineData(80, SlaState.AtRisk)]
    [InlineData(100, SlaState.AtRisk)]
    [InlineData(101, SlaState.Breached)]
    public void Sla_reflects_the_share_of_the_target_that_is_used(int percentUsed, SlaState expected)
    {
        var ticket = InProgress();
        var now = T0 + TimeSpan.FromHours(24 * percentUsed / 100.0);
        Assert.Equal(expected, TicketWorkflow.Sla(ticket, now));
    }

    [Fact]
    public void Sla_is_none_for_finished_tickets()
    {
        Assert.Equal(SlaState.None, TicketWorkflow.Sla(Resolved(T0), T0.AddDays(9)));
        Assert.Equal(SlaState.None, TicketWorkflow.Sla(Closed(), T0.AddDays(9)));
    }

    private static readonly string[] None = [];

    private static void AssertActions(Ticket ticket, Actor actor, params string[] expected) =>
        Assert.Equal(expected, TicketWorkflow.AllowedActions(ticket, actor));

    [Fact]
    public void AllowedActions_for_a_new_ticket()
    {
        var ticket = NewTicket();
        AssertActions(ticket, Reporter, "reply");
        AssertActions(ticket, Tech1, "claim", "assign", "triage", "internalNote");
        AssertActions(ticket, OtherEmployee, None);
    }

    [Fact]
    public void AllowedActions_for_an_in_progress_ticket()
    {
        var ticket = InProgress();
        AssertActions(ticket, Reporter, "reply");
        AssertActions(ticket, Tech1, "assign", "unassign", "triage", "requestInfo", "reply", "internalNote", "resolve");
        AssertActions(ticket, Tech2, "assign", "unassign", "triage", "internalNote");
        AssertActions(ticket, OtherEmployee, None);
    }

    [Fact]
    public void AllowedActions_for_a_waiting_ticket()
    {
        var ticket = Waiting(T0.AddHours(1));
        AssertActions(ticket, Reporter, "reply");
        AssertActions(ticket, Tech1, "assign", "unassign", "triage", "reply", "internalNote", "resolve");
        AssertActions(ticket, Tech2, "assign", "unassign", "triage", "internalNote");
        AssertActions(ticket, OtherEmployee, None);
    }

    [Fact]
    public void AllowedActions_for_a_resolved_ticket()
    {
        var ticket = Resolved(T0.AddHours(1));
        AssertActions(ticket, Reporter, "reply", "confirm", "reopen");
        AssertActions(ticket, Tech1, "reply", "internalNote");
        AssertActions(ticket, Tech2, "internalNote");
        AssertActions(ticket, OtherEmployee, None);
    }

    [Fact]
    public void AllowedActions_for_a_closed_ticket_is_empty_for_everyone()
    {
        var ticket = Closed();
        foreach (var actor in new[] { Reporter, Tech1, Tech2, OtherEmployee })
            AssertActions(ticket, actor, None);
    }
}
