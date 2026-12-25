import { Routes } from '@angular/router';
import { roleGuard, signedInGuard } from './core/auth/auth.guard';

export const routes: Routes = [
  {
    path: 'restaurants',
    loadComponent: () =>
      import('./features/restaurants/restaurants.page').then((m) => m.RestaurantsPage),
  },
  {
    path: 'restaurants/:id',
    loadComponent: () =>
      import('./features/restaurants/restaurant.page').then((m) => m.RestaurantDetailsPage),
  },
  {
    path: 'basket',
    canActivate: [roleGuard('customer')],
    loadComponent: () => import('./features/basket/basket.page').then((m) => m.BasketPage),
  },
  {
    path: 'checkout',
    canActivate: [roleGuard('customer')],
    loadComponent: () => import('./features/checkout/checkout.page').then((m) => m.CheckoutPage),
  },
  {
    path: 'orders/:id',
    canActivate: [roleGuard('customer')],
    loadComponent: () => import('./features/orders/order.page').then((m) => m.OrderDetailsPage),
  },
  {
    path: 'orders',
    canActivate: [roleGuard('customer')],
    loadComponent: () => import('./features/orders/orders.page').then((m) => m.OrdersPage),
  },
  {
    path: 'delivery',
    canActivate: [roleGuard('driver')],
    loadComponent: () => import('./features/delivery/delivery.page').then((m) => m.DeliveryPage),
  },
  {
    path: 'admin',
    canActivate: [roleGuard('admin')],
    loadComponent: () => import('./features/admin/admin.page').then((m) => m.AdminPage),
  },
  {
    path: 'profile',
    canActivate: [signedInGuard],
    loadComponent: () => import('./features/profile/profile.page').then((m) => m.ProfilePage),
  },
  {
    path: 'no-access',
    loadComponent: () => import('./shared/no-access/no-access.page').then((m) => m.NoAccessPage),
  },
  {
    path: 'sign-in-problem',
    loadComponent: () =>
      import('./shared/sign-in-problem/sign-in-problem.page').then((m) => m.SignInProblemPage),
  },
  {
    path: '',
    pathMatch: 'full',
    redirectTo: 'restaurants',
  },
];
