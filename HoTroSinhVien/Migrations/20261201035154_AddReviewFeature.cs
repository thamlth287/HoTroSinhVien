using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewFeature : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "review_attempts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    is_exam = table.Column<bool>(type: "bit", nullable: false),
                    deadline = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    questions_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    answers_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    position = table.Column<int>(type: "int", nullable: false),
                    can_advance = table.Column<bool>(type: "bit", nullable: false),
                    finished = table.Column<bool>(type: "bit", nullable: false),
                    version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_review_attempts", x => x.id);
                    table.ForeignKey(
                        name: "fk_review_attempts_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "review_sets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    course_id = table.Column<int>(type: "int", nullable: false),
                    owner_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    question_count = table.Column<int>(type: "int", nullable: false),
                    questions_json = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_review_sets", x => x.id);
                    table.ForeignKey(
                        name: "fk_review_sets_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "course_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_review_sets_owner_id",
                        column: x => x.owner_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_review_attempts_student_id",
                table: "review_attempts",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_sets_course_id",
                table: "review_sets",
                column: "course_id");

            migrationBuilder.CreateIndex(
                name: "ix_review_sets_owner_id_course_id",
                table: "review_sets",
                columns: new[] { "owner_id", "course_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "review_attempts");

            migrationBuilder.DropTable(
                name: "review_sets");
        }
    }
}
