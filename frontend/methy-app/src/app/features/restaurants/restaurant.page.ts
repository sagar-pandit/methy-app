import { CurrencyPipe } from '@angular/common';
import { httpResource } from '@angular/common/http';
import { Component, computed, input } from '@angular/core';
import { AddToBasket } from '../basket/add-to-basket';
import { RequestStatus } from '../../shared/request-status/request-status';
import { retryOnce } from '../../shared/request-status/retry-once';
import { OpeningPeriod, Restaurant } from './restaurant.models';

const DAYS = [
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
  'Sunday',
] as const;

@Component({
  selector: 'app-restaurant-page',
  imports: [AddToBasket, CurrencyPipe, RequestStatus],
  templateUrl: './restaurant.page.html',
  styleUrl: './restaurant.page.scss',
})
export class RestaurantDetailsPage {
  /** The restaurant's id from the address, such as `/restaurants/{id}`. */
  readonly id = input.required<string>();

  protected readonly restaurant = httpResource<Restaurant>(
    () => `/api/v1/restaurants/${encodeURIComponent(this.id())}`,
  );
  protected readonly retryIn = retryOnce(this.restaurant);

  protected readonly week = computed(() => {
    const periods = this.restaurant.hasValue() ? this.restaurant.value().openingPeriods : [];
    return DAYS.map((day) => ({
      day,
      hours:
        periods
          .filter((period) => period.day === day)
          .map(describe)
          .join(', ') || 'Closed',
    }));
  });
}

// A period that does not close later than it opens runs into the next day.
function describe({ opensAt, closesAt }: OpeningPeriod): string {
  if (opensAt === closesAt) {
    return 'Open 24 hours';
  }
  const hours = `${opensAt.slice(0, 5)} – ${closesAt.slice(0, 5)}`;
  return closesAt < opensAt ? `${hours} (next day)` : hours;
}
