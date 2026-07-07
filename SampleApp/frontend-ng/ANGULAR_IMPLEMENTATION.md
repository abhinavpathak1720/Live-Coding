# Angular Frontend - Implementation Guide

## Overview

The Angular frontend has been successfully created in `SampleApp/frontend-ng/` to replace the Blazor implementation. It follows the exact requirements from the Live Odds Dashboard specification, implementing real-time odds updates via SignalR with debouncing, row highlighting, and automatic reconnection.

## Key Design Decisions

### 1. **OddsSignalRService** - Clean Service Architecture

Located in `src/app/services/odds-signalr.service.ts`, this dedicated service:

- **Manages SignalR Connection**: Handles lifecycle (connect, disconnect, reconnect)
- **Exposes Observables**: 
  - `updates$` - Raw SignalR messages from backend
  - `debouncedUpdates$` - **Pre-debounced** stream with `debounceTime(500)` applied
  - `isReconnecting$` - Connection status as a BehaviorSubject
- **Hides Implementation Details**: Components only need to subscribe to `debouncedUpdates$`
- **Implements Exponential Backoff**: Retries on disconnection with delays: 1s → 2s → 4s → 8s → 30s (max)

### 2. **Debouncing Strategy** - Why Not Throttle?

```typescript
// Applied inside the service
public debouncedUpdates$ = this.updates$.pipe(
  groupBy(update => `${update.matchId}:${update.marketType}`),
  mergeMap(group => group.pipe(debounceTime(500)))
);
```

**debounceTime(500ms)** vs **throttleTime(500ms)**:

| Aspect | debounceTime | throttleTime |
|--------|--------------|--------------|
| Behavior | Waits for 500ms of silence, then emits last value | Emits first value, then ignores next 500ms |
| Use Case | Best odds: capture final value after burst | Rate limiting: emit periodically |
| Flickering | ✅ Prevents flicker - waits for settlement | ❌ May flicker on rapid updates |
| Odds Accuracy | ✅ Shows final (best) odds | ❌ May miss intermediate best odds |

**Real Example**:
- t=0ms: Update A (odds=2.5)
- t=100ms: Update B (odds=2.6) 
- t=200ms: Update C (odds=2.55)
- t=300ms: No more updates (500ms silence)

**debounceTime**: Emits C (2.55) at t=800ms ✅
**throttleTime**: Emits A (2.5) at t=0ms, ignores B & C ❌

### 3. **SignalR vs Polling**

**SignalR** was chosen because:

| Feature | SignalR | Polling |
|---------|---------|---------|
| Latency | Real-time (push) | Delayed (pull) |
| Bandwidth | Lower (event-driven) | Higher (constant requests) |
| Server Load | Lower | Higher |
| Stale Data Risk | None | Potential gaps |
| Connection | Persistent | Stateless |

For live odds, polling every 500ms would miss rapid updates and waste bandwidth. SignalR's bidirectional connection ensures real-time delivery.

### 4. **Row Highlighting** - CSS + setTimeout

```typescript
private highlightRow(key: string, row: BestOddsRow): void {
  row.isHighlighted = true;
  
  const timeout = setTimeout(() => {
    row.isHighlighted = false;  // Clear after 1 second
    this.highlightTimeouts.delete(key);
  }, 1000);
  
  this.highlightTimeouts.set(key, timeout);  // Track for cleanup
}
```

Template binding:
```html
<tr [class.table-success]="row.isHighlighted">
```

CSS animation:
```css
.table-success {
  background-color: #d4edda;
  animation: highlightFade 1s ease-out forwards;
}
```

## File Structure

```
SampleApp/frontend-ng/
├── src/
│   ├── app/
│   │   ├── app.component.ts                          # Root component
│   │   ├── components/
│   │   │   └── odds-dashboard/
│   │   │       ├── odds-dashboard.component.ts       # Main component logic
│   │   │       ├── odds-dashboard.component.html     # Template
│   │   │       └── odds-dashboard.component.css      # Styles
│   │   ├── services/
│   │   │   └── odds-signalr.service.ts              # SignalR service
│   │   └── models/
│   │       └── odds.model.ts                         # TypeScript interfaces
│   ├── environments/
│   │   └── environment.ts                            # Environment config
│   ├── index.html                                    # Entry HTML
│   ├── main.ts                                       # Angular bootstrap
│   └── styles.css                                    # Global styles
├── package.json                                      # Dependencies
├── tsconfig.json                                     # TypeScript config
├── tsconfig.app.json                                # App-specific TS config
├── angular.json                                     # Angular CLI config
├── README.md                                        # Usage guide
├── .gitignore                                       # Git exclusions
└── ANGULAR_IMPLEMENTATION.md                        # This file
```

## Getting Started

### Prerequisites
- Node.js 18+ (`node --version`)
- npm 9+ (`npm --version`)
- Backend running on `http://localhost:8080`

### Installation & Development

```bash
# Navigate to frontend directory
cd SampleApp/frontend-ng

# Install dependencies
npm install

# Start development server
npm start
```

- App runs on `http://localhost:4200`
- Hot reload enabled: changes auto-refresh the browser

