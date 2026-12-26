import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { SessionService } from './session.service';
import { unauthorizedInterceptor } from './unauthorized.interceptor';

describe('unauthorizedInterceptor', () => {
  const sessions = { reload: vi.fn(), signIn: vi.fn() };
  let client: HttpClient;
  let http: HttpTestingController;

  beforeEach(() => {
    vi.resetAllMocks();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([unauthorizedInterceptor])),
        provideHttpClientTesting(),
        { provide: SessionService, useValue: sessions },
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
  });

  async function answer(url: string, status: number): Promise<void> {
    const request = firstValueFrom(client.get(url));
    http.expectOne(url).flush(null, { status, statusText: 'Refused' });
    // The caller still hears about the failure.
    await expect(request).rejects.toMatchObject({ status });
  }

  it('sends the user to sign in when the session turns out to have ended', async () => {
    sessions.reload.mockResolvedValue({ isSignedIn: false });

    await answer('/api/v1/me', 401);

    expect(sessions.signIn).toHaveBeenCalledOnce();
  });

  it.each([
    ['the user is still signed in', { isSignedIn: true }],
    ['signing in is unavailable', { isSignedIn: false, isUnavailable: true }],
  ])('leaves the user where they are when %s', async (_case, session) => {
    sessions.reload.mockResolvedValue(session);

    await answer('/api/v1/me', 401);

    expect(sessions.signIn).not.toHaveBeenCalled();
  });

  it.each([
    ['/api/v1/me', 403],
    ['/api/v1/me', 503],
    ['/api/v1/session', 401],
  ])('does nothing about %s answering %i', async (url, status) => {
    await answer(url, status);

    expect(sessions.reload).not.toHaveBeenCalled();
  });
});
