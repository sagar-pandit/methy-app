import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { authInterceptor } from './auth.interceptor';

describe('authInterceptor', () => {
  beforeEach(() =>
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    }),
  );

  afterEach(() => vi.unstubAllGlobals());

  function sentAuthorization(token: string | null): string | null {
    vi.stubGlobal('localStorage', { getItem: () => token });
    TestBed.inject(HttpClient).get('/api/orders').subscribe();
    const call = TestBed.inject(HttpTestingController).expectOne('/api/orders');
    call.flush([]);
    return call.request.headers.get('Authorization');
  }

  it('adds the token when signed in', () => {
    expect(sentAuthorization('token')).toBe('Bearer token');
  });

  it('sends no token when signed out', () => {
    expect(sentAuthorization(null)).toBeNull();
  });
});
