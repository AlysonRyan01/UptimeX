namespace UptimeX.Application.Abstractions;

public interface IDashboardNotifier
{
    void Changed(Guid tenantId);
}
