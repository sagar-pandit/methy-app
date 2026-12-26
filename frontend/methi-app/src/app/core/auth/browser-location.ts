import { DOCUMENT, Injectable, inject } from '@angular/core';

/**
 * Signing in and out leave the app for the gateway and Keycloak, so they need the browser itself.
 * Tests replace this, to see where the browser would have gone.
 */
@Injectable({ providedIn: 'root' })
export class BrowserLocation {
  private readonly document = inject(DOCUMENT);

  /** The path and query of the page, such as `/restaurants?page=2`. */
  path(): string {
    const { pathname, search } = this.document.location;
    return pathname + search;
  }

  assign(url: string): void {
    this.document.location.assign(url);
  }

  /** The value of a cookie that scripts may read. */
  cookie(name: string): string | undefined {
    const pair = this.document.cookie.split('; ').find((entry) => entry.startsWith(`${name}=`));
    return pair && decodeURIComponent(pair.slice(name.length + 1));
  }

  /** Sends a form, as a page without scripts would, so that the browser follows the redirects. */
  submit(action: string, fields: Record<string, string>): void {
    const form = this.document.createElement('form');
    form.method = 'post';
    form.action = action;
    for (const [name, value] of Object.entries(fields)) {
      const input = this.document.createElement('input');
      input.type = 'hidden';
      input.name = name;
      input.value = value;
      form.append(input);
    }
    this.document.body.append(form);
    form.submit();
  }
}
