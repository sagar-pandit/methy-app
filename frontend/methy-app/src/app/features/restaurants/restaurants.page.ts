import { httpResource } from '@angular/common/http';
import { Component, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatListModule } from '@angular/material/list';
import { Router, RouterLink } from '@angular/router';
import { RequestStatus } from '../../shared/request-status/request-status';
import { retryOnce } from '../../shared/request-status/retry-once';
import { RestaurantPage } from './restaurant.models';

@Component({
  selector: 'app-restaurants-page',
  imports: [MatButtonModule, MatListModule, RequestStatus, RouterLink],
  templateUrl: './restaurants.page.html',
  styleUrl: './restaurants.page.scss',
})
export class RestaurantsPage {
  /** The page number from the address, such as `/restaurants?page=2`. */
  readonly page = input<string>();

  private readonly router = inject(Router);

  protected readonly restaurants = httpResource<RestaurantPage>(() => ({
    url: '/api/v1/restaurants',
    params: { page: this.page() ?? '1' },
  }));
  protected readonly retryIn = retryOnce(this.restaurants);

  protected pageCount(result: RestaurantPage): number {
    return Math.ceil(result.totalCount / result.pageSize);
  }

  protected goTo(page: number): void {
    void this.router.navigate(['/restaurants'], { queryParams: { page } });
  }
}
