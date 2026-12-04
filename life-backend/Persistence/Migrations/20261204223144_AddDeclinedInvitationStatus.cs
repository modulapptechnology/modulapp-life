using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Life.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDeclinedInvitationStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkspaceInvitations_Status",
                table: "WorkspaceInvitations");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkspaceInvitations_Status",
                table: "WorkspaceInvitations",
                sql: "\"Status\" IN (0, 1, 2, 3, 4)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WorkspaceInvitations_Status",
                table: "WorkspaceInvitations");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WorkspaceInvitations_Status",
                table: "WorkspaceInvitations",
                sql: "\"Status\" IN (0, 1, 2, 3)");
        }
    }
}