### Production Build

```bash
npm run build
```

Output in `dist/odds-dashboard/` ready for deployment.

## Component Lifecycle

### Initialization (ngOnInit)
1. Show loading spinner
2. Fetch current odds via REST: `GET /api/odds/match-1`
3. Connect to SignalR hub
4. Subscribe to reconnection status
5. Subscribe to debounced updates stream

### Update Flow
1. Backend broadcasts `ReceiveOddsUpdate` event
2. Service receives raw update, emits to `updates$`
3. `debouncedUpdates$` waits 500ms for stream silence
4. Component receives debounced update
5. Apply update: find existing row or create new
6. Set `isHighlighted = true`
7. CSS animation plays (green background)
8. After 1000ms, set `isHighlighted = false`

### Cleanup (ngOnDestroy)
1. Complete `destroy$` subject (unsubscribes all)
2. Clear all pending highlight timeouts
3. Disconnect from SignalR (optional, service manages this)

## API Contract

### REST Endpoint
```
GET /api/odds/{matchId}
Response: OddsUpdate[]
```

Example:
```json
[
  {
    "matchId": "match-1",
    "provider": "Provider1",
    "marketType": "Win",
    "odds": 2.5,
    "timestamp": "2024-01-01T12:00:00Z"
  }
]
```

### SignalR Hub
```
Hub URL: /hubs/odds
Method: ReceiveOddsUpdate
Payload: OddsUpdate (same structure as above)
```

## Configuration

Environment-based configuration in `src/environments/environment.ts`:

```typescript
export const environment = {
  production: false,
  apiUrl: 'http://localhost:8080',
  hubUrl: 'http://localhost:8080/hubs/odds'
};
```

To modify API endpoint, update these values.

## Testing the Integration

1. **Start Backend**:
   ```bash
   cd SampleApp/BackEnd
   dotnet watch run
   ```

2. **Start Frontend**:
   ```bash
   cd SampleApp/frontend-ng
   npm start
   ```

3. **Send Test Odds** (from another terminal):
   ```bash
   curl -X POST http://localhost:8080/api/odds/test \
     -H "Content-Type: application/json" \
     -d '{
       "matchId":"match-1",
       "provider":"Provider1",
       "marketType":"Win",
       "odds":2.55,
       "timestamp":"2024-01-01T12:00:00Z"
     }'
   ```

4. **Observe Dashboard**:
   - Table row updates in real-time
   - Green highlight appears on updated rows
   - Highlight fades after 1 second
   - Reconnecting banner shows/hides based on connection status

## Troubleshooting

### "Failed to connect to SignalR"
- ✅ Verify backend is running on port 8080
- ✅ Check CORS configuration in backend
- ✅ Open DevTools → Network → WS to inspect WebSocket connection

### Odds not updating
- ✅ Check if backend is sending updates
- ✅ Verify service subscribed to `debouncedUpdates$`
- ✅ Open console for error messages

### Reconnection loop
- ✅ Check network connectivity
- ✅ Verify backend SignalR hub is accessible
- ✅ Review browser console for detailed errors

### Port 4200 in use
```bash
ng serve --port 4201
```

## Performance Considerations

1. **Debounce Delay**: 500ms prevents UI flicker while staying responsive
2. **Highlight Duration**: 1 second allows user to notice updates
3. **Unsubscription**: Uses `takeUntil(destroy$)` to prevent memory leaks
4. **Timeout Cleanup**: Tracks highlight timeouts to avoid dangling timers
5. **No Change Detection Hack**: Uses proper Angular reactive patterns

## Future Enhancements

- [ ] Add pagination for large datasets
- [ ] Implement filtering by market type or provider
- [ ] Add export-to-CSV functionality
- [ ] Implement real-time statistics (min/max/avg odds)
- [ ] Add sound notification on updates
- [ ] Implement caching strategy for odds history
- [ ] Add e2e tests (Cypress/Playwright)
- [ ] Add unit tests for service and components

## Code Quality

- ✅ **Standalone Components**: No module declarations needed
- ✅ **Type Safety**: Full TypeScript typing
- ✅ **Reactive**: Pure RxJS patterns
- ✅ **Memory Safe**: Proper cleanup in ngOnDestroy
- ✅ **Accessible**: Bootstrap classes for contrast/semantics
- ✅ **Responsive**: Mobile-friendly design
- ✅ **Observable-Based**: No subject subscriptions inside components without unsubscribe

## Related Files

- Backend implementation: `SampleApp/BackEnd/`
  - Service: `Services/OddsAggregationService.cs`
  - Hub: `Hubs/OddsHub.cs`
  - Models: `Services/OddsModels.cs`

- Original Blazor implementation: `SampleApp/FrontEnd/`
  - Component: `Pages/OddsDashboard.razor`
  - Service: `Data/OddsClient.cs`

## References

- [Angular Docs](https://angular.io/docs)
- [RxJS Operators](https://rxjs.dev/api)
- [@microsoft/signalr](https://learn.microsoft.com/en-us/javascript/api/@microsoft/signalr/)
- [Bootstrap 5](https://getbootstrap.com/docs/5.0/)
