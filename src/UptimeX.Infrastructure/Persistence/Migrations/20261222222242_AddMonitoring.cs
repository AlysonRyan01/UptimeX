using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UptimeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMonitoring : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "check_results",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    endpoint_id = table.Column<Guid>(type: "uuid", nullable: false),
                    origin = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                    is_success = table.Column<bool>(type: "boolean", nullable: false),
                    status_code = table.Column<int>(type: "integer", nullable: true),
                    response_time_ms = table.Column<int>(type: "integer", nullable: true),
                    failure_category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    failure_message = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckResults", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "endpoint_health",
                columns: table => new
                {
                    endpoint_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    consecutive_failures = table.Column<int>(type: "integer", nullable: false),
                    last_check_started_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    last_check_succeeded = table.Column<bool>(type: "boolean", nullable: true),
                    last_status_code = table.Column<int>(type: "integer", nullable: true),
                    last_response_time_ms = table.Column<int>(type: "integer", nullable: true),
                    last_failure_message = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    last_state_changed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    last_scheduled_started_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    lease_until_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    lease_token = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EndpointHealth", x => x.endpoint_id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_check_results_endpoint_started",
                table: "check_results",
                columns: new[] { "endpoint_id", "started_at_utc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_check_results_endpoint_success_started",
                table: "check_results",
                columns: new[] { "endpoint_id", "is_success", "started_at_utc" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_check_results_started",
                table: "check_results",
                column: "started_at_utc");

            migrationBuilder.CreateIndex(
                name: "IX_endpoint_health_tenant",
                table: "endpoint_health",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "check_results");

            migrationBuilder.DropTable(
                name: "endpoint_health");
        }
    }
}
