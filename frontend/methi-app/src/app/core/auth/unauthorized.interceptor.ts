import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { tap } from 'rxjs';
import { SessionService } from './session.service';

/** A refused request may mean that the session has ended: then sign in, and come back here. */
export const unauthorizedInterceptor: HttpInterceptorFn = (request, next) => {
  const sessions = inject(SessionService);
  return next(request).pipe(
    tap({
      error: (error: HttpErrorResponse) => {
        // Asking about the session never needs a session, and must not ask again.
        if (error.status === 401 && request.url !== '/api/v1/session') {
          void signInIfEnded(sessions);
        }
      },
    }),
  );
};

async function signInIfEnded(sessions: SessionService): Promise<void> {
  const session = await sessions.reload();
  if (!session.isSignedIn && !session.isUnavailable) {
    sessions.signIn();
  }
}
