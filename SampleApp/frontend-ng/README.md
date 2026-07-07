# Angular Odds Dashboard

This is an Angular 18 frontend for the Live Odds Dashboard that connects to the .NET Core backend via SignalR.

## Features

- ✅ Real-time odds updates via SignalR
- ✅ RxJS Subject-based update stream with debounceTime(500ms)
- ✅ Row highlighting on updates (1-second green background)
- ✅ Automatic reconnection with exponential backoff
- ✅ Responsive table design with Bootstrap 5
- ✅ Standalone Angular components

## Architecture

### Key Components

1. **OddsSignalRService** (`src/app/services/odds-signalr.service.ts`)
   - Manages SignalR connection to backend hub
   - Exposes `updates$` Observable for raw updates
   - Exposes `debouncedUpdates$` Observable with debounceTime(500ms) applied
   - Handles automatic reconnection with exponential backoff
   - Loads current odds via REST endpoint

2. **OddsDashboardComponent** (`src/app/components/odds-dashboard/`)
   - Displays live odds in a table format
   - Subscribes to debounced updates
   - Manages row highlighting with 1-second timeout
   - Shows reconnection status banner
   - Displays loading state

### Why debounceTime over throttleTime?

**debounceTime(500ms)** waits for the stream to "settle" (no updates for 500ms) before emitting. This means if odds fluctuate rapidly, we wait for the burst to end and apply the final value. This prevents UI flicker.

**throttleTime** would drop intermediate values at regular intervals, which could miss the final best odds if the update stream is bursty.

### Why SignalR over Polling?

- **SignalR**: Bidirectional, real-time, server-initiated updates. Lower latency, reduced bandwidth.
- **Polling**: Client continuously asks for updates. Higher bandwidth, potential for stale data, less efficient.

## Prerequisites

- Node.js 18+
- npm or yarn
- Backend running on `http://localhost:8080`

## Installation

```bash
cd SampleApp/frontend-ng
npm install
```

## Development

```bash
npm start
```

Navigate to `http://localhost:4200`. The app will automatically reload when files change.

## Build

```bash
npm run build
```

Production build artifacts are in `dist/odds-dashboard`.

## API Endpoints (Backend)

- `GET /api/odds/{matchId}` - Fetch current best odds for a match
- `/hubs/odds` - SignalR hub endpoint for real-time updates

## SignalR Hub Methods

The backend broadcasts `ReceiveOddsUpdate` with the following structure:

```typescript
{
  matchId: string;
  provider: string;
  marketType: string;
  odds: number;
  timestamp: string;
}
```

## Configuration

The API base URL is hardcoded to `http://localhost:8080`. To change it, modify `OddsSignalRService` constructor:

```typescript
private readonly apiUrl = 'http://localhost:8080';
```

## Styling

- Bootstrap 5 for base styling (via CDN in index.html)
- Custom CSS for highlight animations and responsive design
- Green background highlight on row update (1-second duration)

## Testing

To test locally:

1. Start the backend: `dotnet watch run --project SampleApp/BackEnd/BackEnd.csproj`
2. Start the frontend: `npm start`
3. Send test odds via: `curl -X POST http://localhost:8080/api/odds/test -H "Content-Type: application/json" -d '{"matchId":"match-1","provider":"Provider1","marketType":"Win","odds":2.5,"timestamp":"2024-01-01T00:00:00Z"}'`
4. Watch the dashboard update in real-time with highlighted rows

## Troubleshooting

### Odds not updating?
- Check backend is running on port 8080
- Open browser DevTools → Network to verify SignalR connection
- Check console for connection errors

### Reconnection not working?
- Verify backend SignalR hub is accessible
- Check network tab for failed WebSocket connections
- Backend may need CORS configuration

### Port 4200 already in use?
```bash
ng serve --port 4201
```

## Project Structure

```
src/
├── app/
│   ├── app.component.ts          # Root component
│   ├── components/
│   │   └── odds-dashboard/        # Dashboard component
│   ├── services/
│   │   └── odds-signalr.service.ts # SignalR service
│   └── models/
│       └── odds.model.ts          # TypeScript models
├── index.html                      # HTML entry point
├── main.ts                         # Angular bootstrap
└── styles.css                      # Global styles
```
