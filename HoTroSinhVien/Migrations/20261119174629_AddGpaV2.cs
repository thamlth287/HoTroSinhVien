using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddGpaV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_retake_result",
                table: "student_courses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<long>(
                name: "last_import_batch_id",
                table: "student_courses",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "official_course_score",
                table: "student_courses",
                type: "decimal(4,2)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "official_letter_grade",
                table: "student_courses",
                type: "varchar(2)",
                unicode: false,
                maxLength: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "official_result_code",
                table: "student_courses",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "grade_import_batches",
                columns: table => new
                {
                    grade_import_batch_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    file_name = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    file_sha_256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    semester_id = table.Column<int>(type: "int", nullable: false),
                    import_type = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    status = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    created_by = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    imported_at = table.Column<DateTime>(type: "datetime2(0)", nullable: true),
                    error_message = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grade_import_batches", x => x.grade_import_batch_id);
                    table.CheckConstraint("chk_grade_import_batches_status", "status IN ('DRAFT','VALIDATED','IMPORTED')");
                    table.CheckConstraint("chk_grade_import_batches_type", "import_type IN ('ORIGINAL','RETAKE')");
                    table.ForeignKey(
                        name: "fk_grade_import_batches_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_grade_import_batches_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "semester_id");
                });

            migrationBuilder.CreateTable(
                name: "simulation_plans",
                columns: table => new
                {
                    simulation_plan_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    initial_snapshot_json = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    target_gpa = table.Column<decimal>(type: "decimal(3,2)", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_simulation_plans", x => x.simulation_plan_id);
                    table.CheckConstraint("chk_simulation_plans_target", "target_gpa BETWEEN 0 AND 4");
                    table.ForeignKey(
                        name: "fk_simulation_plans_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "grade_change_logs",
                columns: table => new
                {
                    grade_change_log_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_course_id = table.Column<long>(type: "bigint", nullable: false),
                    grade_import_batch_id = table.Column<long>(type: "bigint", nullable: false),
                    change_type = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    before_json = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    after_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    changed_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grade_change_logs", x => x.grade_change_log_id);
                    table.CheckConstraint("chk_grade_change_logs_type", "change_type IN ('IMPORT','CORRECTION','RETAKE')");
                    table.ForeignKey(
                        name: "fk_grade_change_logs_grade_import_batch_id",
                        column: x => x.grade_import_batch_id,
                        principalTable: "grade_import_batches",
                        principalColumn: "grade_import_batch_id");
                    table.ForeignKey(
                        name: "fk_grade_change_logs_student_course_id",
                        column: x => x.student_course_id,
                        principalTable: "student_courses",
                        principalColumn: "student_course_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "grade_import_rows",
                columns: table => new
                {
                    grade_import_row_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    grade_import_batch_id = table.Column<long>(type: "bigint", nullable: false),
                    page_number = table.Column<int>(type: "int", nullable: false),
                    row_number = table.Column<int>(type: "int", nullable: false),
                    student_code = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    student_name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    class_name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    course_code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    course_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    credits = table.Column<byte>(type: "tinyint", nullable: true),
                    component_score_1 = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    component_score_2 = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    final_exam_score = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    course_score = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    letter_grade = table.Column<string>(type: "varchar(2)", unicode: false, maxLength: 2, nullable: true),
                    result_code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    matched_student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    matched_course_id = table.Column<int>(type: "int", nullable: true),
                    status = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    raw_data_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    validation_errors = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_grade_import_rows", x => x.grade_import_row_id);
                    table.CheckConstraint("chk_grade_import_rows_status", "status IN ('PENDING','VALID','INVALID','SKIPPED','IMPORTED')");
                    table.ForeignKey(
                        name: "fk_grade_import_rows_grade_import_batch_id",
                        column: x => x.grade_import_batch_id,
                        principalTable: "grade_import_batches",
                        principalColumn: "grade_import_batch_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_grade_import_rows_matched_course_id",
                        column: x => x.matched_course_id,
                        principalTable: "courses",
                        principalColumn: "course_id");
                    table.ForeignKey(
                        name: "fk_grade_import_rows_matched_student_id",
                        column: x => x.matched_student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "simulation_courses",
                columns: table => new
                {
                    simulation_course_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    simulation_plan_id = table.Column<long>(type: "bigint", nullable: false),
                    semester_id = table.Column<int>(type: "int", nullable: false),
                    source_student_course_id = table.Column<long>(type: "bigint", nullable: true),
                    course_code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    course_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    credits = table.Column<byte>(type: "tinyint", nullable: true),
                    component_score_1 = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    component_score_2 = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    final_exam_score = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    course_score = table.Column<decimal>(type: "decimal(4,2)", nullable: true),
                    letter_grade = table.Column<string>(type: "varchar(2)", unicode: false, maxLength: 2, nullable: true),
                    result_code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    include_in_gpa = table.Column<bool>(type: "bit", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_simulation_courses", x => x.simulation_course_id);
                    table.CheckConstraint("chk_simulation_courses_credits", "credits IS NULL OR credits BETWEEN 1 AND 15");
                    table.CheckConstraint("chk_simulation_courses_scores", "(component_score_1 IS NULL OR component_score_1 BETWEEN 0 AND 10) AND (component_score_2 IS NULL OR component_score_2 BETWEEN 0 AND 10) AND (final_exam_score IS NULL OR final_exam_score BETWEEN 0 AND 10) AND (course_score IS NULL OR course_score BETWEEN 0 AND 10)");
                    table.ForeignKey(
                        name: "fk_simulation_courses_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "semester_id");
                    table.ForeignKey(
                        name: "fk_simulation_courses_simulation_plan_id",
                        column: x => x.simulation_plan_id,
                        principalTable: "simulation_plans",
                        principalColumn: "simulation_plan_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_simulation_courses_source_student_course_id",
                        column: x => x.source_student_course_id,
                        principalTable: "student_courses",
                        principalColumn: "student_course_id");
                });

            migrationBuilder.CreateIndex(
                name: "ix_student_courses_last_import_batch_id",
                table: "student_courses",
                column: "last_import_batch_id");

            migrationBuilder.AddCheckConstraint(
                name: "chk_sc_official_score",
                table: "student_courses",
                sql: "official_course_score IS NULL OR official_course_score BETWEEN 0 AND 10");

            migrationBuilder.CreateIndex(
                name: "ix_grade_change_logs_grade_import_batch_id",
                table: "grade_change_logs",
                column: "grade_import_batch_id");

            migrationBuilder.CreateIndex(
                name: "ix_grade_change_logs_student_course_id_changed_at",
                table: "grade_change_logs",
                columns: new[] { "student_course_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_grade_import_batches_created_by",
                table: "grade_import_batches",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "ix_grade_import_batches_semester_id",
                table: "grade_import_batches",
                column: "semester_id");

            migrationBuilder.CreateIndex(
                name: "uq_grade_import_batches_file_sha_256",
                table: "grade_import_batches",
                column: "file_sha_256",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_grade_import_rows_grade_import_batch_id_status",
                table: "grade_import_rows",
                columns: new[] { "grade_import_batch_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_grade_import_rows_matched_course_id",
                table: "grade_import_rows",
                column: "matched_course_id");

            migrationBuilder.CreateIndex(
                name: "ix_grade_import_rows_matched_student_id",
                table: "grade_import_rows",
                column: "matched_student_id");

            migrationBuilder.CreateIndex(
                name: "uq_grade_import_rows_grade_import_batch_id_page_number_row_number",
                table: "grade_import_rows",
                columns: new[] { "grade_import_batch_id", "page_number", "row_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_simulation_courses_semester_id",
                table: "simulation_courses",
                column: "semester_id");

            migrationBuilder.CreateIndex(
                name: "ix_simulation_courses_simulation_plan_id_semester_id",
                table: "simulation_courses",
                columns: new[] { "simulation_plan_id", "semester_id" });

            migrationBuilder.CreateIndex(
                name: "ix_simulation_courses_source_student_course_id",
                table: "simulation_courses",
                column: "source_student_course_id");

            migrationBuilder.CreateIndex(
                name: "ux_simulation_courses_source",
                table: "simulation_courses",
                columns: new[] { "simulation_plan_id", "source_student_course_id" },
                unique: true,
                filter: "source_student_course_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "uq_simulation_plans_student_id",
                table: "simulation_plans",
                column: "student_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_student_courses_last_import_batch_id",
                table: "student_courses",
                column: "last_import_batch_id",
                principalTable: "grade_import_batches",
                principalColumn: "grade_import_batch_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_student_courses_last_import_batch_id",
                table: "student_courses");

            migrationBuilder.DropTable(
                name: "grade_change_logs");

            migrationBuilder.DropTable(
                name: "grade_import_rows");

            migrationBuilder.DropTable(
                name: "simulation_courses");

            migrationBuilder.DropTable(
                name: "grade_import_batches");

            migrationBuilder.DropTable(
                name: "simulation_plans");

            migrationBuilder.DropIndex(
                name: "ix_student_courses_last_import_batch_id",
                table: "student_courses");

            migrationBuilder.DropCheckConstraint(
                name: "chk_sc_official_score",
                table: "student_courses");

            migrationBuilder.DropColumn(
                name: "is_retake_result",
                table: "student_courses");

            migrationBuilder.DropColumn(
                name: "last_import_batch_id",
                table: "student_courses");

            migrationBuilder.DropColumn(
                name: "official_course_score",
                table: "student_courses");

            migrationBuilder.DropColumn(
                name: "official_letter_grade",
                table: "student_courses");

            migrationBuilder.DropColumn(
                name: "official_result_code",
                table: "student_courses");
        }
    }
}
