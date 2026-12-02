using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OfficeHelpdesk.Api.Migrations
{
    /// <inheritdoc />
    public partial class WorkspaceTenancy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "SlaStartedAt",
                table: "Tickets",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "WorkspaceId",
                table: "TicketComments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "WorkspaceId",
                table: "TicketActivities",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql("""UPDATE "Tickets" SET "SlaStartedAt" = "CreatedAt";""");
            migrationBuilder.Sql("""UPDATE "TicketComments" c SET "WorkspaceId" = t."WorkspaceId" FROM "Tickets" t WHERE t."Id" = c."TicketId";""");
            migrationBuilder.Sql("""UPDATE "TicketActivities" a SET "WorkspaceId" = t."WorkspaceId" FROM "Tickets" t WHERE t."Id" = a."TicketId";""");

            migrationBuilder.CreateIndex(
                name: "IX_TicketComments_WorkspaceId",
                table: "TicketComments",
                column: "WorkspaceId");

            migrationBuilder.CreateIndex(
                name: "IX_TicketActivities_WorkspaceId",
                table: "TicketActivities",
                column: "WorkspaceId");

            migrationBuilder.AddForeignKey(
                name: "FK_TicketActivities_Workspaces_WorkspaceId",
                table: "TicketActivities",
                column: "WorkspaceId",
                principalTable: "Workspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TicketComments_Workspaces_WorkspaceId",
                table: "TicketComments",
                column: "WorkspaceId",
                principalTable: "Workspaces",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TicketActivities_Workspaces_WorkspaceId",
                table: "TicketActivities");

            migrationBuilder.DropForeignKey(
                name: "FK_TicketComments_Workspaces_WorkspaceId",
                table: "TicketComments");

            migrationBuilder.DropIndex(
                name: "IX_TicketComments_WorkspaceId",
                table: "TicketComments");

            migrationBuilder.DropIndex(
                name: "IX_TicketActivities_WorkspaceId",
                table: "TicketActivities");

            migrationBuilder.DropColumn(
                name: "SlaStartedAt",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "WorkspaceId",
                table: "TicketComments");

            migrationBuilder.DropColumn(
                name: "WorkspaceId",
                table: "TicketActivities");
        }
    }
}
