import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AdjusterClaim, ApiProblem } from '../models/claim.models';
import { ClaimService } from '../services/claim.service';
import { toUtcDate } from '../utc-date';

// The adjuster screen: search a claim, see its details, history and notifications,
// and move it to the next valid status.
// All state is held in signals. When a signal changes, Angular redraws only what uses it.
@Component({
  selector: 'app-adjuster-portal',
  imports: [FormsModule],
  templateUrl: './adjuster-portal.html',
  styleUrl: './adjuster-portal.css',
})
export class AdjusterPortal {
  private readonly claimService = inject(ClaimService);

  // Form fields (two-way bound with [(ngModel)])
  readonly adjusterId = signal('alice');
  readonly searchText = signal('');
  readonly reason = signal('');

  // Screen state
  readonly claim = signal<AdjusterClaim | null>(null);
  readonly loading = signal(false);
  readonly saving = signal(false);
  readonly selectedStatus = signal<string | null>(null); // the status the adjuster picked, not yet saved
  readonly errorMessage = signal<string | null>(null);
  readonly conflictMessage = signal<string | null>(null);
  readonly successMessage = signal<string | null>(null);

  // Does this change need a reason? The server enforces it too; this only gives early feedback.
  needsReason(): boolean {
    return this.selectedStatus() === 'Rejected' || this.selectedStatus() === 'AwaitingDocuments';
  }

  // Disable the confirm button until the form could succeed.
  canSave(): boolean {
    if (!this.selectedStatus() || this.saving() || this.adjusterId().trim() === '') {
      return false;
    }
    return !this.needsReason() || this.reason().trim() !== '';
  }

  search(): void {
    const number = this.searchText().trim().toUpperCase();
    if (!number) {
      this.errorMessage.set('Enter a claim number, for example CLM-1001.');
      return;
    }
    this.loadClaim(number);
  }

  // Re-read the claim from the server. Used by Refresh and after a conflict.
  refresh(): void {
    const current = this.claim();
    if (current) {
      this.loadClaim(current.claimNumber);
    }
  }

  private loadClaim(claimNumber: string): void {
    this.loading.set(true);
    this.clearMessages();
    this.resetSelection();

    this.claimService.getClaim(claimNumber).subscribe({
      next: (claim) => {
        this.claim.set(claim);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.claim.set(null);
        this.loading.set(false);
        this.errorMessage.set(this.describeError(err));
      },
    });
  }

  // Clicking a status button only selects it. Nothing is sent until the adjuster confirms.
  selectStatus(status: string): void {
    this.selectedStatus.set(status);
    this.reason.set('');
    this.clearMessages();
  }

  cancelSelection(): void {
    this.resetSelection();
  }

  confirm(): void {
    const claim = this.claim();
    const status = this.selectedStatus();
    if (!claim || !status || !this.canSave()) {
      return;
    }

    this.saving.set(true);
    this.clearMessages();

    // expectedVersion is the version this screen last loaded. If someone else changed the claim
    // since, the server answers 409 instead of silently overwriting their change.
    this.claimService
      .changeStatus(
        claim.claimNumber,
        {
          newStatus: status,
          expectedVersion: claim.version,
          reason: this.reason().trim() === '' ? null : this.reason().trim(),
        },
        this.adjusterId().trim(),
      )
      .subscribe({
        next: (updated) => {
          this.claim.set(updated);
          this.saving.set(false);
          this.resetSelection();
          this.successMessage.set(`Status changed to ${this.label(updated.status)}.`);
        },
        error: (err: HttpErrorResponse) => {
          this.saving.set(false);

          if (err.status === 409) {
            // Someone else changed this claim first. The 409 body carries the latest version,
            // so show it right away. The adjuster must look at it and decide again.
            const problem = err.error as ApiProblem | null;
            if (problem?.latestClaim) {
              this.claim.set(problem.latestClaim);
            }
            this.resetSelection();
            this.conflictMessage.set(
              'This claim was changed by someone else, so your change was not saved. ' +
                'The latest details are shown below. Review them and choose again.',
            );
            return;
          }

          this.errorMessage.set(this.describeError(err));
        },
      });
  }

  // "UnderAssessment" -> "Under Assessment"
  label(status: string | null): string {
    return (status ?? '').replace(/([a-z])([A-Z])/g, '$1 $2');
  }

  // The API sends UTC times without a "Z"; toUtcDate fixes that before the browser formats them.
  when(value: string | null): string {
    const date = toUtcDate(value);
    return date ? date.toLocaleString() : '';
  }

  // A plain-language explanation of what happened to a notification.
  notificationNote(n: AdjusterClaim['notifications'][number]): string {
    if (n.status === 'Sent') return `Sent ${this.when(n.sentAt)}`;
    if (n.status === 'Pending') {
      return n.attemptCount > 0 ? `Will retry (attempt ${n.attemptCount} so far). ${n.lastError ?? ''}` : 'Waiting to be sent';
    }
    if (n.status === 'Processing') return 'Being sent now';
    if (n.failureReason === 'NoValidContact') return 'No valid contact details. Contact the customer another way.';
    if (n.failureReason === 'MaxAttemptsExceeded') return `Gave up after ${n.attemptCount} attempts. ${n.lastError ?? ''}`;
    return n.lastError ?? 'Failed';
  }

  private describeError(err: HttpErrorResponse): string {
    if (err.status === 0) {
      return 'Cannot reach the server. Check that the API is running on http://localhost:5080.';
    }
    const problem = err.error as ApiProblem | null;
    if (err.status === 404) {
      return problem?.detail ?? 'Claim not found.';
    }
    // Automatic validation errors list each broken field.
    if (problem?.errors) {
      return Object.values(problem.errors).flat().join(' ');
    }
    return problem?.detail ?? problem?.title ?? 'Something went wrong. Please try again.';
  }

  private clearMessages(): void {
    this.errorMessage.set(null);
    this.conflictMessage.set(null);
    this.successMessage.set(null);
  }

  private resetSelection(): void {
    this.selectedStatus.set(null);
    this.reason.set('');
  }
}
