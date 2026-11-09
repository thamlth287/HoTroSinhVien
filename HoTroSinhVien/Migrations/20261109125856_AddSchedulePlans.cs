using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddSchedulePlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "schedule_plans",
                columns: table => new
                {
                    plan_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    semester_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    is_primary = table.Column<bool>(type: "bit", nullable: false),
                    note = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_schedule_plans", x => x.plan_id);
                    table.ForeignKey(
                        name: "fk_schedule_plans_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "semester_id");
                    table.ForeignKey(
                        name: "fk_schedule_plans_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "plan_custom_courses",
                columns: table => new
                {
                    custom_course_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    plan_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    note = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plan_custom_courses", x => x.custom_course_id);
                    table.ForeignKey(
                        name: "fk_plan_custom_courses_plan_id",
                        column: x => x.plan_id,
                        principalTable: "schedule_plans",
                        principalColumn: "plan_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "plan_sections",
                columns: table => new
                {
                    plan_id = table.Column<int>(type: "int", nullable: false),
                    section_id = table.Column<int>(type: "int", nullable: false),
                    added_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plan_sections", x => new { x.plan_id, x.section_id });
                    table.ForeignKey(
                        name: "fk_plan_sections_plan_id",
                        column: x => x.plan_id,
                        principalTable: "schedule_plans",
                        principalColumn: "plan_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plan_sections_section_id",
                        column: x => x.section_id,
                        principalTable: "course_sections",
                        principalColumn: "section_id");
                });

            migrationBuilder.CreateTable(
                name: "plan_custom_sessions",
                columns: table => new
                {
                    custom_session_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    custom_course_id = table.Column<int>(type: "int", nullable: false),
                    day_of_week = table.Column<byte>(type: "tinyint", nullable: false),
                    start_period = table.Column<byte>(type: "tinyint", nullable: false),
                    end_period = table.Column<byte>(type: "tinyint", nullable: false),
                    room = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    start_week = table.Column<byte>(type: "tinyint", nullable: false),
                    end_week = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plan_custom_sessions", x => x.custom_session_id);
                    table.CheckConstraint("chk_plan_custom_sessions_day", "day_of_week BETWEEN 2 AND 8");
                    table.CheckConstraint("chk_plan_custom_sessions_period", "end_period >= start_period");
                    table.CheckConstraint("chk_plan_custom_sessions_week", "start_week >= 1 AND end_week >= start_week AND end_week <= 30");
                    table.ForeignKey(
                        name: "fk_plan_custom_sessions_custom_course_id",
                        column: x => x.custom_course_id,
                        principalTable: "plan_custom_courses",
                        principalColumn: "custom_course_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plan_custom_sessions_end_period",
                        column: x => x.end_period,
                        principalTable: "class_periods",
                        principalColumn: "period_no");
                    table.ForeignKey(
                        name: "fk_plan_custom_sessions_start_period",
                        column: x => x.start_period,
                        principalTable: "class_periods",
                        principalColumn: "period_no");
                });

            migrationBuilder.CreateIndex(
                name: "ix_plan_custom_courses_plan_id",
                table: "plan_custom_courses",
                column: "plan_id");

            migrationBuilder.CreateIndex(
                name: "ix_plan_custom_sessions_custom_course_id",
                table: "plan_custom_sessions",
                column: "custom_course_id");

            migrationBuilder.CreateIndex(
                name: "ix_plan_custom_sessions_end_period",
                table: "plan_custom_sessions",
                column: "end_period");

            migrationBuilder.CreateIndex(
                name: "ix_plan_custom_sessions_start_period",
                table: "plan_custom_sessions",
                column: "start_period");

            migrationBuilder.CreateIndex(
                name: "ix_plan_sections_section_id",
                table: "plan_sections",
                column: "section_id");

            migrationBuilder.CreateIndex(
                name: "ix_schedule_plans_semester_id",
                table: "schedule_plans",
                column: "semester_id");

            migrationBuilder.CreateIndex(
                name: "uq_schedule_plans_student_id_semester_id",
                table: "schedule_plans",
                columns: new[] { "student_id", "semester_id" },
                unique: true,
                filter: "is_primary = 1");

            migrationBuilder.CreateIndex(
                name: "uq_schedule_plans_student_id_semester_id_name",
                table: "schedule_plans",
                columns: new[] { "student_id", "semester_id", "name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plan_custom_sessions");

            migrationBuilder.DropTable(
                name: "plan_sections");

            migrationBuilder.DropTable(
                name: "plan_custom_courses");

            migrationBuilder.DropTable(
                name: "schedule_plans");
        }
    }
}
