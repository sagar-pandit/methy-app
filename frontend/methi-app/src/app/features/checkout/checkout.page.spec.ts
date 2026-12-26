import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localeEnIn from '@angular/common/locales/en-IN';
import { LOCALE_ID } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Basket } from '../basket/basket.models';
import { CheckoutPage } from './checkout.page';

registerLocaleData(localeEnIn);

const delivery = {
  addressLine: '12 FC Road',
  city: 'Pune',
  pincode: '411004',
  phone: '9876543210',
};

function basket(price = 120, changes: Partial<Basket> = {}): Basket {
  const item = { itemId: 'i1', name: 'Dosa', price, quantity: 2, lineTotal: price * 2 };
  return {
    restaurantId: 'a1',
    restaurantName: 'Spice Route',
    isOpen: true,
    items: [{ ...item, status: 'available' }],
    total: price * 2,
    deliveryDetails: delivery,
    ...changes,
  };
}

describe('CheckoutPage', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<CheckoutPage>;
  let element: HTMLElement;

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

  async function show(response: Basket) {
    fixture = TestBed.createComponent(CheckoutPage);
    TestBed.tick();
    http.expectOne('/api/v1/basket').flush(response);
    await fixture.whenStable();
    element = fixture.nativeElement as HTMLElement;
  }

  const button = () => element.querySelector<HTMLButtonElement>('button[type="submit"]')!;
  const alert = () => element.querySelector('[role="alert"]')!.textContent;
  const field = (name: string) =>
    element.querySelector<HTMLInputElement>(`input[formControlName="${name}"]`)!;

  function type(name: string, value: string) {
    field(name).value = value;
    field(name).dispatchEvent(new Event('input'));
  }

  function placeOrder() {
    button().click();
    return http.expectOne('/api/v1/orders');
  }

  async function answer(
    request: ReturnType<typeof placeOrder>,
    status: number,
    body: Record<string, unknown> = {},
  ) {
    request.flush(body, { status, statusText: 'Refused' });
    await vi.waitFor(() => {
      TestBed.tick();
      expect(alert()).not.toBe('');
    });
  }

  it('says that there is nothing to check out', async () => {
    await show(basket(120, { restaurantId: null, items: [], total: 0 }));

    expect(element.textContent).toContain('Your basket is empty.');
    expect(element.querySelector('form')).toBeNull();
  });

  it('fills in where food went last time', async () => {
    await show(basket());

    expect(field('addressLine').value).toBe('12 FC Road');
    expect(field('phone').value).toBe('9876543210');
    expect(element.textContent).toContain('₹240.00');
  });

  it.each([
    ['addressLine', ''],
    ['city', ''],
    ['pincode', '011004'],
    ['phone', '12345'],
  ])('does not send a wrong %s', async (name, value) => {
    await show(basket());

    type(name, value);
    button().click();

    http.expectNone('/api/v1/orders');
  });

  it('does not offer to order an item that cannot be had', async () => {
    const item = { ...basket().items[0], status: 'unavailable' as const };

    await show(basket(120, { items: [item] }));

    expect(button().disabled).toBe(true);
  });

  it('sends what the customer saw and opens the new order', async () => {
    await show(basket());
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    const request = placeOrder();
    expect(request.request.headers.get('Idempotency-Key')).toMatch(/^[0-9a-f-]{36}$/);
    expect(request.request.body).toEqual({
      restaurantId: 'a1',
      items: [{ itemId: 'i1', quantity: 2, price: 120 }],
      delivery,
      paymentToken: 'tok_approve',
    });
    request.flush({ id: 'o1', status: 'PendingPayment' });

    await vi.waitFor(() => expect(navigate).toHaveBeenCalledWith(['/orders', 'o1']));
  });

  it('keeps the key when the same request is sent again', async () => {
    await show(basket());

    const first = placeOrder();
    await answer(first, 502);
    expect(alert()).toContain('you will not order twice');
    const second = placeOrder();

    expect(second.request.headers.get('Idempotency-Key')).toBe(
      first.request.headers.get('Idempotency-Key'),
    );
  });

  it('shows old and new prices, and orders at the new total only when asked again', async () => {
    await show(basket());

    const first = placeOrder();
    await answer(first, 409, {
      code: 'price-changed',
      items: [{ itemId: 'i1', name: 'Dosa', oldPrice: 120, newPrice: 130 }],
    });
    expect(alert()).toContain('₹120.00 → ₹130.00');
    // Until the new total is shown, nothing can be ordered at the old one.
    expect(button().disabled).toBe(true);
    http.expectOne('/api/v1/basket').flush(basket(130));
    await fixture.whenStable();
    expect(element.textContent).toContain('₹260.00');
    http.expectNone('/api/v1/orders');

    const second = placeOrder();
    expect(second.request.body.items[0].price).toBe(130);
    expect(second.request.headers.get('Idempotency-Key')).not.toBe(
      first.request.headers.get('Idempotency-Key'),
    );
  });

  it.each([
    ['restaurant-closed', 'closed now'],
    ['restaurant-unavailable', 'no longer taking orders'],
    ['basket-changed', 'basket has changed'],
    ['menu-not-ready', 'not ready yet'],
    ['item-unavailable', 'not available now'],
  ])('says why an order was refused: %s', async (code, words) => {
    await show(basket());

    await answer(placeOrder(), 409, { code, items: [{ itemId: 'i1', name: 'Dosa' }] });

    expect(alert()).toContain(words);
  });

  it('names the city the restaurant delivers in, and keeps what was entered', async () => {
    await show(basket());
    const city = element.querySelector<HTMLInputElement>('input[formcontrolname="city"]')!;
    const entered = city.value;

    await answer(placeOrder(), 409, { code: 'delivery-city-mismatch', city: 'Mumbai' });
    http.expectOne('/api/v1/basket').flush(basket());
    await fixture.whenStable();

    expect(alert()).toContain('delivers only in Mumbai');
    expect(city.value).toBe(entered);
  });

  it('asks for the details to be checked after a refused request', async () => {
    await show(basket());

    await answer(placeOrder(), 400);

    expect(alert()).toContain('Check your details');
  });
});
