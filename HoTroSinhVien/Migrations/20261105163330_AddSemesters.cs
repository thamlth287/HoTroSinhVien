using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddSemesters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "semesters",
                columns: table => new
                {
                    semester_id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", nullable: false, defaultValueSql: "CONVERT(DATETIME2(0), SYSDATETIMEOFFSET() AT TIME ZONE 'SE Asia Standard Time')")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_semesters", x => x.semester_id);
                    table.CheckConstraint("chk_semesters_dates", "end_date > start_date");
                    table.CheckConstraint("chk_semesters_end_sunday", "DATEDIFF(day, '19000101', end_date) % 7 = 6");
                    table.CheckConstraint("chk_semesters_start_monday", "DATEDIFF(day, '19000101', start_date) % 7 = 0");
                });

            migrationBuilder.CreateIndex(
                name: "ix_semesters_start_date_end_date",
                table: "semesters",
                columns: new[] { "start_date", "end_date" });

            migrationBuilder.CreateIndex(
                name: "uq_semesters_name",
                table: "semesters",
                column: "name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "semesters");
        }
    }
}
