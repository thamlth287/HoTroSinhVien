using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    notification_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    notification_type = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    content = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    item_kind = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    item_id = table.Column<int>(type: "int", nullable: true),
                    starts_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    channel = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    delivery_status = table.Column<string>(type: "varchar(12)", unicode: false, maxLength: 12, nullable: false),
                    retry_count = table.Column<byte>(type: "tinyint", nullable: false),
                    error_message = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    scheduled_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    sent_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    is_read = table.Column<bool>(type: "bit", nullable: false),
                    read_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notifications", x => x.notification_id);
                    table.CheckConstraint("chk_notifications_channel", "channel IN ('WEB','EMAIL','BOTH')");
                    table.CheckConstraint("chk_notifications_delivery", "delivery_status IN ('NOT_REQUIRED','PENDING','SENT','FAILED')");
                    table.CheckConstraint("chk_notifications_read", "is_read = 0 OR read_at IS NOT NULL");
                    table.CheckConstraint("chk_notifications_reminder", "(notification_type = 'SCHEDULE_REMINDER' AND item_kind IN ('SECTION','PERSONAL') AND item_id IS NOT NULL AND starts_at IS NOT NULL) OR (notification_type <> 'SCHEDULE_REMINDER' AND item_kind IS NULL AND item_id IS NULL)");
                    table.CheckConstraint("chk_notifications_retry", "retry_count <= 5");
                    table.CheckConstraint("chk_notifications_sent", "delivery_status <> 'SENT' OR sent_at IS NOT NULL");
                    table.CheckConstraint("chk_notifications_type", "notification_type IN ('SCHEDULE_REMINDER','SYSTEM')");
                    table.CheckConstraint("chk_notifications_web_only", "channel <> 'WEB' OR delivery_status = 'NOT_REQUIRED'");
                    table.ForeignKey(
                        name: "fk_notifications_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "reminder_settings",
                columns: table => new
                {
                    student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    is_enabled = table.Column<bool>(type: "bit", nullable: false),
                    minutes_before = table.Column<short>(type: "smallint", nullable: false),
                    channel = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reminder_settings", x => x.student_id);
                    table.CheckConstraint("chk_reminder_channel", "channel IN ('WEB','EMAIL','BOTH')");
                    table.CheckConstraint("chk_reminder_minutes", "minutes_before BETWEEN 5 AND 1440");
                    table.ForeignKey(
                        name: "fk_reminder_settings_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_notifications_dispatch",
                table: "notifications",
                columns: new[] { "delivery_status", "scheduled_at" },
                filter: "delivery_status IN ('PENDING','FAILED')");

            migrationBuilder.CreateIndex(
                name: "ix_notifications_inbox",
                table: "notifications",
                columns: new[] { "user_id", "is_read", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ux_notifications_reminder_once",
                table: "notifications",
                columns: new[] { "user_id", "item_kind", "item_id", "starts_at" },
                unique: true,
                filter: "item_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_reminder_settings_is_enabled",
                table: "reminder_settings",
                column: "is_enabled");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "reminder_settings");
        }
    }
}
