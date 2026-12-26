import { HttpErrorResponse } from '@angular/common/http';

export interface RefusedItem {
  itemId: string;
  name: string;
  oldPrice?: number;
  newPrice?: number;
}

/** Why an order was not placed, in words, with the items it is about. */
export interface Refusal {
  message: string;
  items: RefusedItem[];
}

const MESSAGES: Record<string, string> = {
  'basket-empty': 'Your basket is empty.',
  'basket-changed': 'Your basket has changed. Check it and place the order again.',
  'menu-not-ready': 'The menu is not ready yet. Try again shortly.',
  'restaurant-unavailable': 'This restaurant is no longer taking orders.',
  'restaurant-closed': 'This restaurant is closed now. Your basket is kept.',
  'item-unavailable': 'These are not available now. Remove them from your basket:',
  'price-changed': 'Prices have changed. Check the new total and place the order again.',
  'key-reused': 'Check your order and press Place order again.',
};

export function refusalFor({ status, error }: HttpErrorResponse): Refusal {
  if (error?.code === 'delivery-city-mismatch') {
    return {
      message: `This restaurant delivers only in ${error.city}. Change the delivery city.`,
      items: [],
    };
  }

  const known = MESSAGES[error?.code];
  if (known) {
    return { message: known, items: error.items ?? [] };
  }

  if (status === 400) {
    return { message: 'Check your details and try again.', items: [] };
  }

  // The order may have been taken. Sending the same request again cannot take it twice.
  return {
    message: 'We could not confirm your order. Press Place order again; you will not order twice.',
    items: [],
  };
}
