using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddGrades : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "grade_conversions",
                columns: table => new
                {
                    letter_grade = table.Column<string>(type: "varchar(2)", unicode: false, maxLength: 2, nullable: false),
                    min_score = table.Column<decimal>(type: "decimal(3,1)", nullable: false),
                    max_score = table.Column<decimal>(type: "decimal(3,1)", nullable: false),
                    grade_point = table.Column<decimal>(type: "decimal(2,1)", nullable: false),
                    is_passed = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grade_conversions", x => x.letter_grade);
                    table.CheckConstraint("chk_grade_conversion_point", "grade_point BETWEEN 0 AND 4");
                    table.CheckConstraint("chk_grade_conversion_range", "min_score >= 0 AND min_score <= max_score AND max_score <= 10");
                });

            migrationBuilder.CreateTable(
                name: "student_courses",
                columns: table => new
                {
                    student_course_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    semester_id = table.Column<int>(type: "int", nullable: false),
                    course_id = table.Column<int>(type: "int", nullable: true),
                    custom_code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    custom_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    custom_credits = table.Column<byte>(type: "tinyint", nullable: true),
                    custom_counts_toward_gpa = table.Column<bool>(type: "bit", nullable: true),
                    study_status = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false, defaultValue: "PLANNED"),
                    component_score_1 = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    component_score_2 = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    final_exam_score = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    special_grade_code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    component_score = table.Column<decimal>(type: "decimal(3,1)", nullable: true, computedColumnSql: "CAST(ROUND(component_score_1 * 0.7 + component_score_2 * 0.3, 1) AS decimal(3,1))", stored: true),
                    course_score = table.Column<decimal>(type: "decimal(3,1)", nullable: true, computedColumnSql: "CAST(ROUND(CAST(ROUND(component_score_1 * 0.7 + component_score_2 * 0.3, 1) AS decimal(3,1)) * 0.3 + final_exam_score * 0.7, 1) AS decimal(3,1))", stored: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_courses", x => x.student_course_id);
                    table.CheckConstraint("chk_sc_completed", "study_status <> 'COMPLETED' OR (component_score_1 IS NOT NULL AND component_score_2 IS NOT NULL AND final_exam_score IS NOT NULL AND special_grade_code IS NULL)");
                    table.CheckConstraint("chk_sc_component1", "component_score_1 IS NULL OR component_score_1 BETWEEN 0 AND 10");
                    table.CheckConstraint("chk_sc_component2", "component_score_2 IS NULL OR component_score_2 BETWEEN 0 AND 10");
                    table.CheckConstraint("chk_sc_course_source", "(course_id IS NOT NULL AND custom_code IS NULL AND custom_name IS NULL AND custom_credits IS NULL AND custom_counts_toward_gpa IS NULL) OR (course_id IS NULL AND custom_name IS NOT NULL AND custom_credits IS NOT NULL AND custom_counts_toward_gpa IS NOT NULL)");
                    table.CheckConstraint("chk_sc_custom_code_upper", "custom_code IS NULL OR custom_code COLLATE Latin1_General_BIN2 = UPPER(custom_code) COLLATE Latin1_General_BIN2");
                    table.CheckConstraint("chk_sc_custom_credits", "custom_credits IS NULL OR custom_credits BETWEEN 1 AND 15");
                    table.CheckConstraint("chk_sc_final", "final_exam_score IS NULL OR final_exam_score BETWEEN 0 AND 10");
                    table.CheckConstraint("chk_sc_special_code", "special_grade_code IS NULL OR (special_grade_code LIKE 'N[0-9]%' AND final_exam_score IS NULL)");
                    table.CheckConstraint("chk_sc_status", "study_status IN ('PLANNED','STUDYING','COMPLETED')");
                    table.ForeignKey(
                        name: "fk_student_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "course_id");
                    table.ForeignKey(
                        name: "fk_student_courses_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "semester_id");
                    table.ForeignKey(
                        name: "fk_student_courses_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "grade_conversions",
                columns: new[] { "letter_grade", "grade_point", "is_passed", "max_score", "min_score" },
                values: new object[,]
                {
                    { "A", 3.8m, true, 8.9m, 8.5m },
                    { "A+", 4.0m, true, 10.0m, 9.0m },
                    { "B", 3.0m, true, 7.7m, 7.0m },
                    { "B+", 3.5m, true, 8.4m, 7.8m },
                    { "C", 2.0m, true, 6.2m, 5.5m },
                    { "C+", 2.4m, true, 6.9m, 6.3m },
                    { "D", 1.0m, true, 4.7m, 4.0m },
                    { "D+", 1.5m, true, 5.4m, 4.8m },
                    { "F", 0.0m, false, 3.9m, 0.0m }
                });

            migrationBuilder.CreateIndex(
                name: "uq_grade_conversions_min_score",
                table: "grade_conversions",
                column: "min_score",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_student_courses_course_id",
                table: "student_courses",
                column: "course_id");

            migrationBuilder.CreateIndex(
                name: "ix_student_courses_semester_id",
                table: "student_courses",
                column: "semester_id");

            migrationBuilder.CreateIndex(
                name: "uq_student_courses_student_id_semester_id_course_id",
                table: "student_courses",
                columns: new[] { "student_id", "semester_id", "course_id" },
                unique: true,
                filter: "course_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "uq_student_courses_student_id_semester_id_custom_name",
                table: "student_courses",
                columns: new[] { "student_id", "semester_id", "custom_name" },
                unique: true,
                filter: "course_id IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "grade_conversions");

            migrationBuilder.DropTable(
                name: "student_courses");
        }
    }
}
