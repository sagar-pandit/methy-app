import { Component, computed, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { firstValueFrom } from 'rxjs';
import { SessionService } from '../../core/auth/session.service';
import { MAX_OF_ONE_ITEM } from './basket.models';
import { BasketService, basketMessage, problemCode } from './basket.service';
import { ReplaceBasketDialog } from './replace-basket.dialog';

/**
 * Puts one more of an item in the basket. Visitors are sent to sign in and back. Signed-in users
 * without the customer role see nothing.
 */
@Component({
  selector: 'app-add-to-basket',
  imports: [MatButtonModule],
  template: `
    @if (offered()) {
      <button
        mat-stroked-button
        type="button"
        [attr.aria-label]="'Add ' + name() + ' to basket'"
        [disabled]="busy()"
        (click)="add()"
      >
        Add to basket
      </button>
      <span role="status">{{ message() }}</span>
    }
  `,
  styles: 'span { margin-left: 0.75rem; }',
})
export class AddToBasket {
  readonly itemId = input.required<string>();
  readonly name = input.required<string>();

  private readonly sessions = inject(SessionService);
  private readonly basket = inject(BasketService);
  private readonly dialog = inject(MatDialog);

  protected readonly message = signal('');
  protected readonly busy = signal(false);
  protected readonly offered = computed(() => {
    const session = this.sessions.session();
    if (!session || session.isUnavailable) {
      return false;
    }
    return !session.isSignedIn || !!session.roles?.includes('customer');
  });

  protected async add(): Promise<void> {
    if (!this.sessions.session()?.isSignedIn) {
      this.sessions.signIn();
      return;
    }

    this.busy.set(true);
    this.message.set('');
    try {
      this.message.set(await this.addOne());
    } catch (error) {
      this.message.set(basketMessage(error));
    } finally {
      this.busy.set(false);
    }
  }

  // The basket is read first, because a change sets a quantity rather than adding to it.
  private async addOne(): Promise<string> {
    const current = await this.basket.get();
    const held = current.items.find((item) => item.itemId === this.itemId())?.quantity ?? 0;
    if (held >= MAX_OF_ONE_ITEM) {
      return `A basket holds at most ${MAX_OF_ONE_ITEM} of one item.`;
    }

    try {
      await this.basket.set(this.itemId(), held + 1);
    } catch (error) {
      if (problemCode(error) !== 'other-restaurant') {
        throw error;
      }
      if (!(await this.confirmReplace(current.restaurantName))) {
        return '';
      }
      await this.basket.set(this.itemId(), 1, true);
    }
    return `In your basket: ${held + 1}`;
  }

  private async confirmReplace(restaurant: string | null): Promise<boolean> {
    const dialog = this.dialog.open(ReplaceBasketDialog, { data: restaurant });
    return (await firstValueFrom(dialog.afterClosed())) === true;
  }
}
