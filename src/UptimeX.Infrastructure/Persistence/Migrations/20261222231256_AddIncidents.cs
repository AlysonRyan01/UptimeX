using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UptimeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddIncidents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "failure_streak_started_at_utc",
                table: "endpoint_health",
                type: "timestamptz",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "endpoint_pauses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    endpoint_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ended_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EndpointPauses", x => x.id);
                    table.CheckConstraint("CK_endpoint_pauses_end_after_start", "ended_at_utc IS NULL OR ended_at_utc >= started_at_utc");
                });

            migrationBuilder.CreateTable(
                name: "incidents",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    endpoint_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    ended_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    failure_message = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    resolved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Incidents", x => x.id);
                    table.CheckConstraint("CK_incidents_closed_has_end", "(status = 'Open') = (ended_at_utc IS NULL)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_endpoint_pauses_tenant_endpoint_started",
                table: "endpoint_pauses",
                columns: new[] { "tenant_id", "endpoint_id", "started_at_utc" });

            migrationBuilder.CreateIndex(
                name: "UX_endpoint_pauses_open",
                table: "endpoint_pauses",
                column: "endpoint_id",
                unique: true,
                filter: "ended_at_utc IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_incidents_tenant_endpoint_started",
                table: "incidents",
                columns: new[] { "tenant_id", "endpoint_id", "started_at_utc" },
                descending: new[] { false, false, true });

            migrationBuilder.CreateIndex(
                name: "IX_incidents_tenant_open",
                table: "incidents",
                columns: new[] { "tenant_id", "started_at_utc" },
                descending: new[] { false, true },
                filter: "status = 'Open'");

            migrationBuilder.CreateIndex(
                name: "IX_incidents_tenant_started",
                table: "incidents",
                columns: new[] { "tenant_id", "started_at_utc", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "UX_incidents_open_endpoint",
                table: "incidents",
                column: "endpoint_id",
                unique: true,
                filter: "status = 'Open'");

            // Backfill (R8): pausas dos endpoints já desativados, início da sequência de falhas e um incidente
            // aberto por endpoint já Offline, para o invariante "Offline tem incidente aberto" valer desde o início.
            migrationBuilder.Sql(@"
                INSERT INTO endpoint_pauses (id, tenant_id, endpoint_id, started_at_utc, ended_at_utc)
                SELECT gen_random_uuid(), e.tenant_id, e.id, e.updated_at_utc, NULL
                FROM endpoints e
                WHERE e.is_active = false AND e.is_deleted = false;

                UPDATE endpoint_health
                SET failure_streak_started_at_utc = last_check_started_at_utc
                WHERE consecutive_failures > 0;

                INSERT INTO incidents (id, tenant_id, endpoint_id, status, started_at_utc, ended_at_utc,
                                       failure_message, description, resolved_by_user_id, created_at_utc)
                SELECT gen_random_uuid(), h.tenant_id, h.endpoint_id, 'Open',
                       COALESCE(h.failure_streak_started_at_utc, h.last_state_changed_at_utc, h.last_check_started_at_utc, now()),
                       NULL, h.last_failure_message, NULL, NULL, now()
                FROM endpoint_health h
                JOIN endpoints e ON e.id = h.endpoint_id
                WHERE h.state = 'Offline' AND e.is_deleted = false;
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "endpoint_pauses");

            migrationBuilder.DropTable(
                name: "incidents");

            migrationBuilder.DropColumn(
                name: "failure_streak_started_at_utc",
                table: "endpoint_health");
        }
    }
}
