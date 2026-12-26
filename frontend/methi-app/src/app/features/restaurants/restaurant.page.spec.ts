import { registerLocaleData } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import localeEnIn from '@angular/common/locales/en-IN';
import { LOCALE_ID } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Restaurant } from './restaurant.models';
import { RestaurantDetailsPage } from './restaurant.page';

registerLocaleData(localeEnIn);

const thali = {
  id: 'i1',
  name: 'Family Thali',
  description: 'Complete meal for four',
  price: 1250,
  isVegetarian: true,
  isAvailable: true,
};
const curry = {
  id: 'i2',
  name: 'Egg Curry',
  description: '',
  price: 190,
  isVegetarian: false,
  isAvailable: false,
};

function restaurant(changes: Partial<Restaurant> = {}): Restaurant {
  return {
    id: 'a1',
    name: 'Dosa Corner',
    cuisine: 'South Indian',
    isOpen: true,
    address: { line: '5 Anna Salai', city: 'Chennai', pincode: '600002' },
    openingPeriods: [
      { day: 'Monday', opensAt: '12:00:00', closesAt: '15:00:00' },
      { day: 'Monday', opensAt: '19:00:00', closesAt: '23:00:00' },
      { day: 'Friday', opensAt: '18:00:00', closesAt: '02:00:00' },
      { day: 'Sunday', opensAt: '00:00:00', closesAt: '00:00:00' },
    ],
    menuSections: [{ id: 's1', name: 'Mains', items: [thali, curry] }],
    ...changes,
  };
}

describe('RestaurantDetailsPage', () => {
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

  function open(id = 'a1') {
    const fixture = TestBed.createComponent(RestaurantDetailsPage);
    fixture.componentRef.setInput('id', id);
    TestBed.tick();
    const request = http.expectOne((r) => r.url.startsWith('/api/v1/restaurants/'));
    return { fixture, request, element: fixture.nativeElement as HTMLElement };
  }

  async function show(response: Restaurant) {
    const page = open();
    page.request.flush(response);
    await page.fixture.whenStable();
    return page.element;
  }

  function texts(element: HTMLElement, selector: string) {
    return Array.from(element.querySelectorAll(selector), (found) =>
      found.textContent?.replace(/\s+/g, ' ').trim(),
    );
  }

  it('asks for the restaurant in the address, as one path segment', () => {
    expect(open('a/b').request.request.url).toBe('/api/v1/restaurants/a%2Fb');
  });

  it('says that it is loading', () => {
    const { fixture, element } = open();
    fixture.detectChanges();

    expect(element.querySelector('[role="status"]')?.textContent).toContain('Loading');
  });

  it('shows the name, cuisine, status and address', async () => {
    const element = await show(restaurant());

    expect(element.querySelector('h2')?.textContent).toBe('Dosa Corner');
    expect(element.textContent).toContain('South Indian · Open now');
    expect(element.textContent).toContain('5 Anna Salai, Chennai 600002');
  });

  it('shows the hours for all seven days', async () => {
    const element = await show(restaurant());

    expect(texts(element, 'dt')).toEqual([
      'Monday',
      'Tuesday',
      'Wednesday',
      'Thursday',
      'Friday',
      'Saturday',
      'Sunday',
    ]);
    expect(texts(element, 'dd')).toEqual([
      '12:00 – 15:00, 19:00 – 23:00',
      'Closed',
      'Closed',
      'Closed',
      '18:00 – 02:00 (next day)',
      'Closed',
      'Open 24 hours',
    ]);
  });

  it('shows the price, food type and availability of each item in text', async () => {
    const element = await show(restaurant());

    const [first, second] = texts(element, 'li');
    expect(element.querySelector('h4')?.textContent).toBe('Mains');
    expect(first).toContain('₹1,250.00');
    expect(first).toContain('Vegetarian');
    expect(first).toContain('Complete meal for four');
    expect(first).not.toContain('Unavailable');
    expect(second).toContain('Non-vegetarian');
    expect(second).toContain('Unavailable');
  });

  it('shows the whole menu of a closed restaurant', async () => {
    const element = await show(restaurant({ isOpen: false }));

    expect(element.textContent).toContain('South Indian · Closed');
    expect(texts(element, 'li')).toHaveLength(2);
  });

  it('says when the menu is empty', async () => {
    const element = await show(restaurant({ menuSections: [] }));

    expect(element.textContent).toContain('This restaurant has no menu yet.');
  });

  it('says when there is no such restaurant, with a way back', async () => {
    const { fixture, request, element } = open();
    request.flush('missing', { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect(element.querySelector('[role="status"]')?.textContent).toContain('Not found');
    expect(element.querySelector('a')?.getAttribute('href')).toBe('/restaurants');
  });

  it('shows the restaurant after trying again', async () => {
    const { fixture, request, element } = open();
    request.flush('broken', { status: 502, statusText: 'Bad Gateway' });
    await fixture.whenStable();

    element.querySelector('button')!.click();
    TestBed.tick();
    http.expectOne('/api/v1/restaurants/a1').flush(restaurant());
    await fixture.whenStable();

    expect(element.querySelector('h2')?.textContent).toBe('Dosa Corner');
  });

  it('tries again by itself after too many requests', async () => {
    vi.useFakeTimers();
    const { request, element } = open();
    request.flush('slow down', {
      status: 429,
      statusText: 'Too Many Requests',
      headers: { 'Retry-After': '5' },
    });
    await vi.advanceTimersByTimeAsync(0);
    TestBed.tick();
    expect(element.textContent).toContain('try again by itself in 5 seconds');

    await vi.advanceTimersByTimeAsync(5_000);
    TestBed.tick();
    http.expectOne('/api/v1/restaurants/a1').flush(restaurant());
    await vi.advanceTimersByTimeAsync(0);
    TestBed.tick();

    expect(element.querySelector('h2')?.textContent).toBe('Dosa Corner');
    vi.useRealTimers();
  });
});
