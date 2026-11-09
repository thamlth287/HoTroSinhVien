using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddCourseSections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "class_periods",
                columns: table => new
                {
                    period_no = table.Column<byte>(type: "tinyint", nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time(0)", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_class_periods", x => x.period_no);
                    table.CheckConstraint("chk_class_periods_no", "period_no BETWEEN 1 AND 16");
                    table.CheckConstraint("chk_class_periods_time", "end_time > start_time");
                });

            migrationBuilder.CreateTable(
                name: "course_sections",
                columns: table => new
                {
                    section_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    semester_id = table.Column<int>(type: "int", nullable: false),
                    course_id = table.Column<int>(type: "int", nullable: false),
                    section_code = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    lecturer_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    capacity = table.Column<short>(type: "smallint", nullable: true),
                    status = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false, defaultValue: "PLANNED"),
                    cohort_group = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    note = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_course_sections", x => x.section_id);
                    table.CheckConstraint("chk_course_sections_capacity", "capacity IS NULL OR capacity BETWEEN 1 AND 1000");
                    table.CheckConstraint("chk_course_sections_status", "status IN ('PLANNED','CANCELLED')");
                    table.ForeignKey(
                        name: "fk_course_sections_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "course_id");
                    table.ForeignKey(
                        name: "fk_course_sections_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "semester_id");
                });

            migrationBuilder.CreateTable(
                name: "section_sessions",
                columns: table => new
                {
                    session_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    section_id = table.Column<int>(type: "int", nullable: false),
                    session_type = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false, defaultValue: "THEORY"),
                    day_of_week = table.Column<byte>(type: "tinyint", nullable: false),
                    start_period = table.Column<byte>(type: "tinyint", nullable: false),
                    end_period = table.Column<byte>(type: "tinyint", nullable: false),
                    room = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    start_week = table.Column<byte>(type: "tinyint", nullable: false),
                    end_week = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_section_sessions", x => x.session_id);
                    table.CheckConstraint("chk_section_sessions_day", "day_of_week BETWEEN 2 AND 8");
                    table.CheckConstraint("chk_section_sessions_period", "end_period >= start_period");
                    table.CheckConstraint("chk_section_sessions_type", "session_type IN ('THEORY','PRACTICE')");
                    table.CheckConstraint("chk_section_sessions_week", "start_week >= 1 AND end_week >= start_week AND end_week <= 30");
                    table.ForeignKey(
                        name: "fk_section_sessions_end_period",
                        column: x => x.end_period,
                        principalTable: "class_periods",
                        principalColumn: "period_no");
                    table.ForeignKey(
                        name: "fk_section_sessions_section_id",
                        column: x => x.section_id,
                        principalTable: "course_sections",
                        principalColumn: "section_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_section_sessions_start_period",
                        column: x => x.start_period,
                        principalTable: "class_periods",
                        principalColumn: "period_no");
                });

            migrationBuilder.InsertData(
                table: "class_periods",
                columns: new[] { "period_no", "end_time", "start_time" },
                values: new object[,]
                {
                    { (byte)1, new TimeOnly(7, 50, 0), new TimeOnly(7, 0, 0) },
                    { (byte)2, new TimeOnly(8, 45, 0), new TimeOnly(7, 55, 0) },
                    { (byte)3, new TimeOnly(9, 40, 0), new TimeOnly(8, 50, 0) },
                    { (byte)4, new TimeOnly(10, 40, 0), new TimeOnly(9, 50, 0) },
                    { (byte)5, new TimeOnly(11, 35, 0), new TimeOnly(10, 45, 0) },
                    { (byte)6, new TimeOnly(12, 30, 0), new TimeOnly(11, 40, 0) },
                    { (byte)7, new TimeOnly(13, 35, 0), new TimeOnly(12, 45, 0) },
                    { (byte)8, new TimeOnly(14, 30, 0), new TimeOnly(13, 40, 0) },
                    { (byte)9, new TimeOnly(15, 25, 0), new TimeOnly(14, 35, 0) },
                    { (byte)10, new TimeOnly(16, 25, 0), new TimeOnly(15, 35, 0) },
                    { (byte)11, new TimeOnly(17, 20, 0), new TimeOnly(16, 30, 0) },
                    { (byte)12, new TimeOnly(18, 15, 0), new TimeOnly(17, 25, 0) },
                    { (byte)13, new TimeOnly(19, 20, 0), new TimeOnly(18, 30, 0) },
                    { (byte)14, new TimeOnly(20, 15, 0), new TimeOnly(19, 25, 0) },
                    { (byte)15, new TimeOnly(21, 10, 0), new TimeOnly(20, 20, 0) },
                    { (byte)16, new TimeOnly(22, 5, 0), new TimeOnly(21, 15, 0) }
                });

            migrationBuilder.CreateIndex(
                name: "ix_course_sections_course_id_semester_id",
                table: "course_sections",
                columns: new[] { "course_id", "semester_id" });

            migrationBuilder.CreateIndex(
                name: "ix_course_sections_lecturer_name",
                table: "course_sections",
                column: "lecturer_name");

            migrationBuilder.CreateIndex(
                name: "ix_course_sections_semester_id_cohort_group",
                table: "course_sections",
                columns: new[] { "semester_id", "cohort_group" });

            migrationBuilder.CreateIndex(
                name: "uq_course_sections_semester_id_section_code",
                table: "course_sections",
                columns: new[] { "semester_id", "section_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_section_sessions_day_of_week_start_period_end_period",
                table: "section_sessions",
                columns: new[] { "day_of_week", "start_period", "end_period" });

            migrationBuilder.CreateIndex(
                name: "ix_section_sessions_end_period",
                table: "section_sessions",
                column: "end_period");

            migrationBuilder.CreateIndex(
                name: "ix_section_sessions_section_id",
                table: "section_sessions",
                column: "section_id");

            migrationBuilder.CreateIndex(
                name: "ix_section_sessions_start_period",
                table: "section_sessions",
                column: "start_period");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "section_sessions");

            migrationBuilder.DropTable(
                name: "class_periods");

            migrationBuilder.DropTable(
                name: "course_sections");
        }
    }
}
