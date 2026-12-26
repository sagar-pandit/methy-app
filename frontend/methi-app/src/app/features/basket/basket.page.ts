import { CurrencyPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { RequestStatus } from '../../shared/request-status/request-status';
import { retryOnce } from '../../shared/request-status/retry-once';
import { Basket, BasketItem, MAX_ITEMS, MAX_OF_ONE_ITEM } from './basket.models';
import { BASKET_URL, BasketService, basketMessage } from './basket.service';

@Component({
  selector: 'app-basket-page',
  imports: [CurrencyPipe, MatButtonModule, RequestStatus, RouterLink],
  templateUrl: './basket.page.html',
  styleUrl: './basket.page.scss',
})
export class BasketPage {
  private readonly service = inject(BasketService);

  protected readonly basket = httpResource<Basket>(() => BASKET_URL);
  protected readonly retryIn = retryOnce(this.basket);
  protected readonly message = signal('');
  protected readonly busy = signal(false);
  protected readonly maxOfOne = MAX_OF_ONE_ITEM;

  private readonly items = computed(() =>
    this.basket.hasValue() ? this.basket.value().items : [],
  );
  protected readonly full = computed(
    () => this.items().reduce((count, item) => count + item.quantity, 0) >= MAX_ITEMS,
  );
  protected readonly canCheckOut = computed(() =>
    this.items().every((item) => item.status === 'available'),
  );

  protected change(item: BasketItem, quantity: number): Promise<void> {
    return this.apply(() => this.service.set(item.itemId, quantity));
  }

  protected remove(item: BasketItem): Promise<void> {
    return this.apply(() => this.service.remove(item.itemId));
  }

  private async apply(change: () => Promise<Basket>): Promise<void> {
    this.busy.set(true);
    this.message.set('');
    try {
      this.basket.set(await change());
    } catch (error) {
      this.message.set(basketMessage(error));
      this.basket.reload();
    } finally {
      this.busy.set(false);
    }
  }
}
