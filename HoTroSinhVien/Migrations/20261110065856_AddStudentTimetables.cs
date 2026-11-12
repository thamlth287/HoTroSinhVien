using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddStudentTimetables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "personal_events",
                columns: table => new
                {
                    event_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    semester_id = table.Column<int>(type: "int", nullable: false),
                    name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    note = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_personal_events", x => x.event_id);
                    table.ForeignKey(
                        name: "fk_personal_events_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "semester_id");
                    table.ForeignKey(
                        name: "fk_personal_events_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "student_timetables",
                columns: table => new
                {
                    timetable_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    semester_id = table.Column<int>(type: "int", nullable: false),
                    synced_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_timetables", x => x.timetable_id);
                    table.ForeignKey(
                        name: "fk_student_timetables_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "semester_id");
                    table.ForeignKey(
                        name: "fk_student_timetables_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "personal_event_sessions",
                columns: table => new
                {
                    session_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    event_id = table.Column<int>(type: "int", nullable: false),
                    day_of_week = table.Column<byte>(type: "tinyint", nullable: false),
                    start_period = table.Column<byte>(type: "tinyint", nullable: false),
                    end_period = table.Column<byte>(type: "tinyint", nullable: false),
                    room = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    start_week = table.Column<byte>(type: "tinyint", nullable: false),
                    end_week = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_personal_event_sessions", x => x.session_id);
                    table.CheckConstraint("chk_personal_event_sessions_day", "day_of_week BETWEEN 2 AND 8");
                    table.CheckConstraint("chk_personal_event_sessions_period", "end_period >= start_period");
                    table.CheckConstraint("chk_personal_event_sessions_week", "start_week >= 1 AND end_week >= start_week AND end_week <= 30");
                    table.ForeignKey(
                        name: "fk_personal_event_sessions_end_period",
                        column: x => x.end_period,
                        principalTable: "class_periods",
                        principalColumn: "period_no");
                    table.ForeignKey(
                        name: "fk_personal_event_sessions_event_id",
                        column: x => x.event_id,
                        principalTable: "personal_events",
                        principalColumn: "event_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_personal_event_sessions_start_period",
                        column: x => x.start_period,
                        principalTable: "class_periods",
                        principalColumn: "period_no");
                });

            migrationBuilder.CreateTable(
                name: "student_timetable_sections",
                columns: table => new
                {
                    timetable_id = table.Column<int>(type: "int", nullable: false),
                    section_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_timetable_sections", x => new { x.timetable_id, x.section_id });
                    table.ForeignKey(
                        name: "fk_student_timetable_sections_section_id",
                        column: x => x.section_id,
                        principalTable: "course_sections",
                        principalColumn: "section_id");
                    table.ForeignKey(
                        name: "fk_student_timetable_sections_timetable_id",
                        column: x => x.timetable_id,
                        principalTable: "student_timetables",
                        principalColumn: "timetable_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_personal_event_sessions_end_period",
                table: "personal_event_sessions",
                column: "end_period");

            migrationBuilder.CreateIndex(
                name: "ix_personal_event_sessions_event_id",
                table: "personal_event_sessions",
                column: "event_id");

            migrationBuilder.CreateIndex(
                name: "ix_personal_event_sessions_start_period",
                table: "personal_event_sessions",
                column: "start_period");

            migrationBuilder.CreateIndex(
                name: "ix_personal_events_semester_id",
                table: "personal_events",
                column: "semester_id");

            migrationBuilder.CreateIndex(
                name: "uq_personal_events_student_id_semester_id_name",
                table: "personal_events",
                columns: new[] { "student_id", "semester_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_student_timetable_sections_section_id",
                table: "student_timetable_sections",
                column: "section_id");

            migrationBuilder.CreateIndex(
                name: "ix_student_timetables_semester_id",
                table: "student_timetables",
                column: "semester_id");

            migrationBuilder.CreateIndex(
                name: "uq_student_timetables_student_id_semester_id",
                table: "student_timetables",
                columns: new[] { "student_id", "semester_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "personal_event_sessions");

            migrationBuilder.DropTable(
                name: "student_timetable_sections");

            migrationBuilder.DropTable(
                name: "personal_events");

            migrationBuilder.DropTable(
                name: "student_timetables");
        }
    }
}
