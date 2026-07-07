import { Component, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Subject, Subscription } from 'rxjs';
import { takeUntil } from 'rxjs/operators';
import { OddsSignalRService } from '../services/odds-signalr.service';
import { BestOddsRow, OddsUpdate } from '../models/odds.model';

@Component({
  selector: 'app-odds-dashboard',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './odds-dashboard.component.html',
  styleUrls: ['./odds-dashboard.component.css']
})
export class OddsDashboardComponent implements OnInit, OnDestroy {
  rows: BestOddsRow[] = [];
  isLoading = true;
  isReconnecting = false;

  private destroy$ = new Subject<void>();
  private highlightTimeouts: Map<string, ReturnType<typeof setTimeout>> = new Map();

  constructor(private oddsService: OddsSignalRService) {}

  ngOnInit(): void {
    this.initializeDashboard();
  }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
    
    // Clear all pending highlight timeouts
    this.highlightTimeouts.forEach(timeout => clearTimeout(timeout));
    this.highlightTimeouts.clear();
  }

  private async initializeDashboard(): Promise<void> {
    try {
      // Fetch initial odds
      this.rows = await this.oddsService.fetchOdds('match-1');
      this.isLoading = false;

      // Connect to SignalR hub
      await this.oddsService.connect();

      // Subscribe to reconnection status
      this.oddsService.isReconnecting$
        .pipe(takeUntil(this.destroy$))
        .subscribe(isReconnecting => {
          this.isReconnecting = isReconnecting;
        });

      // Subscribe to debounced odds updates
      // The service applies debounceTime(500) internally via debouncedUpdates$
      this.oddsService.debouncedUpdates$
        .pipe(takeUntil(this.destroy$))
        .subscribe(update => {
          this.applyUpdate(update);
        });
    } catch (error) {
      console.error('Failed to initialize dashboard:', error);
      this.isLoading = false;
    }
  }

  private applyUpdate(update: OddsUpdate): void {
    const key = `${update.matchId}:${update.marketType}`;
    
    // Find existing row
    let row = this.rows.find(r => r.matchId === update.matchId && r.marketType === update.marketType);

    if (row) {
      // Update existing row
      row.provider = update.provider;
      row.odds = update.odds;
      row.timestamp = update.timestamp;
    } else {
      // Add new row
      row = {
        ...update,
        isHighlighted: false
      };
      this.rows.push(row);
      
      // Sort by MatchId and MarketType for consistent display
      this.rows.sort((a, b) => {
        if (a.matchId !== b.matchId) {
          return a.matchId.localeCompare(b.matchId);
        }
        return a.marketType.localeCompare(b.marketType);
      });
    }

    // Apply highlight effect
    this.highlightRow(key, row);
  }

  private highlightRow(key: string, row: BestOddsRow): void {
    // Clear existing timeout for this row if any
    const existingTimeout = this.highlightTimeouts.get(key);
    if (existingTimeout) {
      clearTimeout(existingTimeout);
    }

    // Set highlight
    row.isHighlighted = true;

    // Clear highlight after 1000ms (1 second)
    const timeout = setTimeout(() => {
      row.isHighlighted = false;
      this.highlightTimeouts.delete(key);
    }, 1000);

    this.highlightTimeouts.set(key, timeout);
  }
}
