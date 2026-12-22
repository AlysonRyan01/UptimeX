using Microsoft.EntityFrameworkCore;
using UptimeX.Domain.Entities;

namespace UptimeX.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Endpoint> Endpoints => Set<Endpoint>();

    public DbSet<EndpointGroup> EndpointGroups => Set<EndpointGroup>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
