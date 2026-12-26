import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Session } from '../../core/auth/session.models';
import { SessionService } from '../../core/auth/session.service';
import { AddToBasket } from './add-to-basket';
import { Basket } from './basket.models';

const empty: Basket = {
  restaurantId: null,
  restaurantName: null,
  isOpen: false,
  items: [],
  total: 0,
  deliveryDetails: null,
};

function holding(quantity: number): Basket {
  const item = { itemId: 'i1', name: 'Dosa', price: 120, lineTotal: 120 * quantity };
  return {
    ...empty,
    restaurantName: 'Spice Route',
    items: [{ ...item, quantity, status: 'available' }],
  };
}

describe('AddToBasket', () => {
  const current = signal<Session | undefined>(undefined);
  const sessions = { session: current, signIn: vi.fn() };
  const customer: Session = { isSignedIn: true, roles: ['customer'] };
  let http: HttpTestingController;

  beforeEach(() => {
    vi.clearAllMocks();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: SessionService, useValue: sessions },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  async function show(session?: Session) {
    current.set(session);
    const fixture = TestBed.createComponent(AddToBasket);
    fixture.componentRef.setInput('itemId', 'i1');
    fixture.componentRef.setInput('name', 'Dosa');
    await fixture.whenStable();
    return { fixture, element: fixture.nativeElement as HTMLElement };
  }

  // The component waits for each answer before it sends the next request.
  function next(method: string) {
    return vi.waitFor(() => http.expectOne((r) => r.method === method));
  }

  const status = (element: HTMLElement) => element.querySelector('[role="status"]')?.textContent;

  it.each<[string, Session | undefined]>([
    ['the session is unknown', undefined],
    ['sign-in is unavailable', { isSignedIn: false, isUnavailable: true }],
    ['the user is not a customer', { isSignedIn: true, roles: ['driver'] }],
  ])('shows nothing while %s', async (_case, session) => {
    const { element } = await show(session);

    expect(element.querySelector('button')).toBeNull();
  });

  it('sends a visitor to sign in', async () => {
    const { element } = await show({ isSignedIn: false });

    element.querySelector('button')!.click();

    expect(sessions.signIn).toHaveBeenCalled();
    http.expectNone('/api/v1/basket');
  });

  it('adds one more than the basket holds', async () => {
    const { fixture, element } = await show(customer);
    element.querySelector('button')!.click();

    (await next('GET')).flush(holding(2));
    const put = await next('PUT');
    expect(put.request.url).toBe('/api/v1/basket/items/i1');
    expect(put.request.body).toEqual({ quantity: 3, replaceBasket: false });
    put.flush(holding(3));

    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(status(element)).toBe('In your basket: 3');
    });
  });

  it('stops at twenty of one item', async () => {
    const { fixture, element } = await show(customer);
    element.querySelector('button')!.click();

    (await next('GET')).flush(holding(20));

    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(status(element)).toContain('at most 20 of one item');
    });
  });

  it('says why an item could not be added', async () => {
    const { fixture, element } = await show(customer);
    element.querySelector('button')!.click();

    (await next('GET')).flush(empty);
    (await next('PUT')).flush(
      { code: 'item-unavailable' },
      { status: 409, statusText: 'Conflict' },
    );

    await vi.waitFor(() => {
      fixture.detectChanges();
      expect(status(element)).toBe('This item is not available.');
    });
  });

  it.each([
    ['Replace', true],
    ['Keep basket', false],
  ])('asks about another restaurant’s basket, and does as told: %s', async (answer, replaces) => {
    const { element } = await show(customer);
    element.querySelector('button')!.click();
    (await next('GET')).flush({ ...empty, restaurantName: 'Night Kitchen' });
    (await next('PUT')).flush(
      { code: 'other-restaurant' },
      { status: 409, statusText: 'Conflict' },
    );

    const button = await vi.waitFor(() => {
      const dialog = document.querySelector('mat-dialog-container')!;
      expect(dialog.textContent).toContain('Night Kitchen');
      return Array.from(dialog.querySelectorAll('button')).find(
        (candidate) => candidate.textContent?.trim() === answer,
      )!;
    });
    button.click();

    if (replaces) {
      const put = await next('PUT');
      expect(put.request.body).toEqual({ quantity: 1, replaceBasket: true });
      put.flush(holding(1));
    } else {
      await vi.waitFor(() => expect(document.querySelector('mat-dialog-container')).toBeNull());
      http.verify();
    }
  });
});
