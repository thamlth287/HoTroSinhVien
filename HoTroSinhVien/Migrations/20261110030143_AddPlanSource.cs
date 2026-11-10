using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddPlanSource : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "uq_schedule_plans_student_id_semester_id",
                table: "schedule_plans",
                newName: "ux_schedule_plans_primary");

            migrationBuilder.AddColumn<string>(
                name: "source",
                table: "schedule_plans",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: false,
                defaultValue: "MANUAL");

            migrationBuilder.AddColumn<DateTime>(
                name: "synced_at",
                table: "schedule_plans",
                type: "datetime2(0)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_schedule_plans_qldt",
                table: "schedule_plans",
                columns: new[] { "student_id", "semester_id" },
                unique: true,
                filter: "source = 'QLDT'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_schedule_plans_qldt",
                table: "schedule_plans");

            migrationBuilder.DropColumn(
                name: "source",
                table: "schedule_plans");

            migrationBuilder.DropColumn(
                name: "synced_at",
                table: "schedule_plans");

            migrationBuilder.RenameIndex(
                name: "ux_schedule_plans_primary",
                table: "schedule_plans",
                newName: "uq_schedule_plans_student_id_semester_id");
        }
    }
}
