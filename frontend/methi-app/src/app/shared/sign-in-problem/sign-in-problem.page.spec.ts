import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { SessionService } from '../../core/auth/session.service';
import { SignInProblemPage } from './sign-in-problem.page';

describe('SignInProblemPage', () => {
  const sessions = { signIn: vi.fn() };

  it('says what happened and offers to sign in again, ending on the restaurants', async () => {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), { provide: SessionService, useValue: sessions }],
    });

    const fixture = TestBed.createComponent(SignInProblemPage);
    await fixture.whenStable();

    const element = fixture.nativeElement as HTMLElement;
    expect(element.querySelector('h2')?.textContent).toBe('Sign-in problem');
    expect(element.textContent).toContain('Sign-in is unavailable or did not work.');
    expect(element.querySelector('a')?.getAttribute('href')).toBe('/restaurants');
    element.querySelector('button')!.click();
    expect(sessions.signIn).toHaveBeenCalledWith('/restaurants');
  });
});
