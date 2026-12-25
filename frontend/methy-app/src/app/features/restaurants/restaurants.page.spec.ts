import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { RestaurantPage } from './restaurant.models';
import { RestaurantsPage } from './restaurants.page';

const dosaCorner = { id: 'a1', name: 'Dosa Corner', cuisine: 'South Indian', isOpen: true };
const nightOwl = { id: 'b2', name: 'Night Owl Noodles', cuisine: 'Chinese', isOpen: false };

function listing(changes: Partial<RestaurantPage> = {}): RestaurantPage {
  return { items: [dosaCorner, nightOwl], page: 1, pageSize: 20, totalCount: 50, ...changes };
}

describe('RestaurantsPage', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  function open(pageInAddress?: string) {
    const fixture = TestBed.createComponent(RestaurantsPage);
    fixture.componentRef.setInput('page', pageInAddress);
    TestBed.tick();
    const request = http.expectOne((r) => r.url === '/api/v1/restaurants');
    return { fixture, request, element: fixture.nativeElement as HTMLElement };
  }

  async function show(response: RestaurantPage, pageInAddress?: string) {
    const page = open(pageInAddress);
    page.request.flush(response);
    await page.fixture.whenStable();
    return page.element;
  }

  function button(element: HTMLElement, label: string) {
    const buttons = Array.from(element.querySelectorAll('button'));
    return buttons.find((candidate) => candidate.textContent?.trim() === label)!;
  }

  it('asks for the first page, or the page in the address', () => {
    expect(open().request.request.params.get('page')).toBe('1');
    expect(open('2').request.request.params.get('page')).toBe('2');
  });

  it('says that it is loading', () => {
    const { fixture, element } = open();
    fixture.detectChanges();

    expect(element.querySelector('[role="status"]')?.textContent).toContain('Loading');
  });

  it('shows the name, cuisine and status of each restaurant, with a link', async () => {
    const element = await show(listing());

    const links = element.querySelectorAll('mat-nav-list a');
    expect(links[0].textContent).toContain('Dosa Corner');
    expect(links[0].textContent).toContain('South Indian');
    expect(links[0].textContent).toContain('Open now');
    expect(links[0].getAttribute('href')).toBe('/restaurants/a1');
    expect(links[1].textContent).toContain('Closed');
  });

  it('says when there are no restaurants', async () => {
    const element = await show(listing({ items: [], totalCount: 0 }));

    expect(element.textContent).toContain('No restaurants are available.');
  });

  it('cannot go back from the first page', async () => {
    const element = await show(listing());

    expect(element.textContent).toContain('Page 1 of 3');
    expect(button(element, 'Previous').disabled).toBe(true);
    expect(button(element, 'Next').disabled).toBe(false);
  });

  it('cannot go past the last page', async () => {
    const element = await show(listing({ page: 3 }), '3');

    expect(button(element, 'Previous').disabled).toBe(false);
    expect(button(element, 'Next').disabled).toBe(true);
  });

  it('puts the next page in the address', async () => {
    const element = await show(listing());
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    button(element, 'Next').click();

    expect(navigate).toHaveBeenCalledWith(['/restaurants'], { queryParams: { page: 2 } });
  });

  it('moves to the heading when the page changes, as the buttons go away', async () => {
    const element = await show(listing());
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    button(element, 'Next').click();

    expect(document.activeElement).toBe(element.querySelector('h2'));
  });

  it('offers the first page when there is nothing on this one', async () => {
    const element = await show(listing({ items: [], page: 9 }), '9');

    expect(element.textContent).toContain('There are no restaurants on this page.');
    expect(element.querySelector('a')?.getAttribute('href')).toBe('/restaurants');
  });

  it('shows the list after trying again, without reloading the page', async () => {
    const { fixture, request, element } = open();
    request.flush('broken', { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();
    expect(element.textContent).toContain('Something went wrong');

    button(element, 'Try again').click();
    TestBed.tick();
    http.expectOne((r) => r.url === '/api/v1/restaurants').flush(listing());
    await fixture.whenStable();

    expect(element.textContent).toContain('Dosa Corner');
    expect(element.textContent).not.toContain('Something went wrong');
  });

  it('offers the whole list when the page number is invalid', async () => {
    const { fixture, request, element } = open('abc');
    request.flush('invalid', { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(element.textContent).toContain('Not found');
    expect(element.querySelector('a')?.getAttribute('href')).toBe('/restaurants');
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
    http.expectOne((r) => r.url === '/api/v1/restaurants').flush(listing());
    await vi.advanceTimersByTimeAsync(0);
    TestBed.tick();

    expect(element.textContent).toContain('Dosa Corner');
    vi.useRealTimers();
  });
});
