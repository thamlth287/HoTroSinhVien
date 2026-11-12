using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class UpdateClassPeriodTimes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)2,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(8, 40, 0), new TimeOnly(7, 50, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)3,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(9, 30, 0), new TimeOnly(8, 40, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)4,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(10, 20, 0), new TimeOnly(9, 30, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)5,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(11, 10, 0), new TimeOnly(10, 20, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)6,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(12, 0, 0), new TimeOnly(11, 10, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)7,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(13, 20, 0), new TimeOnly(12, 30, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)8,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(14, 10, 0), new TimeOnly(13, 20, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)9,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(15, 0, 0), new TimeOnly(14, 10, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)10,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(15, 50, 0), new TimeOnly(15, 0, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)11,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(16, 40, 0), new TimeOnly(15, 50, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)12,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(17, 30, 0), new TimeOnly(16, 40, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)13,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(18, 50, 0), new TimeOnly(18, 0, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)14,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(19, 40, 0), new TimeOnly(18, 50, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)15,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(20, 30, 0), new TimeOnly(19, 40, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)16,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(21, 20, 0), new TimeOnly(20, 30, 0) });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)2,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(8, 45, 0), new TimeOnly(7, 55, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)3,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(9, 40, 0), new TimeOnly(8, 50, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)4,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(10, 40, 0), new TimeOnly(9, 50, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)5,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(11, 35, 0), new TimeOnly(10, 45, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)6,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(12, 30, 0), new TimeOnly(11, 40, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)7,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(13, 35, 0), new TimeOnly(12, 45, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)8,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(14, 30, 0), new TimeOnly(13, 40, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)9,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(15, 25, 0), new TimeOnly(14, 35, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)10,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(16, 25, 0), new TimeOnly(15, 35, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)11,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(17, 20, 0), new TimeOnly(16, 30, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)12,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(18, 15, 0), new TimeOnly(17, 25, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)13,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(19, 20, 0), new TimeOnly(18, 30, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)14,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(20, 15, 0), new TimeOnly(19, 25, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)15,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(21, 10, 0), new TimeOnly(20, 20, 0) });

            migrationBuilder.UpdateData(
                table: "class_periods",
                keyColumn: "period_no",
                keyValue: (byte)16,
                columns: new[] { "end_time", "start_time" },
                values: new object[] { new TimeOnly(22, 5, 0), new TimeOnly(21, 15, 0) });
        }
    }
}
