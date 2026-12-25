import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { Basket, MAX_ITEMS } from './basket.models';

export const BASKET_URL = '/api/v1/basket';

/** Reads and changes the signed-in customer's basket. Every change answers with the new basket. */
@Injectable({ providedIn: 'root' })
export class BasketService {
  private readonly http = inject(HttpClient);

  get(): Promise<Basket> {
    return firstValueFrom(this.http.get<Basket>(BASKET_URL));
  }

  /** `replaceBasket` empties a basket from another restaurant first. */
  set(itemId: string, quantity: number, replaceBasket = false): Promise<Basket> {
    const body = { quantity, replaceBasket };
    return firstValueFrom(this.http.put<Basket>(itemUrl(itemId), body));
  }

  remove(itemId: string): Promise<Basket> {
    return firstValueFrom(this.http.delete<Basket>(itemUrl(itemId)));
  }
}

function itemUrl(itemId: string): string {
  return `${BASKET_URL}/items/${encodeURIComponent(itemId)}`;
}

/** The `code` of a refusal, if the answer has one. */
export function problemCode(error: unknown): string | undefined {
  return error instanceof HttpErrorResponse ? error.error?.code : undefined;
}

/** Why a change to the basket did not happen, in words. */
export function basketMessage(error: unknown): string {
  switch (problemCode(error)) {
    case 'item-unavailable':
      return 'This item is not available.';
    case 'basket-full':
      return `A basket holds at most ${MAX_ITEMS} items.`;
    case 'basket-changed':
      return 'Your basket changed at the same time. Please try again.';
    default:
      return 'The basket could not be changed. Please try again.';
  }
}
