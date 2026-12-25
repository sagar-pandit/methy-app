import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot } from '@angular/router';
import { signedInGuard } from './auth.guard';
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
