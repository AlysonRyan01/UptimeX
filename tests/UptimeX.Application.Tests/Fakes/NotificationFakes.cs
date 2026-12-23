using UptimeX.Application.Abstractions;
using UptimeX.Domain.Entities;
using UptimeX.Domain.Enums;
using UptimeX.Domain.Repositories;

namespace UptimeX.Application.Tests.Fakes;

public sealed class InMemoryNotificationPreferenceRepository : INotificationPreferenceRepository
{
    public List<NotificationPreference> Preferences { get; } = [];

    public List<MutedEndpoint> Muted { get; } = [];

    public Task<NotificationPreference?> GetAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Preferences.FirstOrDefault(item => item.TenantId == tenantId && item.UserId == userId));

    public void AddPreference(NotificationPreference preference) => Preferences.Add(preference);

    public Task<IReadOnlyList<Guid>> GetMutedEndpointIdsAsync(Guid tenantId, Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(
            Muted.Where(item => item.TenantId == tenantId && item.UserId == userId).Select(item => item.EndpointId).ToList());

    public Task<MutedEndpoint?> GetMutedAsync(Guid tenantId, Guid userId, Guid endpointId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Muted.FirstOrDefault(item =>
            item.TenantId == tenantId && item.UserId == userId && item.EndpointId == endpointId));

    public void AddMuted(MutedEndpoint muted) => Muted.Add(muted);

    public void RemoveMuted(MutedEndpoint muted) => Muted.Remove(muted);
}

public sealed class InMemoryNotificationRepository(
    InMemoryUserRepository users,
    InMemoryNotificationPreferenceRepository preferences) : INotificationRepository
{
    public List<Notification> All { get; } = [];

    /// <summary>Simula o índice único (incidente, usuário, tipo).</summary>
    public void Add(Notification notification)
    {
        if (All.Any(item => item.IncidentId == notification.IncidentId
                && item.UserId == notification.UserId
                && item.Kind == notification.Kind))
        {
            throw new UniqueConstraintViolationException("UX_notifications_incident_user_kind");
        }

        All.Add(notification);
    }

    public Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(All.FirstOrDefault(item => item.Id == id));

    public Task<IReadOnlyList<Guid>> GetEligibleRecipientIdsAsync(Guid tenantId, Guid endpointId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Guid> ids = users.Users
            .Where(user => user.OrganizationId == tenantId && user.IsActive)
            .Where(user => !preferences.Preferences.Any(item => item.UserId == user.Id && !item.IncidentAlertsEnabled))
            .Where(user => !preferences.Muted.Any(item => item.UserId == user.Id && item.EndpointId == endpointId))
            .Select(user => user.Id)
            .ToList();
        return Task.FromResult(ids);
    }

    public Task<IReadOnlyList<Guid>> GetSentOpenRecipientIdsAsync(Guid tenantId, Guid incidentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<Guid>>(All
            .Where(item => item.TenantId == tenantId
                && item.IncidentId == incidentId
                && item.Kind == NotificationKind.Open
                && item.Status == NotificationStatus.Sent)
            .Select(item => item.UserId)
            .ToList());

    public Task<IReadOnlyList<Guid>> ClaimPublishableAsync(
        DateTimeOffset now,
        DateTimeOffset republishBefore,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var claimed = All
            .Where(item => item.IsPending
                && item.NextAttemptAtUtc <= now
                && (!PublishedAt.TryGetValue(item.Id, out var publishedAt) || publishedAt < republishBefore))
            .OrderBy(item => item.CreatedAtUtc)
            .Take(limit)
            .ToList();
        foreach (var item in claimed)
        {
            PublishedAt[item.Id] = now;
        }

        return Task.FromResult<IReadOnlyList<Guid>>(claimed.Select(item => item.Id).ToList());
    }

    /// <summary>Marcas de publicação do fake (a entidade só zera a marca em nova tentativa).</summary>
    public Dictionary<Guid, DateTimeOffset> PublishedAt { get; } = [];

    public Task ReleaseClaimAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        foreach (var id in ids)
        {
            PublishedAt.Remove(id);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<NotificationView>> ListByIncidentAsync(Guid tenantId, Guid incidentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<NotificationView>>(All
            .Where(item => item.TenantId == tenantId && item.IncidentId == incidentId)
            .OrderBy(item => item.CreatedAtUtc)
            .Select(item => new NotificationView(
                item,
                users.Users.FirstOrDefault(user => user.Id == item.UserId)?.Name ?? "Usuário removido"))
            .ToList());
}

public sealed class FakeNotificationQueue : INotificationQueue
{
    public List<Guid> Published { get; } = [];

    public Exception? ThrowOnPublish { get; set; }

    public Task PublishAsync(Guid notificationId, CancellationToken cancellationToken = default)
    {
        if (ThrowOnPublish is not null)
        {
            throw ThrowOnPublish;
        }

        Published.Add(notificationId);
        return Task.CompletedTask;
    }
}

public sealed class FakeWhatsAppSender : IWhatsAppSender
{
    public bool IsEnabled { get; set; } = true;

    public List<(string Number, string Text)> Sent { get; } = [];

    /// <summary>Resultados em ordem; quando acabam, devolve <see cref="Default"/>.</summary>
    public Queue<WhatsAppSendResult> Script { get; } = new();

    public WhatsAppSendResult Default { get; set; } = WhatsAppSendResult.Sent;

    public Task<WhatsAppSendResult> SendAsync(string number, string text, CancellationToken cancellationToken = default)
    {
        var result = Script.Count > 0 ? Script.Dequeue() : Default;
        if (result == WhatsAppSendResult.Sent)
        {
            Sent.Add((number, text));
        }

        return Task.FromResult(result);
    }
}
