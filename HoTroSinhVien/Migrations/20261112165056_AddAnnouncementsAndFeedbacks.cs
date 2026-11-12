using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddAnnouncementsAndFeedbacks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_notifications_type",
                table: "notifications");

            migrationBuilder.AddColumn<int>(
                name: "announcement_id",
                table: "notifications",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "announcements",
                columns: table => new
                {
                    announcement_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    content = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    audience = table.Column<string>(type: "varchar(6)", unicode: false, maxLength: 6, nullable: false),
                    target_value = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    recipient_count = table.Column<int>(type: "int", nullable: false),
                    created_by = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_announcements", x => x.announcement_id);
                    table.CheckConstraint("chk_announcements_audience", "audience IN ('ALL','MAJOR','COHORT')");
                    table.CheckConstraint("chk_announcements_recipients", "recipient_count >= 0");
                    table.CheckConstraint("chk_announcements_target", "(audience = 'ALL' AND target_value IS NULL) OR (audience <> 'ALL' AND target_value IS NOT NULL)");
                    table.ForeignKey(
                        name: "fk_announcements_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "feedbacks",
                columns: table => new
                {
                    feedback_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    category = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    content = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    status = table.Column<string>(type: "varchar(11)", unicode: false, maxLength: 11, nullable: false),
                    admin_reply = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    handled_by = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    handled_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_feedbacks", x => x.feedback_id);
                    table.CheckConstraint("chk_feedbacks_category", "category IN ('BUG','SUGGESTION','OTHER')");
                    table.CheckConstraint("chk_feedbacks_reply", "status NOT IN ('RESOLVED','REJECTED') OR (admin_reply IS NOT NULL AND handled_by IS NOT NULL)");
                    table.CheckConstraint("chk_feedbacks_status", "status IN ('NEW','IN_PROGRESS','RESOLVED','REJECTED')");
                    table.ForeignKey(
                        name: "fk_feedbacks_handled_by",
                        column: x => x.handled_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_feedbacks_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_notifications_announcement_user",
                table: "notifications",
                columns: new[] { "announcement_id", "user_id" },
                unique: true,
                filter: "announcement_id IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "chk_notifications_announcement",
                table: "notifications",
                sql: "(notification_type = 'ANNOUNCEMENT' AND announcement_id IS NOT NULL) OR (notification_type <> 'ANNOUNCEMENT' AND announcement_id IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "chk_notifications_type",
                table: "notifications",
                sql: "notification_type IN ('SCHEDULE_REMINDER','SYSTEM','ANNOUNCEMENT','FEEDBACK')");

            migrationBuilder.CreateIndex(
                name: "ix_announcements_created_at",
                table: "announcements",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_announcements_created_by",
                table: "announcements",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "ix_feedbacks_handled_by",
                table: "feedbacks",
                column: "handled_by");

            migrationBuilder.CreateIndex(
                name: "ix_feedbacks_status_created_at",
                table: "feedbacks",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_feedbacks_student_id_created_at",
                table: "feedbacks",
                columns: new[] { "student_id", "created_at" });

            migrationBuilder.AddForeignKey(
                name: "fk_notifications_announcement_id",
                table: "notifications",
                column: "announcement_id",
                principalTable: "announcements",
                principalColumn: "announcement_id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_notifications_announcement_id",
                table: "notifications");

            migrationBuilder.DropTable(
                name: "announcements");

            migrationBuilder.DropTable(
                name: "feedbacks");

            migrationBuilder.DropIndex(
                name: "ux_notifications_announcement_user",
                table: "notifications");

            migrationBuilder.DropCheckConstraint(
                name: "chk_notifications_announcement",
                table: "notifications");

            migrationBuilder.DropCheckConstraint(
                name: "chk_notifications_type",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "announcement_id",
                table: "notifications");

            migrationBuilder.AddCheckConstraint(
                name: "chk_notifications_type",
                table: "notifications",
                sql: "notification_type IN ('SCHEDULE_REMINDER','SYSTEM')");
        }
    }
}
