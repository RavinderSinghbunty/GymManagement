using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkoutConsistency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MemberWeeklyWorkoutGoals",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WeekStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TargetWorkouts = table.Column<int>(type: "int", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberWeeklyWorkoutGoals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MemberWeeklyWorkoutGoals_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MemberWorkoutAchievements",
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
                    table.PrimaryKey("PK_MemberWorkoutAchievements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MemberWorkoutAchievements_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MemberWeeklyWorkoutGoals_MemberId_WeekStartDate",
                table: "MemberWeeklyWorkoutGoals",
                columns: new[] { "MemberId", "WeekStartDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MemberWeeklyWorkoutGoals_WeekStartDate",
                table: "MemberWeeklyWorkoutGoals",
                column: "WeekStartDate");

            migrationBuilder.CreateIndex(
                name: "IX_MemberWorkoutAchievements_AwardedAtUtc",
                table: "MemberWorkoutAchievements",
                column: "AwardedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_MemberWorkoutAchievements_AwardedOnDate",
                table: "MemberWorkoutAchievements",
                column: "AwardedOnDate");

            migrationBuilder.CreateIndex(
                name: "IX_MemberWorkoutAchievements_MemberId_AchievementCode",
                table: "MemberWorkoutAchievements",
                columns: new[] { "MemberId", "AchievementCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MemberWeeklyWorkoutGoals");

            migrationBuilder.DropTable(
                name: "MemberWorkoutAchievements");
        }
    }
}
