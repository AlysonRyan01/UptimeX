using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UptimeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDashboardIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_check_results_tenant_started",
                table: "check_results",
                columns: new[] { "tenant_id", "started_at_utc" },
                descending: new[] { false, true })
                .Annotation("Npgsql:IndexInclude", new[] { "endpoint_id", "response_time_ms" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_check_results_tenant_started",
                table: "check_results");
        }
    }
}
