using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace UptimeX.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "endpoint_groups",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    normalized_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    description = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EndpointGroups", x => x.id);
                    table.UniqueConstraint("AK_EndpointGroups_Id_Tenant", x => new { x.id, x.tenant_id });
                    table.CheckConstraint("CK_EndpointGroups_Description_Length", "description IS NULL OR char_length(description) <= 255");
                    table.CheckConstraint("CK_EndpointGroups_Name_Length", "char_length(trim(name)) BETWEEN 1 AND 80");
                });

            migrationBuilder.CreateTable(
                name: "endpoints",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    group_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    http_method = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    interval_seconds = table.Column<int>(type: "integer", nullable: false),
                    timeout_seconds = table.Column<int>(type: "integer", nullable: false),
                    expected_status_codes = table.Column<int[]>(type: "integer[]", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Endpoints", x => x.id);
                    table.CheckConstraint("CK_Endpoints_ExpectedStatusCodes", "cardinality(expected_status_codes) BETWEEN 1 AND 500");
                    table.CheckConstraint("CK_Endpoints_HttpMethod", "http_method IN ('GET','POST','PUT','PATCH','DELETE','HEAD','OPTIONS')");
                    table.CheckConstraint("CK_Endpoints_IntervalSeconds", "interval_seconds BETWEEN 30 AND 86400");
                    table.CheckConstraint("CK_Endpoints_Name_Length", "char_length(trim(name)) BETWEEN 1 AND 100");
                    table.CheckConstraint("CK_Endpoints_SoftDelete", "is_deleted = (deleted_at_utc IS NOT NULL)");
                    table.CheckConstraint("CK_Endpoints_TimeoutSeconds", "timeout_seconds BETWEEN 1 AND 120 AND timeout_seconds <= interval_seconds");
                    table.ForeignKey(
                        name: "FK_Endpoints_EndpointGroups",
                        columns: x => new { x.group_id, x.tenant_id },
                        principalTable: "endpoint_groups",
                        principalColumns: new[] { "id", "tenant_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EndpointGroups_Tenant_Name",
                table: "endpoint_groups",
                columns: new[] { "tenant_id", "name" });

            migrationBuilder.CreateIndex(
                name: "UX_EndpointGroups_Tenant_NormalizedName",
                table: "endpoint_groups",
                columns: new[] { "tenant_id", "normalized_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_endpoints_group_id_tenant_id",
                table: "endpoints",
                columns: new[] { "group_id", "tenant_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Endpoints_Tenant_Active_Deleted",
                table: "endpoints",
                columns: new[] { "tenant_id", "is_active", "is_deleted" });

            migrationBuilder.CreateIndex(
                name: "IX_Endpoints_Tenant_Deleted_Name",
                table: "endpoints",
                columns: new[] { "tenant_id", "is_deleted", "name" });

            migrationBuilder.CreateIndex(
                name: "IX_Endpoints_Tenant_Group_Deleted",
                table: "endpoints",
                columns: new[] { "tenant_id", "group_id", "is_deleted" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "endpoints");

            migrationBuilder.DropTable(
                name: "endpoint_groups");
        }
    }
}
