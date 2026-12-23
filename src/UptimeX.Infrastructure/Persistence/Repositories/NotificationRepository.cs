using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Infrastructure.Persistence.Repositories;

public sealed class NotificationRepository(AppDbContext dbContext) : INotificationRepository
{
    public void Add(Notification notification) => dbContext.Notifications.Add(notification);

    public Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        dbContext.Notifications.FirstOrDefaultAsync(notification => notification.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetEligibleRecipientIdsAsync(
        Guid tenantId,
        Guid endpointId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .AsNoTracking()
            .Where(user => user.OrganizationId == tenantId && user.IsActive)
            .Where(user => !dbContext.NotificationPreferences.Any(
                preference => preference.UserId == user.Id && !preference.IncidentAlertsEnabled))
            .Where(user => !dbContext.MutedEndpoints.Any(
                muted => muted.UserId == user.Id && muted.EndpointId == endpointId))
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetSentOpenRecipientIdsAsync(
        Guid tenantId,
        Guid incidentId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Notifications
            .AsNoTracking()
            .Where(notification => notification.TenantId == tenantId
                && notification.IncidentId == incidentId
                && notification.Kind == NotificationKind.Open
                && notification.Status == NotificationStatus.Sent)
            .Select(notification => notification.UserId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Guid>> ClaimPublishableAsync(
        DateTimeOffset now,
        DateTimeOffset republishBefore,
        int limit,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE notifications SET published_at_utc = @now
            WHERE id IN (
                SELECT id FROM notifications
                WHERE status = 'Pending'
                  AND next_attempt_at_utc <= @now
                  AND (published_at_utc IS NULL OR published_at_utc < @before)
                ORDER BY created_at_utc
                LIMIT @limit
                FOR UPDATE SKIP LOCKED)
            RETURNING id
            """;

        var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
        await dbContext.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.Add(new NpgsqlParameter("now", NpgsqlDbType.TimestampTz) { Value = now.UtcDateTime });
            command.Parameters.Add(new NpgsqlParameter("before", NpgsqlDbType.TimestampTz) { Value = republishBefore.UtcDateTime });
            command.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = limit });

            var ids = new List<Guid>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                ids.Add(reader.GetGuid(0));
            }

            return ids;
        }
        finally
        {
            await dbContext.Database.CloseConnectionAsync();
        }
    }

    public async Task ReleaseClaimAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return;
        }

        var array = ids.ToArray();
        await dbContext.Notifications
            .Where(notification => array.Contains(notification.Id) && notification.Status == NotificationStatus.Pending)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(notification => notification.PublishedAtUtc, (DateTimeOffset?)null),
                cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationView>> ListByIncidentAsync(
        Guid tenantId,
        Guid incidentId,
        CancellationToken cancellationToken = default)
    {
        var rows = await (
            from notification in dbContext.Notifications.AsNoTracking()
            join user in dbContext.Users.AsNoTracking() on notification.UserId equals user.Id into users
            from user in users.DefaultIfEmpty()
            where notification.TenantId == tenantId && notification.IncidentId == incidentId
            orderby notification.CreatedAtUtc, notification.Kind
            select new { notification, Name = user == null ? null : user.Name })
            .ToListAsync(cancellationToken);

        return rows.Select(row => new NotificationView(row.notification, row.Name ?? "Usuário removido")).ToList();
    }
}
