using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddAcademicSkills : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "skills",
                columns: table => new
                {
                    skill_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    skill_code = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    skill_name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                    description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    is_active = table.Column<bool>(type: "bit", nullable: false),
                    display_order = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_skills", x => x.skill_id);
                });

            migrationBuilder.CreateTable(
                name: "course_skill_weights",
                columns: table => new
                {
                    course_id = table.Column<int>(type: "int", nullable: false),
                    skill_id = table.Column<int>(type: "int", nullable: false),
                    weight = table.Column<decimal>(type: "decimal(7,6)", precision: 7, scale: 6, nullable: false),
                    source = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    is_verified = table.Column<bool>(type: "bit", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_course_skill_weights", x => new { x.course_id, x.skill_id });
                    table.CheckConstraint("chk_course_skill_weights_weight", "weight > 0 AND weight <= 1");
                    table.ForeignKey(
                        name: "fk_course_skill_weights_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "course_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_course_skill_weights_skill_id",
                        column: x => x.skill_id,
                        principalTable: "skills",
                        principalColumn: "skill_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "skills",
                columns: new[] { "skill_id", "description", "display_order", "is_active", "skill_code", "skill_name" },
                values: new object[,]
                {
                    { 1, null, 1, true, "PROGRAMMING", "Lập trình" },
                    { 2, null, 2, true, "ALGORITHM", "Thuật toán và cấu trúc dữ liệu" },
                    { 3, null, 3, true, "MATHEMATICS", "Toán học và tư duy logic" },
                    { 4, null, 4, true, "DATABASE", "Cơ sở dữ liệu" },
                    { 5, null, 5, true, "NETWORK", "Mạng máy tính" },
                    { 6, null, 6, true, "SYSTEM", "Hệ điều hành và hệ thống" },
                    { 7, null, 7, true, "SECURITY", "An toàn thông tin" },
                    { 8, null, 8, true, "CRYPTOGRAPHY", "Mật mã học" },
                    { 9, null, 9, true, "EMBEDDED", "Hệ thống nhúng" },
                    { 10, null, 10, true, "SOFTWARE_ENGINEERING", "Công nghệ phần mềm" },
                    { 11, null, 11, true, "ELECTRONICS", "Điện tử và phần cứng" },
                    { 12, null, 12, true, "LANGUAGE", "Ngoại ngữ" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_course_skill_weights_skill_id",
                table: "course_skill_weights",
                column: "skill_id");

            migrationBuilder.CreateIndex(
                name: "uq_skills_skill_code",
                table: "skills",
                column: "skill_code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "course_skill_weights");

            migrationBuilder.DropTable(
                name: "skills");
        }
    }
}
