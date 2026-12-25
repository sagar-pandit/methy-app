import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BrowserLocation } from './browser-location';
import { SessionService } from './session.service';

describe('SessionService', () => {
  const location = { path: vi.fn(), assign: vi.fn(), cookie: vi.fn(), submit: vi.fn() };
  let sessions: SessionService;
  let http: HttpTestingController;

  beforeEach(() => {
    vi.resetAllMocks();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: BrowserLocation, useValue: location },
      ],
    });
    sessions = TestBed.inject(SessionService);
    http = TestBed.inject(HttpTestingController);
  });

  it('asks the gateway once and shares the answer', async () => {
    const answers = Promise.all([sessions.load(), sessions.load()]);
    expect(sessions.session()).toBeUndefined();

    http.expectOne('/api/v1/session').flush({ isSignedIn: true, name: 'Asha Rao', roles: [] });

    expect((await answers)[1].name).toBe('Asha Rao');
    expect(sessions.session()?.isSignedIn).toBe(true);
    await sessions.load();
    http.expectNone('/api/v1/session');
  });

  it('counts a failed answer as signed out, and asks again next time', async () => {
    const answer = sessions.load();
    http.expectOne('/api/v1/session').flush(null, { status: 500, statusText: 'Failed' });

    expect((await answer).isSignedIn).toBe(false);
    void sessions.load();
    http.expectOne('/api/v1/session');
  });

  it('says when signing in is unavailable', async () => {
    const answer = sessions.load();
    http.expectOne('/api/v1/session').flush(null, { status: 503, statusText: 'Unavailable' });

    expect(await answer).toEqual({ isSignedIn: false, isUnavailable: true });
    expect(sessions.session()?.isUnavailable).toBe(true);
  });

  it('asks again when told to reload', async () => {
    const first = sessions.load();
    http.expectOne('/api/v1/session').flush({ isSignedIn: true });
    await first;

    const second = sessions.reload();
    http.expectOne('/api/v1/session').flush({ isSignedIn: false });

    expect((await second).isSignedIn).toBe(false);
    expect(sessions.session()?.isSignedIn).toBe(false);
  });

  it('signs in and comes back to the page it was on', () => {
    location.path.mockReturnValue('/restaurants?page=2');

    sessions.signIn();

    expect(location.assign).toHaveBeenCalledWith('/auth/login?returnUrl=%2Frestaurants%3Fpage%3D2');
  });

  it('creates an account and comes back to the page it was on', () => {
    location.path.mockReturnValue('/restaurants?page=2');

    sessions.register();

    expect(location.assign).toHaveBeenCalledWith(
      '/auth/register?returnUrl=%2Frestaurants%3Fpage%3D2',
    );
  });

  it('signs out with a form that carries the token against forged requests', () => {
    location.cookie.mockReturnValue('abc-123');

    sessions.signOut();

    expect(location.cookie).toHaveBeenCalledWith('XSRF-TOKEN');
    expect(location.submit).toHaveBeenCalledWith('/auth/logout', {
      __RequestVerificationToken: 'abc-123',
    });
  });
});
