using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using UptimeX.Infrastructure.Persistence;

#nullable disable

namespace UptimeX.Infrastructure.Persistence.Migrations
{
    [DbContext(typeof(AppDbContext))]
    [Migration("20261222200201_InitialCreate")]
    partial class InitialCreate
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder
                .HasAnnotation("ProductVersion", "10.0.16")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.Entity("UptimeX.Domain.Entities.Endpoint", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("created_at_utc");

                    b.Property<DateTimeOffset?>("DeletedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("deleted_at_utc");

                    b.PrimitiveCollection<int[]>("ExpectedStatusCodes")
                        .IsRequired()
                        .HasColumnType("integer[]")
                        .HasColumnName("expected_status_codes");

                    b.Property<Guid?>("GroupId")
                        .HasColumnType("uuid")
                        .HasColumnName("group_id");

                    b.Property<string>("HttpMethod")
                        .IsRequired()
                        .HasMaxLength(10)
                        .HasColumnType("character varying(10)")
                        .HasColumnName("http_method");

                    b.Property<int>("IntervalSeconds")
                        .HasColumnType("integer")
                        .HasColumnName("interval_seconds");

                    b.Property<bool>("IsActive")
                        .HasColumnType("boolean")
                        .HasColumnName("is_active");

                    b.Property<bool>("IsDeleted")
                        .HasColumnType("boolean")
                        .HasColumnName("is_deleted");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("name");

                    b.Property<Guid>("TenantId")
                        .HasColumnType("uuid")
                        .HasColumnName("tenant_id");

                    b.Property<int>("TimeoutSeconds")
                        .HasColumnType("integer")
                        .HasColumnName("timeout_seconds");

                    b.Property<DateTimeOffset>("UpdatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("updated_at_utc");

                    b.Property<string>("Url")
                        .IsRequired()
                        .HasMaxLength(2048)
                        .HasColumnType("character varying(2048)")
                        .HasColumnName("url");

                    b.HasKey("Id")
                        .HasName("PK_Endpoints");

                    b.HasIndex("GroupId", "TenantId");

                    b.HasIndex("TenantId", "GroupId", "IsDeleted")
                        .HasDatabaseName("IX_Endpoints_Tenant_Group_Deleted");

                    b.HasIndex("TenantId", "IsActive", "IsDeleted")
                        .HasDatabaseName("IX_Endpoints_Tenant_Active_Deleted");

                    b.HasIndex("TenantId", "IsDeleted", "Name")
                        .HasDatabaseName("IX_Endpoints_Tenant_Deleted_Name");

                    b.ToTable("endpoints", null, t =>
                        {
                            t.HasCheckConstraint("CK_Endpoints_ExpectedStatusCodes", "cardinality(expected_status_codes) BETWEEN 1 AND 500");

                            t.HasCheckConstraint("CK_Endpoints_HttpMethod", "http_method IN ('GET','POST','PUT','PATCH','DELETE','HEAD','OPTIONS')");

                            t.HasCheckConstraint("CK_Endpoints_IntervalSeconds", "interval_seconds BETWEEN 30 AND 86400");

                            t.HasCheckConstraint("CK_Endpoints_Name_Length", "char_length(trim(name)) BETWEEN 1 AND 100");

                            t.HasCheckConstraint("CK_Endpoints_SoftDelete", "is_deleted = (deleted_at_utc IS NOT NULL)");

                            t.HasCheckConstraint("CK_Endpoints_TimeoutSeconds", "timeout_seconds BETWEEN 1 AND 120 AND timeout_seconds <= interval_seconds");
                        });
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.EndpointGroup", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("created_at_utc");

                    b.Property<string>("Description")
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("description");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(80)
                        .HasColumnType("character varying(80)")
                        .HasColumnName("name");

                    b.Property<string>("NormalizedName")
                        .IsRequired()
                        .HasMaxLength(80)
                        .HasColumnType("character varying(80)")
                        .HasColumnName("normalized_name");

                    b.Property<Guid>("TenantId")
                        .HasColumnType("uuid")
                        .HasColumnName("tenant_id");

                    b.Property<DateTimeOffset>("UpdatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("updated_at_utc");

                    b.HasKey("Id")
                        .HasName("PK_EndpointGroups");

                    b.HasAlternateKey("Id", "TenantId")
                        .HasName("AK_EndpointGroups_Id_Tenant");

                    b.HasIndex("TenantId", "Name")
                        .HasDatabaseName("IX_EndpointGroups_Tenant_Name");

                    b.HasIndex("TenantId", "NormalizedName")
                        .IsUnique()
                        .HasDatabaseName("UX_EndpointGroups_Tenant_NormalizedName");

                    b.ToTable("endpoint_groups", null, t =>
                        {
                            t.HasCheckConstraint("CK_EndpointGroups_Description_Length", "description IS NULL OR char_length(description) <= 255");

                            t.HasCheckConstraint("CK_EndpointGroups_Name_Length", "char_length(trim(name)) BETWEEN 1 AND 80");
                        });
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.Endpoint", b =>
                {
                    b.HasOne("UptimeX.Domain.Entities.EndpointGroup", "Group")
                        .WithMany()
                        .HasForeignKey("GroupId", "TenantId")
                        .HasPrincipalKey("Id", "TenantId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .HasConstraintName("FK_Endpoints_EndpointGroups");

                    b.Navigation("Group");
                });
#pragma warning restore 612, 618
        }
    }
}
