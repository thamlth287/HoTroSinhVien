using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class TightenUserPhoneCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_users_phone",
                table: "users");

            migrationBuilder.AddCheckConstraint(
                name: "chk_users_phone",
                table: "users",
                sql: "phone IS NULL OR (LEN(phone) = 10 AND phone LIKE '0%' AND phone NOT LIKE '%[^0-9]%')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "chk_users_phone",
                table: "users");

            migrationBuilder.AddCheckConstraint(
                name: "chk_users_phone",
                table: "users",
                sql: "phone IS NULL OR (LEN(phone) >= 9 AND phone NOT LIKE '%[^0-9+]%')");
        }
    }
}
