import { CurrencyPipe } from '@angular/common';
import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { Component, effect, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatRadioModule } from '@angular/material/radio';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { RequestStatus } from '../../shared/request-status/request-status';
import { retryOnce } from '../../shared/request-status/retry-once';
import { Basket } from '../basket/basket.models';
import { BASKET_URL } from '../basket/basket.service';
import { Refusal, refusalFor } from './refusal';

/** The test payment methods of the pretend provider. */
export const PAYMENT_METHODS = [
  { token: 'tok_approve', name: 'Approves' },
  { token: 'tok_decline', name: 'Declines' },
  { token: 'tok_late', name: 'Answers late' },
  { token: 'tok_no_answer', name: 'Never answers' },
  { token: 'tok_capture_fail', name: 'Cannot be charged' },
  { token: 'tok_capture_late', name: 'Charged, answers late' },
  { token: 'tok_capture_silent', name: 'Charging never answers' },
];

function required(...validators: ReturnType<typeof Validators.pattern>[]) {
  return new FormControl('', {
    nonNullable: true,
    validators: [Validators.required, ...validators],
  });
}

@Component({
  selector: 'app-checkout-page',
  imports: [
    CurrencyPipe,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatRadioModule,
    ReactiveFormsModule,
    RequestStatus,
    RouterLink,
  ],
  templateUrl: './checkout.page.html',
  styleUrl: './checkout.page.scss',
})
export class CheckoutPage {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  protected readonly basket = httpResource<Basket>(() => BASKET_URL);
  protected readonly retryIn = retryOnce(this.basket);
  protected readonly methods = PAYMENT_METHODS;
  protected readonly refusal = signal<Refusal | undefined>(undefined);
  protected readonly busy = signal(false);
  protected readonly form = new FormGroup({
    addressLine: required(Validators.maxLength(200)),
    city: required(Validators.maxLength(100)),
    pincode: required(Validators.pattern(/^[1-9][0-9]{5}$/)),
    phone: required(Validators.pattern(/^[6-9][0-9]{9}$/)),
    paymentToken: new FormControl(PAYMENT_METHODS[0].token, { nonNullable: true }),
  });

  // One key for each thing asked for, so that sending it again never orders twice.
  private attempt = { body: '', key: '' };

  constructor() {
    effect(() => {
      const details = this.basket.hasValue() ? this.basket.value().deliveryDetails : null;
      if (details && this.form.pristine) {
        this.form.patchValue(details);
      }
    });
  }

  protected canOrder(basket: Basket): boolean {
    return basket.items.every((item) => item.status === 'available');
  }

  protected async placeOrder(basket: Basket): Promise<void> {
    this.form.markAllAsTouched();
    if (this.form.invalid || this.busy()) {
      return;
    }

    this.busy.set(true);
    this.refusal.set(undefined);
    try {
      const order = await this.send(basket);
      await this.router.navigate(['/orders', order.id]);
    } catch (error) {
      this.refuse(error as HttpErrorResponse);
    } finally {
      this.busy.set(false);
    }
  }

  private send(basket: Basket): Promise<{ id: string }> {
    const { paymentToken, ...delivery } = this.form.getRawValue();
    const request = {
      restaurantId: basket.restaurantId,
      // What the customer is looking at. The server refuses it if anything has changed.
      items: basket.items.map(({ itemId, quantity, price }) => ({ itemId, quantity, price })),
      delivery,
      paymentToken,
    };
    const body = JSON.stringify(request);
    if (body !== this.attempt.body) {
      this.attempt = { body, key: crypto.randomUUID() };
    }

    const headers = { 'Idempotency-Key': this.attempt.key };
    return firstValueFrom(this.http.post<{ id: string }>('/api/v1/orders', request, { headers }));
  }

  private refuse(error: HttpErrorResponse): void {
    this.refusal.set(refusalFor(error));
    if (error.status === 409) {
      // Something has changed: show the basket as it is now.
      this.basket.reload();
    }
  }
}
