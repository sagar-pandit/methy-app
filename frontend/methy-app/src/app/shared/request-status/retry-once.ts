import { HttpErrorResponse } from '@angular/common/http';
import { ResourceStatus, Signal, computed, effect, signal } from '@angular/core';

/** The gateway's window, for a "too many requests" answer that does not say how long to wait. */
const DEFAULT_WAIT_SECONDS = 60;

interface Reloadable {
  readonly status: Signal<ResourceStatus>;
  readonly error: Signal<Error | undefined>;
  reload(): boolean;
}

/**
 * Loads a resource again, once, after the wait that a 429 answer asks for. A success allows
 * another retry. Call it where `inject` works, such as in a field of a page.
 *
 * Returns the seconds it is waiting, or nothing when it will not try again by itself.
 */
export function retryOnce(resource: Reloadable): Signal<number | undefined> {
  const used = signal(false);
  const wait = computed(() => (used() ? undefined : secondsToWait(resource.error())));

  effect((onCleanup) => {
    if (resource.status() === 'resolved') {
      used.set(false);
    }
    const seconds = wait();
    if (seconds === undefined) {
      return;
    }
    const timer = setTimeout(() => {
      used.set(true);
      resource.reload();
    }, seconds * 1000);
    // Runs when the request changes, and when the page is left.
    onCleanup(() => clearTimeout(timer));
  });

  return wait;
}

function secondsToWait(error: Error | undefined): number | undefined {
  if (!(error instanceof HttpErrorResponse) || error.status !== 429) {
    return undefined;
  }
  const seconds = Number(error.headers.get('Retry-After'));
  return seconds > 0 ? seconds : DEFAULT_WAIT_SECONDS;
}
