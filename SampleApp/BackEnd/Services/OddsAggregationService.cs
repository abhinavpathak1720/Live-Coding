using System.Collections.Concurrent;
using System.Threading.Channels;
using BackEnd.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace BackEnd.Services;

public interface IOddsBroadcaster
{
    Task BroadcastAsync(OddsSnapshot snapshot, CancellationToken cancellationToken);
}

public sealed class OddsAggregationService : BackgroundService, IOddsBroadcaster, IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, OddsSnapshot> _bestOddsByKey = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, OddsSnapshot>> _bestOddsByMatch = new();
    private readonly Channel<OddsUpdate> _updates;
    private readonly TokenBucketRateLimiter _rateLimiter;
    private readonly IHubContext<OddsHub> _hubContext;
    private readonly ILogger<OddsAggregationService> _logger;
    private readonly CancellationTokenSource _stopSource = new();

    public OddsAggregationService(
        IHubContext<OddsHub> hubContext,
        IOptions<OddsAggregationOptions> options,
        ILogger<OddsAggregationService> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
        _rateLimiter = new TokenBucketRateLimiter(options.Value.RateLimitPerSecond);
        _updates = Channel.CreateUnbounded<OddsUpdate>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    }

    public void ReceiveUpdate(OddsUpdate update)
    {
        _updates.Writer.TryWrite(update);
    }

    public IReadOnlyCollection<OddsSnapshot> GetBestOddsForMatch(string matchId)
    {
        return _bestOddsByMatch.TryGetValue(matchId, out var values)
            ? values.Values.OrderBy(v => v.MarketType).ToArray()
            : Array.Empty<OddsSnapshot>();
    }

    public IReadOnlyCollection<OddsSnapshot> GetAllBestOdds()
    {
        return _bestOddsByKey.Values.OrderBy(v => v.MatchId).ThenBy(v => v.MarketType).ToArray();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var linked = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, _stopSource.Token);

        try
        {
            while (await _updates.Reader.WaitToReadAsync(linked.Token))
            {
                while (_updates.Reader.TryRead(out var update))
                {
                    await _rateLimiter.WaitAsync(linked.Token);
                    await ProcessUpdateAsync(update, linked.Token);
                }
            }
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
            _logger.LogInformation("Odds aggregation service stopped.");
        }
    }

    private async Task ProcessUpdateAsync(OddsUpdate update, CancellationToken cancellationToken)
    {
        var snapshot = TryStoreBestOdds(update);
        if (snapshot is null)
        {
            return;
        }

        await BroadcastAsync(snapshot, cancellationToken);
    }

    private OddsSnapshot? TryStoreBestOdds(OddsUpdate update)
    {
        var key = $"{update.MatchId}:{update.MarketType}";
        var snapshot = new OddsSnapshot(update.MatchId, update.Provider, update.MarketType, update.Odds, update.Timestamp);

        while (true)
        {
            if (_bestOddsByKey.TryGetValue(key, out var current))
            {
                if (update.Odds <= current.Odds)
                {
                    return null;
                }

                if (!_bestOddsByKey.TryUpdate(key, snapshot, current))
                {
                    continue;
                }
            }
            else if (!_bestOddsByKey.TryAdd(key, snapshot))
            {
                continue;
            }

            var matchOdds = _bestOddsByMatch.GetOrAdd(update.MatchId, _ => new ConcurrentDictionary<string, OddsSnapshot>());
            matchOdds[update.MarketType] = snapshot;
            return snapshot;
        }
    }

    public Task BroadcastAsync(OddsSnapshot snapshot, CancellationToken cancellationToken)
    {
        return _hubContext.Clients.All.SendAsync("ReceiveOddsUpdate", snapshot, cancellationToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _stopSource.Cancel();
        await base.StopAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        _stopSource.Dispose();
        await Task.CompletedTask;
    }
}

public sealed class OddsAggregationOptions
{
    public int RateLimitPerSecond { get; set; } = 20;
}

internal sealed class TokenBucketRateLimiter
{
    private readonly double _capacity;
    private readonly double _refillRate;
    private double _tokens;
    private DateTimeOffset _lastRefill = DateTimeOffset.UtcNow;

    public TokenBucketRateLimiter(int updatesPerSecond)
    {
        _capacity = Math.Max(1, updatesPerSecond);
        _refillRate = _capacity;
        _tokens = _capacity;
    }

    public async ValueTask WaitAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            Refill();
            if (_tokens >= 1)
            {
                _tokens -= 1;
                return;
            }

            var waitFor = TimeSpan.FromSeconds((1 - _tokens) / _refillRate);
            await Task.Delay(waitFor, cancellationToken);
        }
    }

    private void Refill()
    {
        var now = DateTimeOffset.UtcNow;
        var elapsed = now - _lastRefill;
        _lastRefill = now;
        _tokens = Math.Min(_capacity, _tokens + (elapsed.TotalSeconds * _refillRate));
    }
}
