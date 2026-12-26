import { CurrencyPipe, DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, effect, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { RequestStatus } from '../../shared/request-status/request-status';
import { retryOnce } from '../../shared/request-status/retry-once';
import { Order, REASON_WORDS, STATUS_WORDS } from './order.models';

/** How often an order that may still change is read again. */
export const REFRESH_MS = 3_000;

@Component({
  selector: 'app-order-page',
  imports: [CurrencyPipe, DatePipe, MatButtonModule, RequestStatus, RouterLink],
  templateUrl: './order.page.html',
  styleUrl: './order.page.scss',
})
export class OrderDetailsPage {
  /** The order's id from the address, such as `/orders/{id}`. */
  readonly id = input.required<string>();

  protected readonly order = httpResource<Order>(
    () => `/api/v1/orders/${encodeURIComponent(this.id())}`,
  );
  protected readonly retryIn = retryOnce(this.order);
  protected readonly statusWords = STATUS_WORDS;
  protected readonly reasonWords = REASON_WORDS;

  constructor() {
    effect((onCleanup) => {
      // The next read is timed from the answer to the last one, so reads never pile up.
      if (this.order.status() !== 'resolved' || isFinal(this.order.value()!)) {
        return;
      }
      const timer = setTimeout(() => this.order.reload(), REFRESH_MS);
      onCleanup(() => clearTimeout(timer));
    });
  }
}

// Nothing follows a ready order yet. A cancelled order changes once more if its money is released after it was cancelled.
function isFinal({ status, cancellationReason, paymentReleased }: Order): boolean {
  return (
    status === 'Ready' ||
    (status === 'Cancelled' && (paymentReleased || cancellationReason === 'PaymentDeclined'))
  );
}
