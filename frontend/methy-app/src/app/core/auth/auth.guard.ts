import { inject } from '@angular/core';
import { CanActivateFn } from '@angular/router';
import { SessionService } from './session.service';

/** Lets signed-in users through. Others go to sign in, and then come back to the page. */
export const signedInGuard: CanActivateFn = async (_route, state) => {
  const sessions = inject(SessionService);
  const session = await sessions.load();
  if (session.isSignedIn) {
    return true;
  }

  sessions.signIn(state.url);
  return false;
};
