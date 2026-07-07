import { Injectable, OnDestroy } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { HubConnection, HubConnectionBuilder, HubConnectionState } from '@microsoft/signalr';
import { BehaviorSubject, Subject, Observable, throwError } from 'rxjs';
import { debounceTime, groupBy, mergeMap, tap, catchError } from 'rxjs/operators';
import { OddsUpdate, BestOddsRow } from '../models/odds.model';
import { environment } from '../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class OddsSignalRService implements OnDestroy {
  private readonly apiUrl = environment.apiUrl;
  private readonly hubUrl = environment.hubUrl;
  private hubConnection: HubConnection | null = null;
  
  // Subjects to expose update stream
  private updateSubject = new Subject<OddsUpdate>();
  private reconnectingSubject = new BehaviorSubject<boolean>(false);
  
  // Public observables
  public updates$ = this.updateSubject.asObservable();
  public isReconnecting$ = this.reconnectingSubject.asObservable();
  
  // Debounced updates: groups by match+market, applies debounce(500ms), and merges back
  public debouncedUpdates$ = this.updates$.pipe(
    groupBy(update => `${update.matchId}:${update.marketType}`),
    mergeMap(group => group.pipe(debounceTime(500)))
  );

  constructor(private http: HttpClient) {}

  /**
   * Fetch current best odds for a specific match
   */
  async fetchOdds(matchId: string): Promise<BestOddsRow[]> {
    try {
      const response = await this.http.get<OddsUpdate[]>(
        `${this.apiUrl}/api/odds/${matchId}`
      ).toPromise();
      
      return (response || []).map(update => ({
        ...update,
        isHighlighted: false
      }));
    } catch (error) {
      console.error('Failed to fetch odds:', error);
      return [];
    }
  }

  /**
   * Connect to SignalR hub with automatic reconnection
   */
  async connect(): Promise<void> {
    if (this.hubConnection?.state === HubConnectionState.Connected) {
      return;
    }

    if (!this.hubConnection) {
      this.hubConnection = new HubConnectionBuilder()
        .withUrl(this.hubUrl)
        .withAutomaticReconnect([0, 2000, 5000, 10000])
        .build();

      this.setupHubEventHandlers();
    }

    try {
      await this.hubConnection.start();
      console.log('SignalR connected');
      this.reconnectingSubject.next(false);
    } catch (error) {
      console.error('Failed to connect to SignalR:', error);
      this.reconnectingSubject.next(true);
      
      // Retry with exponential backoff
      await this.retryConnection();
    }
  }

  /**
   * Disconnect from SignalR hub
   */
  async disconnect(): Promise<void> {
    if (this.hubConnection?.state === HubConnectionState.Connected) {
      await this.hubConnection.stop();
      console.log('SignalR disconnected');
    }
  }

  ngOnDestroy(): void {
    this.disconnect();
  }

  private setupHubEventHandlers(): void {
    if (!this.hubConnection) return;

    // Handle incoming odds updates
    this.hubConnection.on('ReceiveOddsUpdate', (update: OddsUpdate) => {
      // Convert provider name to match expected format if needed
      this.updateSubject.next({
        ...update,
        timestamp: new Date(update.timestamp).toISOString()
      });
    });

    // Handle reconnection started
    this.hubConnection.onreconnecting(() => {
      console.log('SignalR reconnecting...');
      this.reconnectingSubject.next(true);
    });

    // Handle reconnection completed
    this.hubConnection.onreconnected(() => {
      console.log('SignalR reconnected');
      this.reconnectingSubject.next(false);
    });

    // Handle closed connection
    this.hubConnection.onclose(async () => {
      console.log('SignalR closed');
      this.reconnectingSubject.next(true);
      await this.retryConnection();
    });
  }

  private async retryConnection(attempt: number = 1): Promise<void> {
    // Exponential backoff: 1s, 2s, 4s, 8s, max 30s
    const delay = Math.min(1000 * Math.pow(2, attempt - 1), 30000);
    
    console.log(`Retrying connection in ${delay}ms (attempt ${attempt})`);
    
    await new Promise(resolve => setTimeout(resolve, delay));
    
    try {
      if (this.hubConnection) {
        await this.hubConnection.start();
        console.log('SignalR reconnected after retry');
        this.reconnectingSubject.next(false);
      }
    } catch (error) {
      console.error('Retry failed:', error);
      
      // Continue retrying up to 5 attempts
      if (attempt < 5) {
        await this.retryConnection(attempt + 1);
      } else {
        console.error('Max reconnection attempts reached');
        this.reconnectingSubject.next(true);
      }
    }
  }
}
