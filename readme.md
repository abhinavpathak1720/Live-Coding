# Live Odds Dashboard

Real-time sports betting odds dashboard for ADMIRAL's platform.

The application accepts odds updates from multiple providers, keeps only the best odds per match and market, exposes the current state through REST, and pushes live changes to the frontend with SignalR.

## Problem Statement

Live odds dashboard - full stack

Build a real-time sports betting odds dashboard for ADMIRAL's platform. Odds change every few seconds from multiple providers. The system has two parts: a .NET Core backend that aggregates odds and pushes updates, and an Angular frontend that displays them live.

Backend requirements .NET:

1. Accept concurrent `OddsUpdate` events with `MatchId`, `Provider`, `MarketType`, `Odds`, and `Timestamp`.
2. Store only the best, highest odds per `MatchId + MarketType` combination in a thread-safe store.
3. Expose a REST endpoint `GET /api/odds/{matchId}` that returns current best odds as JSON.
4. Push real-time updates to connected Angular clients via SignalR whenever best odds for a match change.
5. Rate-limit processing to `N` updates per second with a token-bucket approach. Excess updates are queued, not dropped.

Frontend requirements Angular:

1. Fetch current odds on load and display `MatchId | MarketType | Best Odds | Provider`.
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

## Project Structure

```text
SampleApp/
  BackEnd/
    Hubs/OddsHub.cs
    Services/OddsAggregationService.cs
    Services/OddsModels.cs
    Program.cs
  FrontEnd/                          # Blazor frontend (reference)
    Data/OddsClient.cs
    Data/OddsModels.cs
    Pages/OddsDashboard.razor
  frontend-ng/                       # Angular 18 frontend (recommended)
    src/
      app/
        services/odds-signalr.service.ts
        components/odds-dashboard/
        models/odds.model.ts
      environments/
      main.ts
      index.html
    package.json
    angular.json
    README.md
  Backend.Tests/
    OddsAggregationServiceTests.cs
  ODDS_DASHBOARD_SOLUTION.md
  ANGULAR_CONVERSION_GUIDE.md
```

## Backend

The backend is a .NET application that provides:

- `GET /api/odds`
- `GET /api/odds/{matchId}`
- `POST /api/odds/test`
- SignalR hub at `/hubs/odds`

`OddsAggregationService` uses:

- `Channel<OddsUpdate>` to queue incoming updates.
- Token-bucket rate limiting to process only `N` updates per second.
- `ConcurrentDictionary` with atomic update logic to keep only the highest odds.
- SignalR broadcasting when a new best odds value is stored.

## Frontend

Two frontend implementations are available:

### Angular 18 Frontend (Recommended) ⭐

The modern Angular frontend with best practices:

- Real-time odds updates via SignalR with `@microsoft/signalr`
- RxJS `Subject` for update stream with `debounceTime(500ms)`
- Row highlighting with CSS animations
- Automatic reconnection with exponential backoff
- Responsive Bootstrap 5 design
- Full TypeScript typing and standalone components

See `SampleApp/frontend-ng/README.md` for setup and details.

### Blazor Frontend (Reference)

Original Blazor implementation available at `/odds` route.

See `SampleApp/FrontEnd/` for source code.

---

Both frontends:
- Load current odds from the REST API
- Connect to the SignalR hub
- Update rows in real time
- Debounce updates per `MatchId + MarketType`
- Highlight changed rows in green
- Show a reconnecting banner during SignalR disconnects

## Run Locally

### Backend

Start the backend (required for both frontends):

```bash
cd SampleApp/BackEnd
dotnet watch run
```

Backend runs on: `http://localhost:8080`

### Frontend - Angular 18 (Recommended)

In a new terminal:

```bash
cd SampleApp/frontend-ng
npm install
npm start
```

Frontend runs on: `http://localhost:4200`

### Frontend - Blazor (Reference)

In a new terminal:

```bash
cd SampleApp/FrontEnd
dotnet watch run
```

Frontend runs on: `http://localhost:8081` (or configure with `--urls http://localhost:8082` if port in use)

## Manual Test

Works with both Angular and Blazor frontends.

Post an initial odds update:

```bash
curl -X POST http://localhost:8080/api/odds/test \
  -H "Content-Type: application/json" \
  -d '{"matchId":"match-1","provider":"ProviderA","marketType":"Moneyline","odds":1.90,"timestamp":"2026-07-07T00:00:00Z"}'
```

Post a better odds update:

```bash
curl -X POST http://localhost:8080/api/odds/test \
  -H "Content-Type: application/json" \
  -d '{"matchId":"match-1","provider":"ProviderC","marketType":"Moneyline","odds":2.10,"timestamp":"2026-07-07T00:00:02Z"}'
```

Check the current best odds:

```bash
curl http://localhost:8080/api/odds/match-1
```

Expected result: the `Moneyline` row should use `ProviderC` with odds `2.10`. Lower odds for the same match and market should be ignored.

Watch the frontend update in real-time with highlighted rows.

## Automated Tests

```bash
dotnet test SampleApp/SampleApp.sln
```

## Why SignalR Instead Of Polling

SignalR is better for this use case because odds updates are event-driven. The backend knows when best odds change and can push that update immediately. Polling would make every client repeatedly request data even when nothing changed, increasing latency, traffic, and server load.

## Why Debounce Instead Of Throttle

Debounce waits for a quiet period and then emits the latest update. That is useful when odds for the same market arrive in bursts, because the UI should show the settled latest value instead of flickering through intermediate values.

Throttle emits at most once per interval, which can skip or delay the final value in a fast burst.

In this dashboard, debounce is the better fit because the latest best odds is what matters.

## Documentation

### Angular Frontend

- **Quick Start**: See `SampleApp/frontend-ng/README.md`
- **Technical Deep-Dive**: See `SampleApp/frontend-ng/ANGULAR_IMPLEMENTATION.md`
- **Conversion Guide**: See `SampleApp/ANGULAR_CONVERSION_GUIDE.md`

### Backend & Architecture

- **Implementation Details**: See `SampleApp/ODDS_DASHBOARD_SOLUTION.md`

## Key Technologies

- **Backend**: .NET 10, SignalR, Channel<T>, ConcurrentDictionary
- **Frontend (Angular)**: Angular 18, RxJS, @microsoft/signalr, Bootstrap 5
- **Frontend (Blazor)**: Blazor, SignalR Client, Reactive Extensions
- **Testing**: xUnit
