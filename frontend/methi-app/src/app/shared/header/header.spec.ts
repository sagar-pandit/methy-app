import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Role, Session } from '../../core/auth/session.models';
import { SessionService } from '../../core/auth/session.service';
import { Header } from './header';

describe('Header', () => {
  const current = signal<Session | undefined>(undefined);
  const sessions = {
    session: current,
    load: vi.fn(),
    signIn: vi.fn(),
    register: vi.fn(),
    signOut: vi.fn(),
  };

  beforeEach(() => {
    vi.clearAllMocks();
    current.set(undefined);
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: SessionService, useValue: sessions }],
    });
  });

  async function show(session?: Session) {
    current.set(session);
    const fixture = TestBed.createComponent(Header);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function actions(element: HTMLElement) {
    const controls = Array.from(element.querySelectorAll<HTMLElement>('nav a, nav button'));
    return controls.map((control) => control.textContent?.trim());
  }

  it('shows the name and the restaurant link while the session is loading', async () => {
    const element = await show();

    expect(element.querySelector('img')?.alt).toBe('Methi home');
    expect(actions(element)).toEqual(['Restaurants']);
    expect(sessions.load).toHaveBeenCalled();
  });

  it('links the logo to the home page', async () => {
    const element = await show();
    const home = element.querySelector('a[href="/"]')!;

    expect(home.querySelector('img')?.getAttribute('src')).toBe('/methi/logo.svg');
  });

  it('says that sign-in is unavailable, and keeps the way to the restaurants', async () => {
    const element = await show({ isSignedIn: false, isUnavailable: true });

    expect(actions(element)).toEqual(['Restaurants']);
    expect(element.querySelector('nav')?.textContent).toContain('Sign-in unavailable');
  });

  it('offers a visitor to sign in or create an account', async () => {
    const element = await show({ isSignedIn: false });

    expect(actions(element)).toEqual(['Restaurants', 'Sign in', 'Create account']);
    const [signIn, register] = Array.from(element.querySelectorAll('button'));
    signIn.click();
    expect(sessions.signIn).toHaveBeenCalled();
    register.click();
    expect(sessions.register).toHaveBeenCalled();
  });

  it('shows the name of a signed-in user, linked to the account, and offers to sign out', async () => {
    const element = await show({ isSignedIn: true, name: 'Asha Rao', roles: ['customer'] });

    expect(actions(element)).toEqual(['Restaurants', 'Asha Rao', 'Basket', 'Orders', 'Sign out']);
    expect(element.querySelector('a[href="/profile"]')?.textContent?.trim()).toBe('Asha Rao');
    element.querySelector('button')!.click();
    expect(sessions.signOut).toHaveBeenCalled();
  });

  it.each<[Role[], string[]]>([
    [['customer'], ['Basket', 'Orders']],
    [['restaurant-staff'], []],
    [['driver'], ['Delivery']],
    [['admin'], ['Admin']],
    [
      ['customer', 'driver'],
      ['Basket', 'Orders', 'Delivery'],
    ],
  ])('links only to what %s may open', async (roles, links) => {
    const element = await show({ isSignedIn: true, name: 'Asha Rao', roles });

    expect(actions(element)).toEqual(['Restaurants', 'Asha Rao', ...links, 'Sign out']);
  });
});
