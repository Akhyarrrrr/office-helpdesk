using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Auth;
using OfficeHelpdesk.Api.Features.Notifications;
using OfficeHelpdesk.Api.Features.QuickFixes;
using OfficeHelpdesk.Api.Features.Tickets;
using OfficeHelpdesk.Api.Features.Workspaces;

namespace OfficeHelpdesk.Api.Features.Demo;

/// <summary>Builds a private demo workspace: four password-less users and a realistic, internally consistent ticket history.</summary>
public sealed class DemoWorkspaceFactory(HelpdeskDbContext database, UserManager<AppUser> users, RoleManager<IdentityRole> roles)
{
    private static readonly TimeSpan Min = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    /// <summary>Creates the workspace and returns the user the visitor starts as (Maya for Employee, Arif for Technician).</summary>
    public async Task<AppUser> CreateAsync(string startRole, DateTime now, CancellationToken cancellationToken)
    {
        foreach (var role in new[] { Roles.Employee, Roles.Technician })
            if (!await roles.RoleExistsAsync(role)) await roles.CreateAsync(new IdentityRole(role));

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var workspace = new Workspace { Name = "Northwind Studio", IsDemo = true, CreatedAt = now, LastActivityAt = now };
        database.Workspaces.Add(workspace);
        await database.SaveChangesAsync(cancellationToken);

        var maya = await CreateUser(workspace, "Maya Chen", "Marketing Lead", Roles.Employee);
        var daniel = await CreateUser(workspace, "Daniel Okafor", "Finance Analyst", Roles.Employee);
        var arif = await CreateUser(workspace, "Arif Rahman", "IT Support", Roles.Technician);
        var sofia = await CreateUser(workspace, "Sofia Lindqvist", "IT Support", Roles.Technician);

        new History(database, workspace, now).Seed(maya, daniel, arif, sofia);
        await database.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return startRole == Roles.Technician ? arif : maya;
    }

