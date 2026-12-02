using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Features.Auth;
using OfficeHelpdesk.Api.Features.Notifications;
using OfficeHelpdesk.Api.Features.QuickFixes;
using OfficeHelpdesk.Api.Features.Tickets;
using OfficeHelpdesk.Api.Features.Workspaces;

namespace OfficeHelpdesk.Api.Data;

public sealed class HelpdeskDbContext(DbContextOptions<HelpdeskDbContext> options, IHttpContextAccessor? httpContext = null)
    : IdentityDbContext<AppUser>(options), IDataProtectionKeyContext
{
    /// <summary>The caller's workspace. Null (no request, or no claim) makes every query filter match nothing.</summary>
    public Guid? CurrentWorkspaceId =>
        Guid.TryParse(httpContext?.HttpContext?.User.FindFirstValue(WorkspaceClaims.WorkspaceId), out var id) ? id : null;

    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketActivity> TicketActivities => Set<TicketActivity>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();
    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<QuickFixDeflection> QuickFixDeflections => Set<QuickFixDeflection>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Workspace>(workspace =>
        {
            workspace.Property(item => item.Name).HasMaxLength(80).IsRequired();
            workspace.Property(item => item.NextTicketNumber).IsConcurrencyToken();
        });
        builder.Entity<AppUser>(user =>
        {
            user.Property(item => item.DisplayName).HasMaxLength(100).IsRequired();
            user.Property(item => item.JobTitle).HasMaxLength(60).HasDefaultValue(string.Empty).IsRequired();
            user.HasOne<Workspace>().WithMany().HasForeignKey(item => item.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Ticket>(ticket =>
        {
            ticket.HasQueryFilter(item => item.WorkspaceId == CurrentWorkspaceId);
            ticket.HasIndex(item => new { item.WorkspaceId, item.Number }).IsUnique();
            ticket.HasOne<Workspace>().WithMany().HasForeignKey(item => item.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            ticket.Property(item => item.Title).HasMaxLength(120).IsRequired();
            ticket.Property(item => item.Description).HasMaxLength(4000).IsRequired();
            ticket.Property(item => item.Version).HasDefaultValue(1L).IsConcurrencyToken();
            ticket.Property(item => item.ResolutionNote).HasMaxLength(4000);
            ticket.Property(item => item.Category).HasConversion<string>().HasMaxLength(32);
            ticket.Property(item => item.Priority).HasConversion<string>().HasMaxLength(16);
            ticket.Property(item => item.Impact).HasConversion<string>().HasMaxLength(16);
            ticket.Property(item => item.Status).HasConversion<string>().HasMaxLength(24);
            ticket.HasOne(item => item.CreatedBy).WithMany().HasForeignKey(item => item.CreatedById).OnDelete(DeleteBehavior.Restrict);
            ticket.HasOne(item => item.AssignedTo).WithMany().HasForeignKey(item => item.AssignedToId).OnDelete(DeleteBehavior.Restrict);
            ticket.HasIndex(item => new { item.CreatedById, item.CreatedAt, item.Id });
            ticket.HasIndex(item => new { item.WorkspaceId, item.Status, item.CreatedAt });
            ticket.HasMany(item => item.Activities).WithOne().HasForeignKey(item => item.TicketId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TicketActivity>(activity =>
        {
            activity.HasQueryFilter(item => item.WorkspaceId == CurrentWorkspaceId);
            activity.HasOne<Workspace>().WithMany().HasForeignKey(item => item.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            activity.Property(item => item.Action).HasConversion<string>().HasMaxLength(32);
            activity.Property(item => item.Note).HasMaxLength(4000);
            activity.HasOne<AppUser>().WithMany().HasForeignKey(item => item.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TicketComment>(comment =>
        {
            comment.HasQueryFilter(item => item.WorkspaceId == CurrentWorkspaceId);
            comment.HasOne<Workspace>().WithMany().HasForeignKey(item => item.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            comment.Property(item => item.Body).HasMaxLength(4000).IsRequired();
            comment.HasOne<Ticket>().WithMany().HasForeignKey(item => item.TicketId).OnDelete(DeleteBehavior.Restrict);
            comment.HasOne<AppUser>().WithMany().HasForeignKey(item => item.ActorId).OnDelete(DeleteBehavior.Restrict);
            comment.HasIndex(item => new { item.TicketId, item.CreatedAt });
        });
        builder.Entity<Notification>(notification =>
        {
            notification.HasQueryFilter(item => item.WorkspaceId == CurrentWorkspaceId);
            notification.HasOne<Workspace>().WithMany().HasForeignKey(item => item.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            notification.Property(item => item.Kind).HasConversion<string>().HasMaxLength(24);
            notification.HasOne<Ticket>().WithMany().HasForeignKey(item => item.TicketId).OnDelete(DeleteBehavior.Restrict);
            notification.HasOne<AppUser>().WithMany().HasForeignKey(item => item.RecipientId).OnDelete(DeleteBehavior.Restrict);
            notification.HasOne<AppUser>().WithMany().HasForeignKey(item => item.ActorId).OnDelete(DeleteBehavior.Restrict);
            notification.HasIndex(item => new { item.RecipientId, item.CreatedAt });
        });
        builder.Entity<QuickFixDeflection>(deflection =>
        {
            deflection.HasQueryFilter(item => item.WorkspaceId == CurrentWorkspaceId);
            deflection.HasOne<Workspace>().WithMany().HasForeignKey(item => item.WorkspaceId).OnDelete(DeleteBehavior.Restrict);
            deflection.Property(item => item.Category).HasConversion<string>().HasMaxLength(32);
            deflection.Property(item => item.ArticleKey).HasMaxLength(64).IsRequired();
            deflection.HasIndex(item => new { item.WorkspaceId, item.OccurredAt });
        });
    }
}
