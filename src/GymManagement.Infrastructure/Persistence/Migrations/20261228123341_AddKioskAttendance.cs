using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddKioskAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "KioskId",
                table: "AttendanceRecords",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AttendanceKiosks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ActivationCodeHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ActivationExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ActivatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SessionTokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    SessionExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSeenAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceKiosks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MemberQrCredentials",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MemberId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberQrCredentials", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MemberQrCredentials_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceKioskEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KioskId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ActorUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceKioskEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceKioskEvents_AttendanceKiosks_KioskId",
                        column: x => x.KioskId,
                        principalTable: "AttendanceKiosks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceRecords_KioskId",
                table: "AttendanceRecords",
                column: "KioskId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceKioskEvents_KioskId_OccurredAtUtc",
                table: "AttendanceKioskEvents",
                columns: new[] { "KioskId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceKiosks_ActivationCodeHash",
                table: "AttendanceKiosks",
                column: "ActivationCodeHash",
                unique: true,
                filter: "[ActivationCodeHash] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MemberQrCredentials_ActiveMember",
                table: "MemberQrCredentials",
                column: "MemberId",
                unique: true,
                filter: "[RevokedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MemberQrCredentials_TokenHash",
                table: "MemberQrCredentials",
                column: "TokenHash",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AttendanceRecords_AttendanceKiosks_KioskId",
                table: "AttendanceRecords",
                column: "KioskId",
                principalTable: "AttendanceKiosks",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AttendanceRecords_AttendanceKiosks_KioskId",
                table: "AttendanceRecords");

            migrationBuilder.DropTable(
                name: "AttendanceKioskEvents");

            migrationBuilder.DropTable(
                name: "MemberQrCredentials");

            migrationBuilder.DropTable(
                name: "AttendanceKiosks");

            migrationBuilder.DropIndex(
                name: "IX_AttendanceRecords_KioskId",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "KioskId",
                table: "AttendanceRecords");
        }
    }
}
