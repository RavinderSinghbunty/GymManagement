using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceAndGymSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PinFailedAttemptCount",
                table: "Members",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "PinLockoutEndUtc",
                table: "Members",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AttendanceRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberDeviceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CheckInAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AttendanceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Method = table.Column<int>(type: "int", nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OriginalCheckInAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    OriginalAttendanceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    OriginalMethod = table.Column<int>(type: "int", nullable: false),
                    CorrectedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CorrectedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CorrectedByUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    CorrectionReason = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceRecords", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceRecords_MemberDevices_MemberDeviceId",
                        column: x => x.MemberDeviceId,
                        principalTable: "MemberDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceRecords_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "GymSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    GymName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    AttendanceUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    AllowExpiredMembership = table.Column<bool>(type: "bit", nullable: false),
                    MaxActiveDevices = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GymSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_AttendanceDate",
                table: "AttendanceRecords",
                column: "AttendanceDate");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_CheckInAtUtc",
                table: "AttendanceRecords",
                column: "CheckInAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_MemberDeviceId",
                table: "AttendanceRecords",
                column: "MemberDeviceId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_MemberId",
                table: "AttendanceRecords",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_MemberId_AttendanceDate",
                table: "AttendanceRecords",
                columns: new[] { "MemberId", "AttendanceDate" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceRecords");

            migrationBuilder.DropTable(
                name: "GymSettings");

            migrationBuilder.DropColumn(
                name: "PinFailedAttemptCount",
                table: "Members");

            migrationBuilder.DropColumn(
                name: "PinLockoutEndUtc",
                table: "Members");
        }
    }
}
