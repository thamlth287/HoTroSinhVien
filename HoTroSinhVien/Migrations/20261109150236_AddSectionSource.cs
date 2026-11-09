using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddSectionSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "source",
                table: "course_sections",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: false,
                defaultValue: "ADMIN");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "source",
                table: "course_sections");
        }
    }
}
