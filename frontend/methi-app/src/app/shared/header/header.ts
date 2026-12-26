import { Component, inject, OnInit } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatToolbarModule } from '@angular/material/toolbar';
import { RouterLink } from '@angular/router';
import { Role } from '../../core/auth/session.models';
import { SessionService } from '../../core/auth/session.service';

// The areas that only one role may open, in the order the header lists them.
const areas: { path: string; name: string; role: Role }[] = [
  { path: '/basket', name: 'Basket', role: 'customer' },
  { path: '/orders', name: 'Orders', role: 'customer' },
  { path: '/delivery', name: 'Delivery', role: 'driver' },
  { path: '/admin', name: 'Admin', role: 'admin' },
];

/** The top of every page: where to go, and whether you are signed in. */
@Component({
  selector: 'app-header',
  imports: [MatButtonModule, MatToolbarModule, RouterLink],
  templateUrl: './header.html',
  styleUrl: './header.scss',
})
export class Header implements OnInit {
  protected readonly sessions = inject(SessionService);
  protected readonly areas = areas;

  ngOnInit(): void {
    // The page does not wait for this.
    void this.sessions.load();
  }
}
