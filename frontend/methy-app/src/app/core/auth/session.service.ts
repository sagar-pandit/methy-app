import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { BrowserLocation } from './browser-location';
import { Session } from './session.models';

/** Who is signed in. The gateway knows; the app only ever holds this description of it. */
@Injectable({ providedIn: 'root' })
export class SessionService {
  private readonly http = inject(HttpClient);
  private readonly location = inject(BrowserLocation);
  private readonly current = signal<Session | undefined>(undefined);
  private request?: Promise<Session>;

  /** The session, or nothing while the gateway is still being asked. */
  readonly session = this.current.asReadonly();

  /** Asks the gateway once. Later calls share the answer. */
  load(): Promise<Session> {
    return (this.request ??= this.ask());
  }

  /** Asks again, such as when the gateway refuses a request. */
  reload(): Promise<Session> {
    this.request = undefined;
    return this.load();
  }

  signIn(returnUrl = this.location.path()): void {
    this.leaveFor('/auth/login', returnUrl);
  }

  register(returnUrl = this.location.path()): void {
    this.leaveFor('/auth/register', returnUrl);
  }

  signOut(): void {
    this.location.submit('/auth/logout', {
      __RequestVerificationToken: this.location.cookie('XSRF-TOKEN') ?? '',
    });
  }

  private leaveFor(endpoint: string, returnUrl: string): void {
    this.location.assign(`${endpoint}?returnUrl=${encodeURIComponent(returnUrl)}`);
  }

  private async ask(): Promise<Session> {
    try {
      const session = await firstValueFrom(this.http.get<Session>('/api/v1/session'));
      this.current.set(session);
      return session;
    } catch (error) {
      // Not knowing counts as signed out, and the next call asks again.
      this.request = undefined;
      const unknown: Session = { isSignedIn: false };
      if (error instanceof HttpErrorResponse && error.status === 503) {
        unknown.isUnavailable = true;
      }

      this.current.set(unknown);
      return unknown;
    }
  }
}
