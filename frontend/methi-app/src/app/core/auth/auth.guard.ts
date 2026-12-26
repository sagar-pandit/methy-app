import { inject } from '@angular/core';
import { CanActivateFn, RedirectCommand, Router } from '@angular/router';
import { Role, Session } from './session.models';
import { SessionService } from './session.service';

/** Lets signed-in users through. Others go to sign in, and then come back to the page. */
export const signedInGuard: CanActivateFn = async (_route, state) => {
  const answer = await requireSession(state.url);
  return answer.session ? true : answer.refusal;
};

/**
 * Lets through users who have the role. Visitors are asked to sign in. Everyone else is told that
 * they have no access, with the address they asked for left in the address bar.
 */
export function roleGuard(role: Role): CanActivateFn {
  return async (_route, state) => {
    const noAccess = inject(Router).parseUrl('/no-access');
    const answer = await requireSession(state.url);
    if (!answer.session) {
      return answer.refusal;
    }

    return (
      !!answer.session.roles?.includes(role) ||
      new RedirectCommand(noAccess, { browserUrl: state.url })
    );
  };
}

type Answer = { session: Session } | { session: null; refusal: false | RedirectCommand };

/**
 * The session of a signed-in user. For anyone else, what the guard should answer: the sign-in page,
 * or the problem page while signing in is unavailable. Call it before the guard's first await.
 */
async function requireSession(url: string): Promise<Answer> {
  const sessions = inject(SessionService);
  const problem = inject(Router).parseUrl('/sign-in-problem');
  const session = await sessions.load();
  if (session.isSignedIn) {
    return { session };
  }

  if (session.isUnavailable) {
    return { session: null, refusal: new RedirectCommand(problem, { browserUrl: url }) };
  }

  sessions.signIn(url);
  return { session: null, refusal: false };
}
