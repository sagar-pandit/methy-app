import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { SessionService } from '../../core/auth/session.service';

/** Where the gateway and the app send a browser when signing in did not work. */
@Component({
  selector: 'app-sign-in-problem-page',
  imports: [MatButtonModule, RouterLink],
  template: `
    <h2>Sign-in problem</h2>
    <p>Sign-in is unavailable or did not work. You can still browse without it.</p>
    <p>
      <button mat-flat-button type="button" (click)="sessions.signIn('/restaurants')">
        Sign in again
      </button>
    </p>
    <p><a routerLink="/restaurants">See the restaurants</a></p>
  `,
  styles: `
    :host {
      display: block;
      max-width: 40rem;
      margin: 0 auto;
      padding: 1rem;
    }
  `,
})
export class SignInProblemPage {
  protected readonly sessions = inject(SessionService);
}
