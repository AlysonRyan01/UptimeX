using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using UptimeX.Api.IntegrationTests.Infrastructure;
using UptimeX.Infrastructure;
using System.Net;
using UptimeX.Infrastructure.Monitoring;

namespace UptimeX.Api.IntegrationTests.Monitoring;

public sealed class DestinationGuardTests
{
    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("127.255.255.254", true)]
    [InlineData("10.1.2.3", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("172.31.255.255", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("192.168.1.1", true)]
    [InlineData("100.64.0.1", true)]
    [InlineData("100.127.255.255", true)]
    [InlineData("100.128.0.1", false)]
    [InlineData("169.254.169.254", true)]
    [InlineData("0.0.0.0", true)]
    [InlineData("255.255.255.255", true)]
    [InlineData("224.0.0.1", true)]
    [InlineData("192.0.0.5", true)]
    [InlineData("198.18.0.1", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData("93.184.216.34", false)]
    [InlineData("::1", true)]
    [InlineData("::", true)]
    [InlineData("fe80::1", true)]
    [InlineData("fc00::1", true)]
    [InlineData("fd12:3456::1", true)]
    [InlineData("ff02::1", true)]
    [InlineData("::ffff:127.0.0.1", true)]
    [InlineData("::ffff:10.0.0.1", true)]
    [InlineData("::ffff:8.8.8.8", false)]
    [InlineData("64:ff9b::7f00:1", true)]
    [InlineData("2001:4860:4860::8888", false)]
    public void IsBlocked_ClassifiesAddresses(string address, bool expected) =>
        Assert.Equal(expected, DestinationGuard.IsBlocked(IPAddress.Parse(address)));
}

[Collection("api")]
public sealed class SsrfProtectionTests(DatabaseFixture fixture)
{
    private static readonly Dictionary<string, string?> ProtectionOn = new()
    {
        ["Monitoring:AllowPrivateDestinations"] = "false"
    };

    [Theory]
    [InlineData("http://127.0.0.1:{port}/status/200")]
    [InlineData("http://localhost:{port}/status/200")]
    [InlineData("http://[::1]:{port}/status/200")]
    [InlineData("http://169.254.169.254/latest/meta-data")]
    [InlineData("http://10.0.0.1/")]
    [InlineData("http://[::ffff:127.0.0.1]:{port}/status/200")]
    public async Task BlockedDestinations_FailWithoutAnyConnection(string template)
    {
        await using var host = await MonitoringTestHost.CreateAsync(fixture, ProtectionOn);
        var client = host.ClientFor(Guid.NewGuid());
        var id = await host.CreateEndpointAsync(client, template.Replace("{port}", host.Target.Port.ToString()));

        await host.RunCycleAsync();

        using var history = await host.GetChecksAsync(client, id);
        var item = history.RootElement.GetProperty("items")[0];
        Assert.False(item.GetProperty("isSuccess").GetBoolean());
        Assert.Equal("BlockedDestination", item.GetProperty("failureCategory").GetString());
        Assert.Equal("destino não permitido", item.GetProperty("failureMessage").GetString());
        Assert.Equal(0, host.Target.Hits);
    }

    [Fact]
    public void AllowPrivateDestinations_OutsideDevelopment_FailsStartup()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Monitoring:AllowPrivateDestinations"] = "true" })
            .Build();
        var environment = new FakeEnvironment("Production");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddMonitoring(configuration, environment));

        Assert.Contains("AllowPrivateDestinations", exception.Message);
    }

    [Fact]
    public void OutOfRangeOptions_FailStartup()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Monitoring:FailureThreshold"] = "99" })
            .Build();

        Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddMonitoring(configuration, new FakeEnvironment("Development")));
    }

    private sealed class FakeEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;

        public string ApplicationName { get; set; } = "Tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
