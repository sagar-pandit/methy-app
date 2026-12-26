import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

/** Shown to a signed-in user whose roles do not allow the page they asked for. */
@Component({
  selector: 'app-no-access-page',
  imports: [RouterLink],
  template: `
    <h2>No access</h2>
    <p>Your account does not have access to this page.</p>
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
export class NoAccessPage {}
