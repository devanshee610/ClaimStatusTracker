import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ApiProblem, CustomerTracking } from '../models/claim.models';
import { TrackingService } from '../services/tracking.service';
import { toUtcDate } from '../utc-date';

// How often the page re-reads the claim while it is open and visible.
const REFRESH_INTERVAL_MS = 60_000;

// The customer screen: type a claim number, see where the claim is in plain language.
// Read-only. The server decides every word shown here (title, description, progress steps),
// so this component only displays what it is given.
@Component({
  selector: 'app-customer-tracker',
  imports: [FormsModule],
  templateUrl: './customer-tracker.html',
  styleUrl: './customer-tracker.css',
})
export class CustomerTracker {
  private readonly trackingService = inject(TrackingService);

  readonly searchText = signal('');
  readonly tracking = signal<CustomerTracking | null>(null);
  readonly loading = signal(false);
  readonly errorMessage = signal<string | null>(null);
  readonly lastChecked = signal<Date | null>(null);

  private timerId: ReturnType<typeof setInterval> | null = null;

  constructor() {
    // Pause polling while the tab is hidden, and refresh straight away when the customer comes back.
    const onVisibilityChange = () => {
      if (document.hidden) {
        this.stopTimer();
      } else if (this.tracking()) {
        this.refresh();
        this.startTimer();
      }
    };
    document.addEventListener('visibilitychange', onVisibilityChange);

    // Clean up when the customer leaves this page, otherwise the timer would keep calling the API.
    inject(DestroyRef).onDestroy(() => {
      this.stopTimer();
      document.removeEventListener('visibilitychange', onVisibilityChange);
    });
  }

  search(): void {
    const number = this.searchText().trim().toUpperCase();
    if (!number) {
      this.errorMessage.set('Enter your claim number, for example CLM-1001.');
      return;
    }
    this.stopTimer();
    this.tracking.set(null); // clear the previous claim so a failed search never shows stale details
    this.load(number, true);
  }

  // Refresh button and the 60 second timer both end up here.
  refresh(): void {
    const current = this.tracking();
    if (current) {
      this.load(current.claimNumber, false);
    }
  }

  private load(claimNumber: string, isNewSearch: boolean): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.trackingService.getTracking(claimNumber).subscribe({
      next: (result) => {
        this.tracking.set(result);
        this.lastChecked.set(new Date());
        this.loading.set(false);
        // Closed claims (Settled, Rejected) can never change again, so there is nothing to poll for.
        if (result.isClosed) {
          this.stopTimer();
        } else if (isNewSearch && !document.hidden) {
          this.startTimer();
        }
      },
      error: (err: HttpErrorResponse) => {
        this.loading.set(false);
        // On a failed background refresh keep showing the last good data and just explain the problem.
        this.errorMessage.set(this.describeError(err));
      },
    });
  }

  private startTimer(): void {
    this.stopTimer();
    if (this.tracking()?.isClosed) {
      return;
    }
    this.timerId = setInterval(() => this.refresh(), REFRESH_INTERVAL_MS);
  }

  private stopTimer(): void {
    if (this.timerId !== null) {
      clearInterval(this.timerId);
      this.timerId = null;
    }
  }

  // Is this progress step finished, current, or still ahead? Drives the styling and the text label.
  stepState(index: number): 'done' | 'current' | 'todo' {
    const current = this.tracking()?.currentProgressStep ?? 0;
    if (index < current) return 'done';
    if (index === current) return 'current';
    return 'todo';
  }

  when(value: string | null): string {
    const date = toUtcDate(value);
    return date ? date.toLocaleString() : '';
  }

  time(value: Date | null): string {
    return value ? value.toLocaleTimeString() : '';
  }

  private describeError(err: HttpErrorResponse): string {
    if (err.status === 0) {
      return 'We could not reach the claims system. Please try again in a moment.';
    }
    if (err.status === 404) {
      return 'We could not find that claim number. Please check it and try again.';
    }
    const problem = err.error as ApiProblem | null;
    return problem?.detail ?? 'Something went wrong. Please try again.';
  }
}
