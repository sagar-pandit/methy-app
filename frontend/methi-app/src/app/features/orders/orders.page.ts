import { CurrencyPipe, DatePipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, ElementRef, inject, input, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatListModule } from '@angular/material/list';
import { Router, RouterLink } from '@angular/router';
import { RequestStatus } from '../../shared/request-status/request-status';
import { retryOnce } from '../../shared/request-status/retry-once';
import { OrderPage, STATUS_WORDS } from './order.models';

@Component({
  selector: 'app-orders-page',
  imports: [CurrencyPipe, DatePipe, MatButtonModule, MatListModule, RequestStatus, RouterLink],
  templateUrl: './orders.page.html',
  styleUrl: './orders.page.scss',
})
export class OrdersPage {
  /** The page number from the address, such as `/orders?page=2`. */
  readonly page = input<string>();

  private readonly router = inject(Router);
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  protected readonly orders = httpResource<OrderPage>(() => ({
    url: '/api/v1/orders',
    params: { page: this.page() ?? '1' },
  }));
  protected readonly retryIn = retryOnce(this.orders);
  protected readonly statusWords = STATUS_WORDS;

  protected pageCount(result: OrderPage): number {
    return Math.ceil(result.totalCount / result.pageSize);
  }

  protected goTo(page: number): void {
    // The buttons go away while the next page loads, which would lose the keyboard's place.
    this.heading().nativeElement.focus();
    void this.router.navigate(['/orders'], { queryParams: { page } });
  }
}
