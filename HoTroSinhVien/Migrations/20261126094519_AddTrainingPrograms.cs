using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddTrainingPrograms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "uq_courses_code",
                table: "courses");

            // ALTER COLUMN bị chặn khi cột nằm trong CHECK constraint -> bỏ ra rồi thêm lại
            migrationBuilder.DropCheckConstraint(
                name: "chk_courses_code_upper",
                table: "courses");

            migrationBuilder.AlterColumn<string>(
                name: "code",
                table: "courses",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AddCheckConstraint(
                name: "chk_courses_code_upper",
                table: "courses",
                sql: "code COLLATE Latin1_General_BIN2 = UPPER(code) COLLATE Latin1_General_BIN2");


            migrationBuilder.CreateTable(
                name: "training_programs",
                columns: table => new
                {
                    program_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_training_programs", x => x.program_id);
                });

            migrationBuilder.CreateTable(
                name: "elective_groups",
                columns: table => new
                {
                    group_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    program_id = table.Column<int>(type: "int", nullable: false),
                    semester_no = table.Column<byte>(type: "tinyint", nullable: false),
                    title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    group_code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    credits_required = table.Column<byte>(type: "tinyint", nullable: false),
                    note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_elective_groups", x => x.group_id);
                    table.CheckConstraint("chk_elective_groups_credits", "credits_required BETWEEN 1 AND 60");
                    table.CheckConstraint("chk_elective_groups_semester", "semester_no BETWEEN 1 AND 12");
                    table.ForeignKey(
                        name: "fk_elective_groups_program_id",
                        column: x => x.program_id,
                        principalTable: "training_programs",
                        principalColumn: "program_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "program_courses",
                columns: table => new
                {
                    program_course_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    program_id = table.Column<int>(type: "int", nullable: false),
                    course_id = table.Column<int>(type: "int", nullable: false),
                    semester_no = table.Column<byte>(type: "tinyint", nullable: false),
                    requirement = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    group_id = table.Column<int>(type: "int", nullable: true),
                    track = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    sort_order = table.Column<short>(type: "smallint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_program_courses", x => x.program_course_id);
                    table.CheckConstraint("chk_program_courses_group", "(requirement = 'ELECTIVE' AND group_id IS NOT NULL) OR (requirement = 'REQUIRED' AND group_id IS NULL)");
                    table.CheckConstraint("chk_program_courses_requirement", "requirement IN ('REQUIRED','ELECTIVE')");
                    table.CheckConstraint("chk_program_courses_semester", "semester_no BETWEEN 1 AND 12");
                    table.CheckConstraint("chk_program_courses_track", "track IS NULL OR track IN ('DO_AN','THI_TN')");
                    table.ForeignKey(
                        name: "fk_program_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "course_id");
                    table.ForeignKey(
                        name: "fk_program_courses_group_id",
                        column: x => x.group_id,
                        principalTable: "elective_groups",
                        principalColumn: "group_id");
                    table.ForeignKey(
                        name: "fk_program_courses_program_id",
                        column: x => x.program_id,
                        principalTable: "training_programs",
                        principalColumn: "program_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "uq_courses_code",
                table: "courses",
                column: "code",
                unique: true,
                filter: "[code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_elective_groups_program_id_semester_no",
                table: "elective_groups",
                columns: new[] { "program_id", "semester_no" });

            migrationBuilder.CreateIndex(
                name: "ix_program_courses_course_id",
                table: "program_courses",
                column: "course_id");

            migrationBuilder.CreateIndex(
                name: "ix_program_courses_group_id",
                table: "program_courses",
                column: "group_id");

            migrationBuilder.CreateIndex(
                name: "ix_program_courses_program_id_semester_no",
                table: "program_courses",
                columns: new[] { "program_id", "semester_no" });

            migrationBuilder.CreateIndex(
                name: "uq_program_courses_program_id_course_id_track",
                table: "program_courses",
                columns: new[] { "program_id", "course_id", "track" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_training_programs_name",
                table: "training_programs",
                column: "name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "program_courses");

            migrationBuilder.DropTable(
                name: "elective_groups");

            migrationBuilder.DropTable(
                name: "training_programs");

            migrationBuilder.DropIndex(
                name: "uq_courses_code",
                table: "courses");

            // Quay lại NOT NULL: môn chưa có mã được gán mã tạm "NOCODE-<id>" để không mất dữ liệu
            migrationBuilder.Sql("UPDATE courses SET code = CONCAT('NOCODE-', course_id) WHERE code IS NULL;");

            // ALTER COLUMN bị chặn khi cột nằm trong CHECK constraint -> bỏ ra rồi thêm lại
            migrationBuilder.DropCheckConstraint(
                name: "chk_courses_code_upper",
                table: "courses");

            migrationBuilder.AlterColumn<string>(
                name: "code",
                table: "courses",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "chk_courses_code_upper",
                table: "courses",
                sql: "code COLLATE Latin1_General_BIN2 = UPPER(code) COLLATE Latin1_General_BIN2");


            migrationBuilder.CreateIndex(
                name: "uq_courses_code",
                table: "courses",
                column: "code",
                unique: true);
        }
    }
}
