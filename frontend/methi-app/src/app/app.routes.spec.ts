import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from './app.routes';
import { SessionService } from './core/auth/session.service';

describe('routes', () => {
  const sessions = { load: vi.fn(), signIn: vi.fn() };

  beforeEach(() => {
    vi.resetAllMocks();
    sessions.load.mockResolvedValue({ isSignedIn: true, roles: ['customer', 'driver', 'admin'] });
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: SessionService, useValue: sessions },
      ],
    });
  });

  it.each([
    ['/', 'Restaurants'],
    ['/restaurants', 'Restaurants'],
    ['/basket', 'Your basket'],
    ['/checkout', 'Checkout'],
    ['/orders', 'Orders'],
    ['/delivery', 'Delivery'],
    ['/admin', 'Admin'],
    ['/profile', 'Account'],
    ['/no-access', 'No access'],
    ['/sign-in-problem', 'Sign-in problem'],
  ])('%s shows the %s page', async (url, heading) => {
    const harness = await RouterTestingHarness.create(url);

    expect(harness.routeNativeElement?.querySelector('h2')?.textContent).toBe(heading);
  });

  it('sends a visitor from the account page to sign in', async () => {
    sessions.load.mockResolvedValue({ isSignedIn: false });

    await RouterTestingHarness.create('/profile');

    expect(sessions.signIn).toHaveBeenCalledWith('/profile');
  });
});
