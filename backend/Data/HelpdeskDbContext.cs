using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Features.Auth;
using OfficeHelpdesk.Api.Features.Tickets;

namespace OfficeHelpdesk.Api.Data;

public sealed class HelpdeskDbContext(DbContextOptions<HelpdeskDbContext> options)
    : IdentityDbContext<AppUser>(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketActivity> TicketActivities => Set<TicketActivity>();
    public DbSet<TicketComment> TicketComments => Set<TicketComment>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<AppUser>().Property(user => user.DisplayName).HasMaxLength(100).IsRequired();
        builder.Entity<Ticket>(ticket =>
        {
            ticket.Property(item => item.Number).UseIdentityByDefaultColumn();
            ticket.HasIndex(item => item.Number).IsUnique();
            ticket.Property(item => item.Title).HasMaxLength(120).IsRequired();
            ticket.Property(item => item.Description).HasMaxLength(4000).IsRequired();
            ticket.Property(item => item.Version).HasDefaultValue(1L).IsConcurrencyToken();
            ticket.Property(item => item.ResolutionNote).HasMaxLength(4000);
            ticket.Property(item => item.Category).HasConversion<string>().HasMaxLength(32);
            ticket.Property(item => item.Priority).HasConversion<string>().HasMaxLength(16);
            ticket.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
            ticket.HasOne(item => item.CreatedBy).WithMany().HasForeignKey(item => item.CreatedById).OnDelete(DeleteBehavior.Restrict);
            ticket.HasOne(item => item.AssignedTo).WithMany().HasForeignKey(item => item.AssignedToId).OnDelete(DeleteBehavior.Restrict);
            ticket.HasIndex(item => new { item.CreatedById, item.CreatedAt, item.Id });
            ticket.HasIndex(item => new { item.Status, item.CreatedAt });
            ticket.HasMany(item => item.Activities).WithOne().HasForeignKey(item => item.TicketId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TicketActivity>(activity =>
        {
            activity.Property(item => item.Action).HasConversion<string>().HasMaxLength(32);
            activity.Property(item => item.Note).HasMaxLength(4000);
            activity.HasOne<AppUser>().WithMany().HasForeignKey(item => item.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TicketComment>(comment =>
        {
            comment.Property(item => item.Body).HasMaxLength(4000).IsRequired();
            comment.HasOne<Ticket>().WithMany().HasForeignKey(item => item.TicketId).OnDelete(DeleteBehavior.Restrict);
            comment.HasOne<AppUser>().WithMany().HasForeignKey(item => item.ActorId).OnDelete(DeleteBehavior.Restrict);
            comment.HasIndex(item => new { item.TicketId, item.CreatedAt });
        });
    }
}
