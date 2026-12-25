import { inject } from '@angular/core';
import { CanActivateFn, RedirectCommand, Router } from '@angular/router';
import { Role } from './session.models';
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

/**
 * Lets through users who have the role. Visitors are asked to sign in. Everyone else is told that
 * they have no access, with the address they asked for left in the address bar.
 */
export function roleGuard(role: Role): CanActivateFn {
  return async (_route, state) => {
    const sessions = inject(SessionService);
    const noAccess = inject(Router).parseUrl('/no-access');
    const session = await sessions.load();
    if (!session.isSignedIn) {
      sessions.signIn(state.url);
      return false;
    }

    return (
      !!session.roles?.includes(role) || new RedirectCommand(noAccess, { browserUrl: state.url })
    );
  };
}
