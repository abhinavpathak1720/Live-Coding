# Live Odds Dashboard Solution

## Problem Statement

Live odds dashboard - full stack

Build a real-time sports betting odds dashboard for ADMIRAL's platform. Odds change every few seconds from multiple providers. The system has two parts: a .NET Core backend that aggregates odds and pushes updates, and an Angular frontend that displays them live.

Backend requirements .NET:

1. Accept concurrent `OddsUpdate` events with `MatchId`, `Provider`, `MarketType`, `Odds`, and `Timestamp`. Store only the best, highest odds per `MatchId + MarketType` combination in a thread-safe store.
2. Expose `GET /api/odds/{matchId}` to return current best odds as JSON.
3. Push real-time updates to connected Angular clients via SignalR whenever best odds for a match change.
4. Rate-limit processing to `N` updates per second using a token-bucket approach. Excess updates must be queued, not dropped.

Frontend requirements Angular:

1. On load, fetch current odds through the REST endpoint and display them in a table: `MatchId | MarketType | Best Odds | Provider`.
2. Subscribe to SignalR updates and update the table in real time without a full page reload.
3. Highlight changed rows briefly in green.
4. Use an RxJS `Subject` to manage the update stream.
5. Apply `debounceTime` so the UI does not flicker if the same market updates faster than 500 ms.
6. Handle SignalR disconnection gracefully: show a "reconnecting..." banner and retry automatically using exponential backoff.

Key constraint: the interviewer will ask why SignalR was chosen over polling, and why `debounceTime` was chosen over `throttleTime`.

Starting interfaces:

```csharp
// .NET - shared model
public record OddsUpdate(
    string MatchId,
    string Provider,
    string MarketType,
    decimal Odds,
    DateTime Timestamp);
```

```typescript
// Angular - TypeScript model
export interface OddsUpdate {
  matchId: string;
  provider: string;
  marketType: string;
  odds: number;
  timestamp: string;
}

export interface BestOddsRow extends OddsUpdate {
  isHighlighted?: boolean;
}
```

Note: the original prompt names Angular, but this repository contains a Blazor frontend. The implemented frontend follows the same live-dashboard behavior with Blazor, SignalR client, and Reactive Extensions.

## Implemented Backend

The backend lives in `BackEnd`.

Important files:

- `Services/OddsModels.cs`: shared odds records.
- `Services/OddsAggregationService.cs`: queue, token bucket, aggregation, and SignalR broadcast logic.
- `Hubs/OddsHub.cs`: SignalR hub endpoint.
- `Program.cs`: REST endpoints, SignalR route, CORS, and dependency injection.

The API exposes:

- `GET /api/odds`: returns all current best odds.
- `GET /api/odds/{matchId}`: returns best odds for a match.
- `POST /api/odds/test`: accepts test updates for manual verification.
- `/hubs/odds`: SignalR hub used by the frontend.

Concurrency is handled with `ConcurrentDictionary` and atomic `TryAdd` / `TryUpdate` logic. A new update is stored and broadcast only when it improves the current best odds for the same match and market.

Rate limiting is handled by an unbounded `Channel<OddsUpdate>` plus a token-bucket limiter. Incoming updates are queued first, then processed at the configured rate. This satisfies the requirement that excess updates are queued, not dropped.

## Implemented Frontend

The frontend lives in `FrontEnd`.

Important files:

- `Pages/OddsDashboard.razor`: live table, SignalR subscription, debounced update stream, reconnect banner, row highlighting.
- `Data/OddsClient.cs`: REST client and SignalR hub URL helper.
- `Data/OddsModels.cs`: frontend odds models.
- `Shared/NavMenu.razor`: navigation link to the dashboard.
- `Pages/FetchData.razor`: redirects `/` to `/odds`.

On load, the dashboard fetches current odds for `match-1` from `GET /api/odds/match-1`. After that, it subscribes to `ReceiveOddsUpdate` from SignalR and applies updates without refreshing the page.

Updates are grouped by `MatchId + MarketType` and debounced for 500 ms. That means if the same market receives multiple fast updates, the UI waits for the burst to settle and applies the latest value.

When SignalR reconnects, the dashboard displays a `Reconnecting...` banner. The SignalR client uses automatic reconnect and a custom exponential retry loop if the connection closes completely.

## How To Run

From the repository root:

```bash
dotnet run --project SampleApp/BackEnd/BackEnd.csproj --urls http://127.0.0.1:8080
```

In another terminal:

```bash
BACKEND_URL=http://127.0.0.1:8080 WEATHER_URL=http://127.0.0.1:8080 \
dotnet run --project SampleApp/FrontEnd/FrontEnd.csproj --urls http://127.0.0.1:8081
```

Open:

```text
http://127.0.0.1:8081/odds
```

If port `8081` is already in use, run the frontend on another port, for example `8082`.

## Manual Test

Post a first best odds value:

```bash
curl -X POST http://127.0.0.1:8080/api/odds/test \
  -H "Content-Type: application/json" \
  -d '{"matchId":"match-1","provider":"ProviderA","marketType":"Moneyline","odds":1.90,"timestamp":"2026-07-07T00:00:00Z"}'
```

Post a better value for the same market:

```bash
curl -X POST http://127.0.0.1:8080/api/odds/test \
  -H "Content-Type: application/json" \
  -d '{"matchId":"match-1","provider":"ProviderC","marketType":"Moneyline","odds":2.10,"timestamp":"2026-07-07T00:00:02Z"}'
```

Confirm the REST result:

```bash
curl http://127.0.0.1:8080/api/odds/match-1
```

Expected result: the `Moneyline` row uses `ProviderC` with odds `2.10`. Lower later odds for that same market should be ignored.

## Automated Verification

Run:

```bash
dotnet test SampleApp/SampleApp.sln
```

The tests verify that lower odds are ignored and the highest odds per match and market are stored.

## Why SignalR Instead Of Polling

SignalR is a better fit because odds updates are event-driven. The backend knows exactly when best odds change and can push that event immediately to connected clients. Polling would force every client to repeatedly ask the server for data, even when nothing changed. That adds unnecessary latency, network traffic, and server load.

In short:

- SignalR: low-latency server push when data changes.
- Polling: client repeatedly asks on a timer and may receive stale or unchanged data.

## Why Debounce Instead Of Throttle

Debounce waits until updates stop for a configured quiet period, then emits the latest value. That is useful here because fast odds changes for the same market can arrive in bursts, and the UI should show the settled latest value instead of flickering through every intermediate value.

Throttle emits at most once per time window. It can skip later values in the same window depending on configuration, which can leave the UI showing an intermediate or stale value during a burst.

In short:

- `debounceTime(500ms)`: wait for the burst to settle, then render the latest odds.
- `throttleTime(500ms)`: render at most once per interval, which may suppress the final best value until a later event.
