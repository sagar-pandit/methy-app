import { Location } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  RedirectCommand,
  Router,
  RouterStateSnapshot,
  provideRouter,
} from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../../app.routes';
import { roleGuard, signedInGuard } from './auth.guard';
import { Role } from './session.models';
import { SessionService } from './session.service';

describe('signedInGuard', () => {
  const sessions = { load: vi.fn(), signIn: vi.fn() };

  beforeEach(() => {
    vi.resetAllMocks();
    TestBed.configureTestingModule({
      providers: [{ provide: SessionService, useValue: sessions }],
    });
  });

  function open(url: string) {
    return TestBed.runInInjectionContext(() =>
      signedInGuard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot),
    );
  }

  it('lets a signed-in user through', async () => {
    sessions.load.mockResolvedValue({ isSignedIn: true });

    expect(await open('/profile')).toBe(true);
    expect(sessions.signIn).not.toHaveBeenCalled();
  });

  it('sends a visitor to sign in, and back to the page afterwards', async () => {
    sessions.load.mockResolvedValue({ isSignedIn: false });

    expect(await open('/profile')).toBe(false);
    expect(sessions.signIn).toHaveBeenCalledWith('/profile');
  });
});

describe('guards while signing in is unavailable', () => {
  const sessions = { load: vi.fn(), signIn: vi.fn() };

  beforeEach(() => {
    vi.resetAllMocks();
    sessions.load.mockResolvedValue({ isSignedIn: false, isUnavailable: true });
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: SessionService, useValue: sessions }],
    });
  });

  it.each([
    ['the signed-in guard', signedInGuard],
    ['a role guard', roleGuard('customer')],
  ])('%s shows the sign-in problem page', async (_name, guard) => {
    const result = await TestBed.runInInjectionContext(() =>
      guard({} as ActivatedRouteSnapshot, { url: '/orders' } as RouterStateSnapshot),
    );

    expect((result as RedirectCommand).redirectTo.toString()).toBe('/sign-in-problem');
    expect((result as RedirectCommand).navigationBehaviorOptions?.browserUrl).toBe('/orders');
    expect(sessions.signIn).not.toHaveBeenCalled();
  });
});

// Who may open which page, as in contracts/app-pages.md.
type Outcome = 'page' | 'sign-in' | 'no-access';

const users: [string, Role[] | undefined][] = [
  ['a visitor', undefined],
  ['a customer', ['customer']],
  ['restaurant staff', ['restaurant-staff']],
  ['a driver', ['driver']],
  ['an admin', ['admin']],
  ['a customer who also drives', ['customer', 'driver']],
  ['someone with every role', ['customer', 'restaurant-staff', 'driver', 'admin']],
];

const pages: [string, Role | 'signed-in' | 'everyone'][] = [
  ['/restaurants', 'everyone'],
  ['/restaurants/a1', 'everyone'],
  ['/no-access', 'everyone'],
  ['/profile', 'signed-in'],
  ['/orders', 'customer'],
  ['/delivery', 'driver'],
  ['/admin', 'admin'],
];

function expected(roles: Role[] | undefined, needed: Role | 'signed-in' | 'everyone'): Outcome {
  if (needed === 'everyone') {
    return 'page';
  }

  if (!roles) {
    return 'sign-in';
  }

  return needed === 'signed-in' || roles.includes(needed) ? 'page' : 'no-access';
}

describe('who may open which page', () => {
  const sessions = { load: vi.fn(), signIn: vi.fn() };

  beforeEach(() => {
    vi.resetAllMocks();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: SessionService, useValue: sessions },
      ],
    });
  });

  function signedInWith(roles: Role[] | undefined): void {
    sessions.load.mockResolvedValue(roles ? { isSignedIn: true, roles } : { isSignedIn: false });
  }

  function heading(harness: RouterTestingHarness): string | undefined {
    return harness.routeNativeElement?.querySelector('h2')?.textContent?.trim();
  }

  describe.each(users)('%s', (_name, roles) => {
    it.each(pages)('at %s', async (url, needed) => {
      signedInWith(roles);

      const harness = await RouterTestingHarness.create(url);

      const outcome = expected(roles, needed);
      if (outcome === 'sign-in') {
        expect(sessions.signIn).toHaveBeenCalledWith(url);
        expect(harness.routeNativeElement).toBeNull();
        return;
      }

      expect(sessions.signIn).not.toHaveBeenCalled();
      expect(TestBed.inject(Location).path()).toBe(url);
      const refused = heading(harness) === 'No access' && url !== '/no-access';
      expect(refused).toBe(outcome === 'no-access');
    });
  });

  it('keeps the address that was asked for when another page leads there', async () => {
    signedInWith(['customer']);
    const harness = await RouterTestingHarness.create('/restaurants');

    await TestBed.inject(Router).navigateByUrl('/admin');
    await harness.fixture.whenStable();

    expect(heading(harness)).toBe('No access');
    expect(TestBed.inject(Location).path()).toBe('/admin');
  });
});
