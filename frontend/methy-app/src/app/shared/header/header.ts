import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatToolbarModule } from '@angular/material/toolbar';
import { RouterLink } from '@angular/router';
import { SessionService } from '../../core/auth/session.service';

/** The top of every page: where to go, and whether you are signed in. */
@Component({
  selector: 'app-header',
  imports: [MatButtonModule, MatToolbarModule, RouterLink],
  templateUrl: './header.html',
  styleUrl: './header.scss',
})
export class Header {
  protected readonly sessions = inject(SessionService);

  constructor() {
    // The page does not wait for this.
    void this.sessions.load();
  }
}
