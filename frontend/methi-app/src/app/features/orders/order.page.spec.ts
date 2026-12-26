import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localeEnIn from '@angular/common/locales/en-IN';
import { LOCALE_ID } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Order } from './order.models';
import { OrderDetailsPage, REFRESH_MS } from './order.page';

registerLocaleData(localeEnIn);

function order(changes: Partial<Order> = {}): Order {
  return {
    id: 'o1',
    restaurantName: 'Spice Route',
    total: 240,
    placedAt: '2026-12-23T07:30:00Z',
    status: 'PendingPayment',
    items: [{ name: 'Dosa', unitPrice: 120, quantity: 2 }],
    delivery: { addressLine: '12 FC Road', city: 'Pune', pincode: '411004', phone: '9876543210' },
    cancellationReason: null,
    paymentReleased: false,
    ...changes,
  };
}

describe('OrderDetailsPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<OrderDetailsPage>;
  let element: HTMLElement;

  beforeEach(() => {
    vi.useFakeTimers();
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

  afterEach(() => vi.useRealTimers());

  async function answer(response: Order) {
    http.expectOne('/api/v1/orders/o1').flush(response);
    await vi.advanceTimersByTimeAsync(0);
    TestBed.tick();
  }

  async function show(response: Order) {
    fixture = TestBed.createComponent(OrderDetailsPage);
    fixture.componentRef.setInput('id', 'o1');
    TestBed.tick();
    await answer(response);
    element = fixture.nativeElement as HTMLElement;
  }

  async function wait() {
    await vi.advanceTimersByTimeAsync(REFRESH_MS);
    TestBed.tick();
  }

  const state = () => element.querySelector('.state')?.textContent?.trim();

  it('shows the items, total, address and state', async () => {
    await show(order());

    expect(element.textContent).toContain('2 × Dosa');
    expect(element.textContent).toContain('₹240.00');
    expect(element.textContent).toContain('12 FC Road, Pune 411004');
    expect(state()).toBe('Waiting for payment');
  });

  it('reads the order again until it is cancelled and the money released', async () => {
    await show(order());

    await wait();
    await answer(order({ status: 'AwaitingRestaurant' }));
    expect(state()).toBe('Waiting for restaurant');

    await wait();
    const reason = 'RestaurantDidNotRespond';
    await answer(order({ status: 'Cancelled', cancellationReason: reason }));
    expect(element.textContent).toContain('did not respond in time');
    expect(element.textContent).toContain('is being released');

    await wait();
    await answer(order({ status: 'Cancelled', cancellationReason: reason, paymentReleased: true }));
    expect(element.textContent).toContain('has been released');
    await wait();
    http.verify();
  });

  it('says that nothing was taken for a declined payment, and stops', async () => {
    await show(order({ status: 'Cancelled', cancellationReason: 'PaymentDeclined' }));

    expect(element.textContent).toContain('No money was taken.');
    await wait();
    http.verify();
  });

  it('follows an accepted order until it is ready, and stops', async () => {
    await show(order({ status: 'Capturing' }));
    expect(state()).toBe('Accepted, taking payment');

    await wait();
    await answer(order({ status: 'Preparing' }));
    expect(state()).toBe('Being prepared');

    await wait();
    await answer(order({ status: 'Ready' }));
    expect(state()).toBe('Ready');

    await wait();
    http.verify();
  });

  it('says that a rejected order is not charged', async () => {
    const cancellationReason = 'RestaurantRejected';
    await show(order({ status: 'Cancelled', cancellationReason, paymentReleased: true }));

    expect(element.textContent).toContain('could not take your order');
    expect(element.textContent).toContain('has been released');
    expect(element.textContent).not.toContain('back in your basket');
  });

  it('says that the items are back after a failed capture', async () => {
    const cancellationReason = 'PaymentCaptureFailed';
    await show(order({ status: 'Cancelled', cancellationReason }));

    expect(element.textContent).toContain('We could not take your payment.');
    expect(element.textContent).toContain('back in your basket');
    expect(element.textContent).toContain('is being released');
  });
});
