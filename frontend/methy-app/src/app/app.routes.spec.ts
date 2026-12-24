import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';

describe('routes', () => {
  beforeEach(() =>
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    }),
  );

  it.each([
    ['/', 'Restaurants'],
    ['/restaurants', 'Restaurants'],
    ['/orders', 'Orders'],
    ['/delivery', 'Delivery'],
    ['/admin', 'Admin'],
    ['/profile', 'Profile'],
  ])('%s shows the %s page', async (url, heading) => {
    const harness = await RouterTestingHarness.create(url);

    expect(harness.routeNativeElement?.querySelector('h2')?.textContent).toBe(heading);
  });
});
