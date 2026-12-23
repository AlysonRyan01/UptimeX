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
    [Migration("20261223194111_AddDashboardIndex")]
    partial class AddDashboardIndex
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder
                .HasAnnotation("ProductVersion", "10.0.16")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.Entity("UptimeX.Domain.Entities.CheckResult", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<int>("DurationMs")
                        .HasColumnType("integer")
                        .HasColumnName("duration_ms");

                    b.Property<Guid>("EndpointId")
                        .HasColumnType("uuid")
                        .HasColumnName("endpoint_id");

                    b.Property<string>("FailureCategory")
                        .HasMaxLength(40)
                        .HasColumnType("character varying(40)")
                        .HasColumnName("failure_category");

                    b.Property<string>("FailureMessage")
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)")
                        .HasColumnName("failure_message");

                    b.Property<bool>("IsSuccess")
                        .HasColumnType("boolean")
                        .HasColumnName("is_success");

                    b.Property<string>("Origin")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("origin");

                    b.Property<int?>("ResponseTimeMs")
                        .HasColumnType("integer")
                        .HasColumnName("response_time_ms");

                    b.Property<DateTimeOffset>("StartedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("started_at_utc");

                    b.Property<int?>("StatusCode")
                        .HasColumnType("integer")
                        .HasColumnName("status_code");

                    b.Property<Guid>("TenantId")
                        .HasColumnType("uuid")
                        .HasColumnName("tenant_id");

                    b.HasKey("Id")
                        .HasName("PK_CheckResults");

                    b.HasIndex("StartedAtUtc")
                        .HasDatabaseName("IX_check_results_started");

                    b.HasIndex("EndpointId", "StartedAtUtc")
                        .IsDescending(false, true)
                        .HasDatabaseName("IX_check_results_endpoint_started");

                    b.HasIndex("TenantId", "StartedAtUtc")
                        .IsDescending(false, true)
                        .HasDatabaseName("IX_check_results_tenant_started");

                    NpgsqlIndexBuilderExtensions.IncludeProperties(b.HasIndex("TenantId", "StartedAtUtc"), new[] { "EndpointId", "ResponseTimeMs" });

                    b.HasIndex("EndpointId", "IsSuccess", "StartedAtUtc")
                        .IsDescending(false, false, true)
                        .HasDatabaseName("IX_check_results_endpoint_success_started");

                    b.ToTable("check_results", (string)null);
                });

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

            modelBuilder.Entity("UptimeX.Domain.Entities.EndpointHealth", b =>
                {
                    b.Property<Guid>("EndpointId")
                        .HasColumnType("uuid")
                        .HasColumnName("endpoint_id");

                    b.Property<int>("ConsecutiveFailures")
                        .HasColumnType("integer")
                        .HasColumnName("consecutive_failures");

                    b.Property<DateTimeOffset?>("FailureStreakStartedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("failure_streak_started_at_utc");

                    b.Property<DateTimeOffset?>("LastCheckStartedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("last_check_started_at_utc");

                    b.Property<bool?>("LastCheckSucceeded")
                        .HasColumnType("boolean")
                        .HasColumnName("last_check_succeeded");

                    b.Property<string>("LastFailureMessage")
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)")
                        .HasColumnName("last_failure_message");

                    b.Property<int?>("LastResponseTimeMs")
                        .HasColumnType("integer")
                        .HasColumnName("last_response_time_ms");

                    b.Property<DateTimeOffset?>("LastScheduledStartedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("last_scheduled_started_at_utc");

                    b.Property<DateTimeOffset?>("LastStateChangedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("last_state_changed_at_utc");

                    b.Property<int?>("LastStatusCode")
                        .HasColumnType("integer")
                        .HasColumnName("last_status_code");

                    b.Property<Guid?>("LeaseToken")
                        .HasColumnType("uuid")
                        .HasColumnName("lease_token");

                    b.Property<DateTimeOffset?>("LeaseUntilUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("lease_until_utc");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("state");

                    b.Property<Guid>("TenantId")
                        .HasColumnType("uuid")
                        .HasColumnName("tenant_id");

                    b.HasKey("EndpointId")
                        .HasName("PK_EndpointHealth");

                    b.HasIndex("TenantId")
                        .HasDatabaseName("IX_endpoint_health_tenant");

                    b.ToTable("endpoint_health", (string)null);
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.EndpointPause", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("EndedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("ended_at_utc");

                    b.Property<Guid>("EndpointId")
                        .HasColumnType("uuid")
                        .HasColumnName("endpoint_id");

                    b.Property<DateTimeOffset>("StartedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("started_at_utc");

                    b.Property<Guid>("TenantId")
                        .HasColumnType("uuid")
                        .HasColumnName("tenant_id");

                    b.HasKey("Id")
                        .HasName("PK_EndpointPauses");

                    b.HasIndex("EndpointId")
                        .IsUnique()
                        .HasDatabaseName("UX_endpoint_pauses_open")
                        .HasFilter("ended_at_utc IS NULL");

                    b.HasIndex("TenantId", "EndpointId", "StartedAtUtc")
                        .HasDatabaseName("IX_endpoint_pauses_tenant_endpoint_started");

                    b.ToTable("endpoint_pauses", null, t =>
                        {
                            t.HasCheckConstraint("CK_endpoint_pauses_end_after_start", "ended_at_utc IS NULL OR ended_at_utc >= started_at_utc");
                        });
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.Incident", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("created_at_utc");

                    b.Property<string>("Description")
                        .HasMaxLength(1000)
                        .HasColumnType("character varying(1000)")
                        .HasColumnName("description");

                    b.Property<DateTimeOffset?>("EndedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("ended_at_utc");

                    b.Property<Guid>("EndpointId")
                        .HasColumnType("uuid")
                        .HasColumnName("endpoint_id");

                    b.Property<string>("FailureMessage")
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)")
                        .HasColumnName("failure_message");

                    b.Property<Guid?>("ResolvedByUserId")
                        .HasColumnType("uuid")
                        .HasColumnName("resolved_by_user_id");

                    b.Property<DateTimeOffset>("StartedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("started_at_utc");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(30)
                        .HasColumnType("character varying(30)")
                        .HasColumnName("status");

                    b.Property<Guid>("TenantId")
                        .HasColumnType("uuid")
                        .HasColumnName("tenant_id");

                    b.HasKey("Id")
                        .HasName("PK_Incidents");

                    b.HasIndex("EndpointId")
                        .IsUnique()
                        .HasDatabaseName("UX_incidents_open_endpoint")
                        .HasFilter("status = 'Open'");

                    b.HasIndex("TenantId", "StartedAtUtc")
                        .IsDescending(false, true)
                        .HasDatabaseName("IX_incidents_tenant_open")
                        .HasFilter("status = 'Open'");

                    b.HasIndex("TenantId", "EndpointId", "StartedAtUtc")
                        .IsDescending(false, false, true)
                        .HasDatabaseName("IX_incidents_tenant_endpoint_started");

                    b.HasIndex("TenantId", "StartedAtUtc", "Id")
                        .IsDescending(false, true, true)
                        .HasDatabaseName("IX_incidents_tenant_started");

                    b.ToTable("incidents", null, t =>
                        {
                            t.HasCheckConstraint("CK_incidents_closed_has_end", "(status = 'Open') = (ended_at_utc IS NULL)");
                        });
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.MutedEndpoint", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.Property<Guid>("EndpointId")
                        .HasColumnType("uuid")
                        .HasColumnName("endpoint_id");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("created_at_utc");

                    b.Property<Guid>("TenantId")
                        .HasColumnType("uuid")
                        .HasColumnName("tenant_id");

                    b.HasKey("UserId", "EndpointId")
                        .HasName("PK_NotificationMutedEndpoints");

                    b.ToTable("notification_muted_endpoints", (string)null);
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.Notification", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<int>("Attempts")
                        .IsConcurrencyToken()
                        .HasColumnType("integer")
                        .HasColumnName("attempts");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("created_at_utc");

                    b.Property<string>("FailureReason")
                        .HasMaxLength(40)
                        .HasColumnType("character varying(40)")
                        .HasColumnName("failure_reason");

                    b.Property<Guid>("IncidentId")
                        .HasColumnType("uuid")
                        .HasColumnName("incident_id");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("kind");

                    b.Property<DateTimeOffset>("NextAttemptAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("next_attempt_at_utc");

                    b.Property<DateTimeOffset?>("PublishedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("published_at_utc");

                    b.Property<DateTimeOffset?>("SentAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("sent_at_utc");

                    b.Property<string>("Status")
                        .IsConcurrencyToken()
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("status");

                    b.Property<Guid>("TenantId")
                        .HasColumnType("uuid")
                        .HasColumnName("tenant_id");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("PK_Notifications");

                    b.HasIndex("NextAttemptAtUtc")
                        .HasDatabaseName("IX_notifications_pending_next_attempt")
                        .HasFilter("status = 'Pending'");

                    b.HasIndex("TenantId", "IncidentId")
                        .HasDatabaseName("IX_notifications_tenant_incident");

                    b.HasIndex("IncidentId", "UserId", "Kind")
                        .IsUnique()
                        .HasDatabaseName("UX_notifications_incident_user_kind");

                    b.ToTable("notifications", (string)null);
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.NotificationPreference", b =>
                {
                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.Property<bool>("IncidentAlertsEnabled")
                        .HasColumnType("boolean")
                        .HasColumnName("incident_alerts_enabled");

                    b.Property<Guid>("TenantId")
                        .HasColumnType("uuid")
                        .HasColumnName("tenant_id");

                    b.Property<DateTimeOffset>("UpdatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("updated_at_utc");

                    b.HasKey("UserId")
                        .HasName("PK_NotificationPreferences");

                    b.ToTable("notification_preferences", (string)null);
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.Organization", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("created_at_utc");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("name");

                    b.Property<DateTimeOffset>("UpdatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("updated_at_utc");

                    b.HasKey("Id")
                        .HasName("PK_Organizations");

                    b.ToTable("organizations", null, t =>
                        {
                            t.HasCheckConstraint("CK_Organizations_Name_Length", "char_length(trim(name)) BETWEEN 1 AND 100");
                        });
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.PasswordResetToken", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset?>("ConsumedAtUtc")
                        .IsConcurrencyToken()
                        .HasColumnType("timestamptz")
                        .HasColumnName("consumed_at_utc");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("created_at_utc");

                    b.Property<DateTimeOffset>("ExpiresAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("expires_at_utc");

                    b.Property<DateTimeOffset?>("InvalidatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("invalidated_at_utc");

                    b.Property<string>("TokenHash")
                        .IsRequired()
                        .HasColumnType("char(64)")
                        .HasColumnName("token_hash");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("PK_PasswordResetTokens");

                    b.HasIndex("TokenHash")
                        .IsUnique()
                        .HasDatabaseName("UX_PasswordResetTokens_TokenHash");

                    b.HasIndex("UserId")
                        .HasDatabaseName("IX_PasswordResetTokens_UserId");

                    b.ToTable("password_reset_tokens", (string)null);
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.RefreshToken", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("created_at_utc");

                    b.Property<DateTimeOffset>("ExpiresAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("expires_at_utc");

                    b.Property<Guid>("SessionId")
                        .HasColumnType("uuid")
                        .HasColumnName("session_id");

                    b.Property<string>("TokenHash")
                        .IsRequired()
                        .HasColumnType("char(64)")
                        .HasColumnName("token_hash");

                    b.Property<DateTimeOffset?>("UsedAtUtc")
                        .IsConcurrencyToken()
                        .HasColumnType("timestamptz")
                        .HasColumnName("used_at_utc");

                    b.HasKey("Id")
                        .HasName("PK_RefreshTokens");

                    b.HasIndex("SessionId")
                        .HasDatabaseName("IX_RefreshTokens_SessionId");

                    b.HasIndex("TokenHash")
                        .IsUnique()
                        .HasDatabaseName("UX_RefreshTokens_TokenHash");

                    b.ToTable("refresh_tokens", (string)null);
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.Session", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("created_at_utc");

                    b.Property<DateTimeOffset>("ExpiresAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("expires_at_utc");

                    b.Property<DateTimeOffset?>("RevokedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("revoked_at_utc");

                    b.Property<Guid>("UserId")
                        .HasColumnType("uuid")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("PK_Sessions");

                    b.HasIndex("UserId")
                        .HasDatabaseName("IX_Sessions_UserId");

                    b.ToTable("sessions", (string)null);
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.User", b =>
                {
                    b.Property<Guid>("Id")
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("created_at_utc");

                    b.Property<string>("Email")
                        .IsRequired()
                        .HasMaxLength(254)
                        .HasColumnType("character varying(254)")
                        .HasColumnName("email");

                    b.Property<int>("FailedLoginCount")
                        .HasColumnType("integer")
                        .HasColumnName("failed_login_count");

                    b.Property<bool>("IsActive")
                        .HasColumnType("boolean")
                        .HasColumnName("is_active");

                    b.Property<DateTimeOffset?>("LockoutEndUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("lockout_end_utc");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("name");

                    b.Property<string>("NormalizedEmail")
                        .IsRequired()
                        .HasMaxLength(254)
                        .HasColumnType("character varying(254)")
                        .HasColumnName("normalized_email");

                    b.Property<Guid>("OrganizationId")
                        .HasColumnType("uuid")
                        .HasColumnName("organization_id");

                    b.Property<string>("PasswordHash")
                        .IsRequired()
                        .HasMaxLength(256)
                        .HasColumnType("character varying(256)")
                        .HasColumnName("password_hash");

                    b.Property<DateTimeOffset>("UpdatedAtUtc")
                        .HasColumnType("timestamptz")
                        .HasColumnName("updated_at_utc");

                    b.Property<string>("WhatsAppNumber")
                        .IsRequired()
                        .HasMaxLength(15)
                        .HasColumnType("character varying(15)")
                        .HasColumnName("whatsapp_number");

                    b.HasKey("Id")
                        .HasName("PK_Users");

                    b.HasIndex("NormalizedEmail")
                        .IsUnique()
                        .HasDatabaseName("UX_Users_NormalizedEmail");

                    b.HasIndex("OrganizationId")
                        .HasDatabaseName("IX_Users_OrganizationId");

                    b.ToTable("users", null, t =>
                        {
                            t.HasCheckConstraint("CK_Users_Name_Length", "char_length(trim(name)) BETWEEN 1 AND 100");

                            t.HasCheckConstraint("CK_Users_WhatsAppNumber_Format", "whatsapp_number ~ '^[0-9]{8,15}$'");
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

            modelBuilder.Entity("UptimeX.Domain.Entities.PasswordResetToken", b =>
                {
                    b.HasOne("UptimeX.Domain.Entities.User", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("FK_PasswordResetTokens_Users");
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.RefreshToken", b =>
                {
                    b.HasOne("UptimeX.Domain.Entities.Session", null)
                        .WithMany("RefreshTokens")
                        .HasForeignKey("SessionId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("FK_RefreshTokens_Sessions");
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.Session", b =>
                {
                    b.HasOne("UptimeX.Domain.Entities.User", null)
                        .WithMany()
                        .HasForeignKey("UserId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("FK_Sessions_Users");
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.User", b =>
                {
                    b.HasOne("UptimeX.Domain.Entities.Organization", null)
                        .WithMany()
                        .HasForeignKey("OrganizationId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("FK_Users_Organizations");
                });

            modelBuilder.Entity("UptimeX.Domain.Entities.Session", b =>
                {
                    b.Navigation("RefreshTokens");
                });
#pragma warning restore 612, 618
        }
    }
}
