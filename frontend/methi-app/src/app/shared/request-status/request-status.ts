import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, computed, inject, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';

/**
 * Says what is happening to a request and what the visitor can do about it.
 * Keep it on the page at all times, so that screen readers hear each change.
 */
@Component({
  selector: 'app-request-status',
  imports: [MatButtonModule, MatProgressBarModule, RouterLink],
  templateUrl: './request-status.html',
  styleUrl: './request-status.scss',
  // Lets the component hold the keyboard's place when its button goes away.
  host: { tabindex: '-1' },
})
export class RequestStatus {
  readonly loading = input(false);
  readonly error = input<Error>();
  /** Seconds until the app tries again by itself, as `retryOnce` returns them. */
  readonly retryIn = input<number>();
  readonly retry = output<void>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  protected readonly state = computed(() => {
    if (this.loading()) {
      return 'loading';
    }
    const error = this.error();
    return error && stateFor(error);
  });

  protected tryAgain(): void {
    this.host.nativeElement.focus();
    this.retry.emit();
  }
}

// Only the status decides. Nothing else in the answer is ever shown.
function stateFor(error: Error): 'not-found' | 'limited' | 'failed' {
  const status = error instanceof HttpErrorResponse ? error.status : 0;
  if (status === 400 || status === 404) {
    return 'not-found';
  }
  return status === 429 ? 'limited' : 'failed';
}
