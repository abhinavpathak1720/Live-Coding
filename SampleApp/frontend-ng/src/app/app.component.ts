import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { OddsDashboardComponent } from './components/odds-dashboard/odds-dashboard.component';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, OddsDashboardComponent],
  template: `
    <div class="app-container">
      <app-odds-dashboard></app-odds-dashboard>
      <router-outlet></router-outlet>
    </div>
  `,
  styles: [`
    .app-container {
      min-height: 100vh;
      background-color: #f8f9fa;
    }
  `]
})
export class AppComponent {
  title = 'odds-dashboard-angular';
}
