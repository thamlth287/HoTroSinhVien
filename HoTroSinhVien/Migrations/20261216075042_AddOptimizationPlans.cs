using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HoTroSinhVien.Migrations
{
    /// <inheritdoc />
    public partial class AddOptimizationPlans : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "optimization_plans",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    student_id = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    request_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    source_hash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    cost_hash = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    target_gpa = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: false),
                    effective_target_gpa = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: false),
                    current_gpa = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: true),
                    predicted_gpa = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: false),
                    total_gpa_credits = table.Column<int>(type: "int", nullable: false),
                    completed_credits = table.Column<int>(type: "int", nullable: false),
                    remaining_credits = table.Column<int>(type: "int", nullable: false),
                    known_weighted_points = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: false),
                    scenario_type = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    optimization_mode = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    minimum_grade = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: false),
                    weight_source = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    solver_status = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    estimated_effort = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: true),
                    improvement_strategy = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    improvement_credits = table.Column<int>(type: "int", nullable: false),
                    improvement_gain = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: false),
                    track = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    warnings_json = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    is_active = table.Column<bool>(type: "bit", nullable: false),
                    is_archived = table.Column<bool>(type: "bit", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_optimization_plans", x => x.id);
                    table.ForeignKey(
                        name: "fk_optimization_plans_student_id",
                        column: x => x.student_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "optimization_plan_details",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    optimization_plan_id = table.Column<long>(type: "bigint", nullable: false),
                    position = table.Column<int>(type: "int", nullable: false),
                    course_id = table.Column<int>(type: "int", nullable: true),
                    simulation_course_id = table.Column<long>(type: "bigint", nullable: true),
                    student_course_id = table.Column<long>(type: "bigint", nullable: true),
                    course_code_snapshot = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    course_name_snapshot = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    credits = table.Column<int>(type: "int", nullable: false),
                    minimum_grade = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: false),
                    original_grade_letter = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    original_grade_4 = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: true),
                    replaced_grade = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: true),
                    suggested_grade_letter = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    suggested_grade_4 = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: false),
                    affinity_score = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: true),
                    expected_grade = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: true),
                    effort_cost = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: true),
                    estimated_effort = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: true),
                    strategy_tag = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    is_locked = table.Column<bool>(type: "bit", nullable: false),
                    is_improvement = table.Column<bool>(type: "bit", nullable: false),
                    improvement_gain = table.Column<decimal>(type: "decimal(38,26)", precision: 38, scale: 26, nullable: false),
                    eligibility_status = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_optimization_plan_details", x => x.id);
                    table.ForeignKey(
                        name: "fk_optimization_plan_details_optimization_plan_id",
                        column: x => x.optimization_plan_id,
                        principalTable: "optimization_plans",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "uq_optimization_plan_details_optimization_plan_id_position",
                table: "optimization_plan_details",
                columns: new[] { "optimization_plan_id", "position" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_optimization_plans_student_id",
                table: "optimization_plans",
                column: "student_id",
                unique: true,
                filter: "[is_active] = 1");

            migrationBuilder.CreateIndex(
                name: "uq_optimization_plans_student_id_request_id",
                table: "optimization_plans",
                columns: new[] { "student_id", "request_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "optimization_plan_details");

            migrationBuilder.DropTable(
                name: "optimization_plans");
        }
    }
}
