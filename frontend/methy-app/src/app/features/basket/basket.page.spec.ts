import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localeEnIn from '@angular/common/locales/en-IN';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Basket, BasketItem } from './basket.models';
import { BasketPage } from './basket.page';

registerLocaleData(localeEnIn);

const dosa: BasketItem = {
  itemId: 'i1',
  name: 'Dosa',
  price: 120,
  quantity: 2,
  lineTotal: 240,
  status: 'available',
};

function basket(changes: Partial<Basket> = {}): Basket {
  return {
    restaurantId: 'a1',
    restaurantName: 'Spice Route',
    isOpen: true,
    items: [dosa],
    total: 240,
    deliveryDetails: null,
    ...changes,
  };
}

describe('BasketPage', () => {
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

  async function show(response: Basket) {
    const fixture = TestBed.createComponent(BasketPage);
    TestBed.tick();
    http.expectOne('/api/v1/basket').flush(response);
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  function button(element: HTMLElement, label: string) {
    return element.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!;
  }

  const link = (element: HTMLElement) => element.querySelector('a[href="/checkout"]');

  it('says that the basket is empty, with a way to the restaurants', async () => {
    const { element } = await show(basket({ restaurantId: null, items: [], total: 0 }));

    expect(element.textContent).toContain('Your basket is empty.');
    expect(element.querySelector('a[href="/restaurants"]')).not.toBeNull();
    expect(link(element)).toBeNull();
  });

  it('shows the restaurant, items, prices and total', async () => {
    const { element } = await show(basket());

    expect(element.querySelector('a[href="/restaurants/a1"]')?.textContent).toBe('Spice Route');
    expect(element.textContent).toContain('Quantity 2');
    expect(element.textContent).toContain('₹240.00');
    expect(element.textContent).not.toContain('closed now');
    expect(link(element)).not.toBeNull();
  });

  it('says that the restaurant is closed', async () => {
    const { element } = await show(basket({ isOpen: false }));

    expect(element.textContent).toContain('This restaurant is closed now.');
  });

  it.each<[BasketItem['status'], string]>([
    ['unavailable', 'Unavailable'],
    ['removed', 'No longer on the menu'],
  ])('marks an %s item and does not offer checkout', async (status, words) => {
    const { element } = await show(basket({ items: [{ ...dosa, status }] }));

    expect(element.textContent).toContain(words);
    expect(button(element, 'One more Dosa').disabled).toBe(true);
    expect(button(element, 'Remove Dosa').disabled).toBe(false);
    expect(link(element)).toBeNull();
  });

  it.each([
    ['One more Dosa', 3],
    ['One less Dosa', 1],
  ])('changes the quantity: %s', async (label, quantity) => {
    const { fixture, element } = await show(basket());

    button(element, label).click();
    const put = http.expectOne('/api/v1/basket/items/i1');
    expect(put.request.body).toEqual({ quantity, replaceBasket: false });
    put.flush(basket({ items: [{ ...dosa, quantity }] }));
    await fixture.whenStable();

    expect(element.textContent).toContain(`Quantity ${quantity}`);
  });

  it('removes an item', async () => {
    const { fixture, element } = await show(basket());

    button(element, 'Remove Dosa').click();
    const request = http.expectOne('/api/v1/basket/items/i1');
    expect(request.request.method).toBe('DELETE');
    request.flush(basket({ restaurantId: null, items: [], total: 0 }));
    await fixture.whenStable();

    expect(element.textContent).toContain('Your basket is empty.');
  });

  it('does not offer more than fifty items in total', async () => {
    const items = [1, 2, 3].map((n) => ({ ...dosa, itemId: `i${n}`, quantity: n === 3 ? 10 : 20 }));

    const { element } = await show(basket({ items }));

    expect(button(element, 'One more Dosa').disabled).toBe(true);
  });

  it('says why a change was refused and reads the basket again', async () => {
    const { fixture, element } = await show(basket());

    button(element, 'One more Dosa').click();
    http
      .expectOne('/api/v1/basket/items/i1')
      .flush({ code: 'basket-changed' }, { status: 409, statusText: 'Conflict' });
    const reload = await vi.waitFor(() => http.expectOne('/api/v1/basket'));
    reload.flush(basket());
    await fixture.whenStable();

    expect(element.querySelector('[role="alert"]')?.textContent).toContain('changed at the same');
  });
});
