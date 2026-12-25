// The shapes in api/gateway.openapi.yml.

export const MAX_OF_ONE_ITEM = 20;
export const MAX_ITEMS = 50;

export interface DeliveryDetails {
  addressLine: string;
  city: string;
  pincode: string;
  phone: string;
}

export interface BasketItem {
  itemId: string;
  name: string;
  /** In Indian Rupees, as the menu says now. */
  price: number;
  quantity: number;
  lineTotal: number;
  status: 'available' | 'unavailable' | 'removed';
}

export interface Basket {
  restaurantId: string | null;
  restaurantName: string | null;
  isOpen: boolean;
  items: BasketItem[];
  total: number;
  /** Where food was delivered last time, if anywhere. */
  deliveryDetails: DeliveryDetails | null;
}
