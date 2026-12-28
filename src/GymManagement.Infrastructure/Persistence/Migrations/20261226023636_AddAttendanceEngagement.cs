using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceEngagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MonthlyAttendanceGoalDays",
                table: "GymSettings",
                type: "int",
                nullable: false,
                defaultValue: 12);

            migrationBuilder.CreateTable(
                name: "MemberAchievements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AchievementCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    AwardedOnDate = table.Column<DateOnly>(type: "date", nullable: false),
                    AwardedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberAchievements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MemberAchievements_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MonthlyAttendanceGoals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    TargetDays = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MonthlyAttendanceGoals", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MemberAchievements_AwardedAtUtc",
                table: "MemberAchievements",
                column: "AwardedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_MemberAchievements_AwardedOnDate",
                table: "MemberAchievements",
                column: "AwardedOnDate");

            migrationBuilder.CreateIndex(
                name: "IX_MemberAchievements_MemberId_AchievementCode",
                table: "MemberAchievements",
                columns: new[] { "MemberId", "AchievementCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MonthlyAttendanceGoals_Year_Month",
                table: "MonthlyAttendanceGoals",
                columns: new[] { "Year", "Month" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MemberAchievements");

            migrationBuilder.DropTable(
                name: "MonthlyAttendanceGoals");

            migrationBuilder.DropColumn(
                name: "MonthlyAttendanceGoalDays",
                table: "GymSettings");
        }
    }
}
