import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localeEnIn from '@angular/common/locales/en-IN';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { OrderPage } from './order.models';
import { OrdersPage } from './orders.page';

registerLocaleData(localeEnIn);

function result(changes: Partial<OrderPage> = {}): OrderPage {
  const order = {
    id: 'o1',
    restaurantName: 'Spice Route',
    total: 240,
    placedAt: '2026-12-23T07:30:00Z',
    status: 'AwaitingRestaurant' as const,
  };
  return { items: [order], page: 1, pageSize: 20, totalCount: 21, ...changes };
}

describe('OrdersPage', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LOCALE_ID, useValue: 'en-IN' },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  async function show(response: OrderPage) {
    const fixture = TestBed.createComponent(OrdersPage);
    TestBed.tick();
    http.expectOne('/api/v1/orders?page=1').flush(response);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('lists each order with its restaurant, total and status', async () => {
    const element = await show(result());

    const link = element.querySelector('a[href="/orders/o1"]')!;
    expect(link.textContent).toContain('Spice Route');
    expect(link.textContent).toContain('₹240.00');
    expect(link.textContent).toContain('Waiting for restaurant');
    expect(element.textContent).toContain('Page 1 of 2');
  });

  it('goes to the next page', async () => {
    const element = await show(result());
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    Array.from(element.querySelectorAll('button'))
      .find((button) => button.textContent?.trim() === 'Next')!
      .click();

    expect(navigate).toHaveBeenCalledWith(['/orders'], { queryParams: { page: 2 } });
  });

  it('says when there are no orders', async () => {
    const element = await show(result({ items: [], totalCount: 0 }));

    expect(element.textContent).toContain('You have not ordered anything yet.');
  });

  it('offers the first page when the page asked for is empty', async () => {
    const element = await show(result({ items: [], page: 9 }));

    expect(element.textContent).toContain('There are no orders on this page.');
  });
});
