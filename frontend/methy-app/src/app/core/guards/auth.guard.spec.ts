import { TestBed } from '@angular/core/testing';
import {
  ActivatedRouteSnapshot,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';
import { authGuard, authMatchGuard } from './auth.guard';

describe('auth guards', () => {
  const guards = {
    authGuard: () => authGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    authMatchGuard: () => authMatchGuard({}, [], {} as Parameters<typeof authMatchGuard>[2]),
  };

  beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([])] }));

  afterEach(() => vi.unstubAllGlobals());

  for (const [name, guard] of Object.entries(guards)) {
    it(`${name} lets a signed-in user through`, () => {
      vi.stubGlobal('localStorage', { getItem: () => 'token' });

      expect(TestBed.runInInjectionContext(guard)).toBe(true);
    });

    it(`${name} sends a signed-out user to login`, () => {
      vi.stubGlobal('localStorage', { getItem: () => null });

      const result = TestBed.runInInjectionContext(guard) as UrlTree;

      expect(result.toString()).toBe('/login');
    });
  }
});
