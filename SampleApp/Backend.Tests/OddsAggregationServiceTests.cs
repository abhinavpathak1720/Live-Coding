using BackEnd.Hubs;
using BackEnd.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Backend.Tests;

public class OddsAggregationServiceTests
{
    [Fact]
    public async Task StoresOnlyTheHighestOddsPerMatchAndMarket()
    {
        var service = new OddsAggregationService(
            new FakeHubContext(),
            Options.Create(new OddsAggregationOptions { RateLimitPerSecond = 20 }),
            NullLogger<OddsAggregationService>.Instance);

        await service.StartAsync(CancellationToken.None);

        service.ReceiveUpdate(new OddsUpdate("match-1", "ProviderA", "Moneyline", 1.90m, DateTime.UtcNow));
        service.ReceiveUpdate(new OddsUpdate("match-1", "ProviderB", "Moneyline", 1.80m, DateTime.UtcNow));
        service.ReceiveUpdate(new OddsUpdate("match-1", "ProviderC", "Moneyline", 2.10m, DateTime.UtcNow));

        await WaitForAsync(() => service.GetAllBestOdds().Count == 1, TimeSpan.FromSeconds(3));

        var snapshot = service.GetBestOddsForMatch("match-1").Single();
        Assert.Equal("Moneyline", snapshot.MarketType);
        Assert.Equal(2.10m, snapshot.Odds);
        Assert.Equal("ProviderC", snapshot.Provider);

        await service.StopAsync(CancellationToken.None);
    }

    private static async Task WaitForAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException("Condition was not met in time.");
    }

    private sealed class FakeHubContext : IHubContext<OddsHub>
    {
        public IHubClients Clients => new FakeHubClients();

        public IGroupManager Groups => new FakeGroupManager();

        public Microsoft.AspNetCore.Http.IHttpContextAccessor HttpContextAccessor { get; set; } = null!;

        public Task SendAllAsync(string method, object?[]? args) => Task.CompletedTask;

        public Task SendGroupAsync(string groupName, string method, object?[]? args) => Task.CompletedTask;

        public Task SendUserAsync(string userId, string method, object?[]? args) => Task.CompletedTask;

        public Task SendUsersAsync(IEnumerable<string> userIds, string method, object?[]? args) => Task.CompletedTask;

        public Task SendAllExceptAsync(string method, object?[]? args, IEnumerable<string> excludedConnectionIds) => Task.CompletedTask;

        public Task SendGroupExceptAsync(string groupName, string method, object?[]? args, IEnumerable<string> excludedConnectionIds) => Task.CompletedTask;

        public Task SendConnectionAsync(string connectionId, string method, object?[]? args) => Task.CompletedTask;

        public Task SendConnectionsAsync(IEnumerable<string> connectionIds, string method, object?[]? args) => Task.CompletedTask;

        public Task SendGroupExceptAsync(string groupName, string method, object?[]? args, IEnumerable<string> excludedConnectionIds, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendGroupAsync(string groupName, string method, object?[]? args, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendUserAsync(string userId, string method, object?[]? args, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendUsersAsync(IEnumerable<string> userIds, string method, object?[]? args, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendAllAsync(string method, object?[]? args, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendAllExceptAsync(string method, object?[]? args, IEnumerable<string> excludedConnectionIds, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendConnectionAsync(string connectionId, string method, object?[]? args, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task SendConnectionsAsync(IEnumerable<string> connectionIds, string method, object?[]? args, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class FakeHubClients : IHubClients
    {
        public IClientProxy All => new FakeClientProxy();
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => new FakeClientProxy();
        public IClientProxy Client(string connectionId) => new FakeClientProxy();
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => new FakeClientProxy();
        public IClientProxy Group(string groupName) => new FakeClientProxy();
        public IClientProxy Groups(IReadOnlyList<string> groupNames) => new FakeClientProxy();
        public IClientProxy User(string userId) => new FakeClientProxy();
        public IClientProxy Users(IReadOnlyList<string> userIds) => new FakeClientProxy();
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => new FakeClientProxy();
    }

    private sealed class FakeClientProxy : IClientProxy
    {
        public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeGroupManager : IGroupManager
    {
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
