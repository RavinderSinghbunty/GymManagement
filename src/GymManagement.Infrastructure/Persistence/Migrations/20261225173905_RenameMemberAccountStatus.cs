using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RenameMemberAccountStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "Status",
                table: "Members",
                newName: "AccountStatus");

            migrationBuilder.RenameIndex(
                name: "IX_Members_Status",
                table: "Members",
                newName: "IX_Members_AccountStatus");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "AccountStatus",
                table: "Members",
                newName: "Status");

            migrationBuilder.RenameIndex(
                name: "IX_Members_AccountStatus",
                table: "Members",
                newName: "IX_Members_Status");
        }
    }
}
