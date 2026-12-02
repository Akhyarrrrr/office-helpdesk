using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using OfficeHelpdesk.Api.Features.Auth;
using OfficeHelpdesk.Api.Features.Workspaces;

namespace OfficeHelpdesk.Api.Features.Live;

/// <summary>Server-to-client only: there are no client-callable methods. Groups decide who hears what.</summary>
[Authorize(Roles = Roles.Employee + "," + Roles.Technician)]
public sealed class HelpdeskHub : Hub
{
    public static string UserGroup(string userId) => $"user:{userId}";
    public static string TechniciansGroup(Guid workspaceId) => $"techs:{workspaceId}";

    public override async Task OnConnectedAsync()
    {
        var user = Context.User!;
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(user.FindFirstValue(ClaimTypes.NameIdentifier)!));
        // A principal without a workspace claim (an old cookie) joins no workspace group.
        if (user.IsInRole(Roles.Technician) && Guid.TryParse(user.FindFirstValue(WorkspaceClaims.WorkspaceId), out var workspaceId))
            await Groups.AddToGroupAsync(Context.ConnectionId, TechniciansGroup(workspaceId));
        await base.OnConnectedAsync();
    }
}
