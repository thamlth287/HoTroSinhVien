using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddRegistrationCourses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "student_registration_courses",
                columns: table => new
                {
                    registration_course_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    semester_id = table.Column<int>(type: "int", nullable: false),
                    course_name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    credits = table.Column<byte>(type: "tinyint", nullable: true),
                    course_id = table.Column<int>(type: "int", nullable: true),
                    qldt_value = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    registered_section_code = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    synced_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_student_registration_courses", x => x.registration_course_id);
                    table.ForeignKey(
                        name: "fk_student_registration_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "course_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "fk_student_registration_courses_semester_id",
                        column: x => x.semester_id,
                        principalTable: "semesters",
                        principalColumn: "semester_id");
                    table.ForeignKey(
                        name: "fk_student_registration_courses_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_student_registration_courses_course_id",
                table: "student_registration_courses",
                column: "course_id");

            migrationBuilder.CreateIndex(
                name: "ix_student_registration_courses_semester_id",
                table: "student_registration_courses",
                column: "semester_id");

            migrationBuilder.CreateIndex(
                name: "uq_student_registration_courses_student_id_semester_id_course_name",
                table: "student_registration_courses",
                columns: new[] { "student_id", "semester_id", "course_name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "student_registration_courses");
        }
    }
}