    private async Task<AppUser> CreateUser(Workspace workspace, string name, string jobTitle, string role)
    {
        var email = $"{name.Split(' ')[0].ToLowerInvariant()}.{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4))}@demo.example.test";
        var user = new AppUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = name, JobTitle = jobTitle, WorkspaceId = workspace.Id };
        // No password is set, so these accounts can only be entered through /api/demo/start and /api/demo/switch.
        Ensure(await users.CreateAsync(user));
        Ensure(await users.AddToRoleAsync(user, role));
        return user;
    }

    private static void Ensure(IdentityResult result)
    {
        if (!result.Succeeded) throw new InvalidOperationException(string.Join("; ", result.Errors.Select(error => error.Description)));
    }

    /// <summary>Replays each ticket through <see cref="TicketWorkflow"/> at historical times so state, SLA, and audit trail agree.</summary>
    private sealed class History(HelpdeskDbContext database, Workspace workspace, DateTime now)
    {
        private long number = 1;
        private HashSet<string> technicians = [];

        public void Seed(AppUser maya, AppUser daniel, AppUser arif, AppUser sofia)
        {
            technicians = [arif.Id, sofia.Id];
            var waiting = Open(maya, "Laptop fan is loud and the case gets hot", "The fan has been running at full speed since Monday and the bottom of the laptop is too hot to keep on my lap.", TicketCategory.Hardware, TicketImpact.MyTeam, 5 * Hour);
            Claim(waiting, arif, 4 * Hour + 30 * Min);
            RequestInfo(waiting, arif, "Does the fan also spin up when you are on battery, or only while the charger is plugged in? A photo of the vent area would help too.", 2 * Hour);

            var excel = Open(maya, "Excel closes when I open the budget workbook", "Excel shows the splash screen and then closes without an error whenever I open Budget-2027.xlsx. Other files open fine.", TicketCategory.Software, TicketImpact.JustMe, 2 * Day);
            Claim(excel, arif, 47 * Hour);
            Reply(excel, arif, "I repaired the Office installation. Please try the workbook once more and tell me if it still closes.", false, 30 * Hour);
            Resolve(excel, arif, "Repaired the Office install and disabled an old add-in that crashed while the workbook loaded.", 6 * Hour);

            var folder = Open(maya, "Need access to the Q4 campaign shared folder", "I have been added to the Q4 campaign project but the shared folder says I do not have permission.", TicketCategory.AccountAccess, TicketImpact.MyTeam, 3 * Hour);
            Claim(folder, arif, 2 * Hour + 30 * Min);
            Reply(folder, arif, "I have asked the folder owner to approve the request and will update you as soon as it comes through.", false, 2 * Hour);
            Reply(folder, sofia, "Folder owner is on leave until Thursday. Approvals can also go through Priya in Marketing Ops.", true, 90 * Min);

            var wifi = Open(daniel, "Meeting room Wi-Fi drops every few minutes", "In the big meeting room the Wi-Fi disconnects every few minutes, which breaks every video call. Several people noticed.", TicketCategory.Network, TicketImpact.WholeOffice, 40 * Min);

            var printer = Open(daniel, "Finance printer jams on every invoice run", "The printer by the finance desks jams about halfway through every invoice batch. We have to print them before the end of the day.", TicketCategory.Printer, TicketImpact.WholeOffice, 3 * Hour + 30 * Min);
            Claim(printer, sofia, 3 * Hour);
            Reply(printer, sofia, "Cleared a torn page from the rear tray. It still jams on double-sided jobs, so I am ordering a new pickup roller.", false, 2 * Hour);
            Reply(printer, daniel, "Thanks. Single-sided printing works for now, so we can manage until the roller arrives.", false, Hour);

            var vpn = Open(daniel, "VPN refuses to connect from home", "The VPN client says the connection failed as soon as I try to connect from home. It worked last week.", TicketCategory.Network, TicketImpact.MyTeam, 30 * Hour);
            Claim(vpn, sofia, 29 * Hour);
            Reply(vpn, sofia, "I reset your VPN profile. Could you reconnect and tell me the exact error message?", false, 26 * Hour);
            Reply(vpn, daniel, "It says error 809 again.", false, 20 * Hour);
            Reply(vpn, sofia, "Looks like the home ISP blocks IPsec. Trying the SSL fallback profile next.", true, 8 * Hour);

            var mac = Open(maya, "Cannot print from the design Mac", "The design Mac does not see the studio printer since the last macOS update.", TicketCategory.Printer, TicketImpact.JustMe, 6 * Day);
            Claim(mac, sofia, 6 * Day - Hour);
            Resolve(mac, sofia, "Re-added the printer with the new driver. Test page printed.", 5 * Day + 18 * Hour);
            Confirm(mac, maya, 5 * Day + 12 * Hour);

            var license = Open(daniel, "Accounting software license expired", "The accounting app says the license expired this morning and opens in read-only mode.", TicketCategory.Software, TicketImpact.MyTeam, 4 * Day);
            Claim(license, arif, 4 * Day - 30 * Min);
            Resolve(license, arif, "Renewed the license key with the vendor and re-activated the app.", 4 * Day - 3 * Hour);
            AutoClose(license);

            var locked = Open(maya, "Locked out after changing my password", "I changed my password and now my account is locked on every device.", TicketCategory.AccountAccess, TicketImpact.JustMe, 3 * Day);
            Claim(locked, sofia, 3 * Day - 10 * Min);
            Resolve(locked, sofia, "Unlocked the account and cleared the old saved password on the phone that kept retrying.", 3 * Day - 2 * Hour);
            Confirm(locked, maya, 3 * Day - 4 * Hour);

            var monitor = Open(daniel, "Second monitor not detected after docking", "After docking the laptop in the morning the second monitor stays black.", TicketCategory.Hardware, TicketImpact.JustMe, 2 * Day);
            Claim(monitor, arif, 2 * Day - 20 * Min);
            Resolve(monitor, arif, "Updated the dock firmware and swapped the DisplayPort cable.", 2 * Day - 5 * Hour);
            Confirm(monitor, daniel, Day + 16 * Hour);

            var mat = Open(maya, "Request: standing desk mat for the design corner", "Not urgent. Could we get an anti-fatigue mat for the standing desk in the design corner?", TicketCategory.Other, TicketImpact.JustMe, Day);

            var slack = Open(daniel, "Slack desktop app keeps asking me to sign in", "Slack signs me out every few hours on the desktop app. The browser version is fine.", TicketCategory.Software, TicketImpact.MyTeam, 20 * Hour);
            Claim(slack, arif, 19 * Hour);

            workspace.NextTicketNumber = number;

            // Maya has two unread (a question and a fix to confirm) so the bell is alive on a fresh demo.
            Notify(maya, NotificationKind.WaitingOnYou, waiting, arif, 2 * Hour, read: false);
            Notify(maya, NotificationKind.Resolved, excel, arif, 6 * Hour, read: false);
            Notify(maya, NotificationKind.Replied, folder, arif, 2 * Hour, read: true);
            Notify(daniel, NotificationKind.Replied, vpn, sofia, 26 * Hour, read: true);
            foreach (var technician in new[] { arif, sofia })
            {
                Notify(technician, NotificationKind.NewTicket, wifi, daniel, 40 * Min, read: false);
                Notify(technician, NotificationKind.NewTicket, mat, maya, Day, read: true);
            }
            Notify(sofia, NotificationKind.Replied, printer, daniel, Hour, read: false);

            Deflect(TicketCategory.Printer, "printer-offline", 6 * Hour);
            Deflect(TicketCategory.AccountAccess, "forgot-password", Day);
            Deflect(TicketCategory.Network, "wifi-keeps-dropping", 2 * Day);
            Deflect(TicketCategory.AccountAccess, "mfa-code-problem", 3 * Day);
            Deflect(TicketCategory.Software, "slow-computer", 4 * Day);
            Deflect(TicketCategory.Printer, "paper-jam", 5 * Day);
        }

        private void Notify(AppUser recipient, NotificationKind kind, Ticket ticket, AppUser actor, TimeSpan age, bool read) =>
            database.Notifications.Add(new Notification
            {
                WorkspaceId = workspace.Id,
                RecipientId = recipient.Id,
                TicketId = ticket.Id,
                Kind = kind,
                ActorId = actor.Id,
                CreatedAt = now - age,
                ReadAt = read ? now - age + 30 * Min : null
            });

        private void Deflect(TicketCategory category, string key, TimeSpan age) =>
            database.QuickFixDeflections.Add(new QuickFixDeflection { WorkspaceId = workspace.Id, Category = category, ArticleKey = key, OccurredAt = now - age });

        private Ticket Open(AppUser reporter, string title, string description, TicketCategory category, TicketImpact impact, TimeSpan age)
        {
            var ticket = new Ticket { WorkspaceId = workspace.Id, Number = number++, Title = title, Description = description, Category = category };
            TicketWorkflow.Open(ticket, reporter.Id, impact, now - age);
            Log(ticket, reporter.Id, TicketAction.Created, now - age, null);
            database.Tickets.Add(ticket);
            return ticket;
        }

        private void Claim(Ticket ticket, AppUser technician, TimeSpan age) =>
            Step(ticket, TicketWorkflow.Claim(ticket, new(technician.Id, true), now - age), technician.Id, TicketAction.Claimed, age, null);

        private void RequestInfo(Ticket ticket, AppUser technician, string body, TimeSpan age)
        {
            Step(ticket, TicketWorkflow.RequestInfo(ticket, new(technician.Id, true), now - age), technician.Id, TicketAction.WaitingOnEmployee, age, body);
            Comment(ticket, technician.Id, body, false, age);
        }

        private void Reply(Ticket ticket, AppUser author, string body, bool internalNote, TimeSpan age)
        {
            var outcome = TicketWorkflow.Reply(ticket, new(author.Id, technicians.Contains(author.Id)), internalNote, now - age);
            Step(ticket, outcome, author.Id, internalNote ? TicketAction.InternalNote : TicketAction.Commented, age, body);
            Comment(ticket, author.Id, body, internalNote, age);
        }

        private void Resolve(Ticket ticket, AppUser technician, string note, TimeSpan age)
        {
            Step(ticket, TicketWorkflow.Resolve(ticket, new(technician.Id, true), now - age), technician.Id, TicketAction.Resolved, age, note);
            ticket.ResolutionNote = note;
        }

        private void Confirm(Ticket ticket, AppUser reporter, TimeSpan age) =>
            Step(ticket, TicketWorkflow.Confirm(ticket, new(reporter.Id, false), now - age), reporter.Id, TicketAction.Closed, age, null);

        private void AutoClose(Ticket ticket)
        {
            var at = ticket.ResolvedAt!.Value + TicketWorkflow.AutoCloseAfter;
            if (!TicketWorkflow.TryAutoClose(ticket, at)) throw new InvalidOperationException("Seed ticket is not ready to auto-close.");
            Log(ticket, ticket.AssignedToId!, TicketAction.AutoClosed, at, null);
            ticket.Version++;
            ticket.UpdatedAt = at;
        }

        private void Step(Ticket ticket, WorkflowOutcome outcome, string actorId, TicketAction action, TimeSpan age, string? note)
        {
            if (outcome != WorkflowOutcome.Ok) throw new InvalidOperationException($"Seed step {action} on '{ticket.Title}' was rejected: {outcome}.");
            Log(ticket, actorId, action, now - age, note);
            ticket.Version++;
            ticket.UpdatedAt = now - age;
        }

        private void Log(Ticket ticket, string actorId, TicketAction action, DateTime at, string? note) =>
            ticket.Activities.Add(new TicketActivity { TicketId = ticket.Id, WorkspaceId = workspace.Id, ActorId = actorId, Action = action, Note = note, OccurredAt = at });

        private void Comment(Ticket ticket, string actorId, string body, bool internalNote, TimeSpan age) =>
            database.TicketComments.Add(new TicketComment { TicketId = ticket.Id, WorkspaceId = workspace.Id, ActorId = actorId, Body = body, IsInternal = internalNote, CreatedAt = now - age });
    }
}
