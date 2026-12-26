// The shapes in api/gateway.openapi.yml.
import { DeliveryDetails } from '../basket/basket.models';

export type OrderStatus =
  'PendingPayment' | 'AwaitingRestaurant' | 'Capturing' | 'Preparing' | 'Ready' | 'Cancelled';

export type CancellationReason =
  | 'PaymentDeclined'
  | 'PaymentTimedOut'
  | 'RestaurantDidNotRespond'
  | 'RestaurantRejected'
  | 'PaymentCaptureFailed';

export interface OrderSummary {
  id: string;
  restaurantName: string;
  /** In Indian Rupees. */
  total: number;
  placedAt: string;
  status: OrderStatus;
}

export interface OrderPage {
  items: OrderSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface Order extends OrderSummary {
  items: { name: string; unitPrice: number; quantity: number }[];
  delivery: DeliveryDetails;
  cancellationReason: CancellationReason | null;
  /** True once any money held for a cancelled order has been released. */
  paymentReleased: boolean;
}

export const STATUS_WORDS: Record<OrderStatus, string> = {
  PendingPayment: 'Waiting for payment',
  AwaitingRestaurant: 'Waiting for restaurant',
  Capturing: 'Accepted, taking payment',
  Preparing: 'Being prepared',
  Ready: 'Ready',
  Cancelled: 'Cancelled',
};

export const REASON_WORDS: Record<CancellationReason, string> = {
  PaymentDeclined: 'Your payment was declined.',
  PaymentTimedOut: 'We got no answer about your payment in time.',
  RestaurantDidNotRespond: 'The restaurant did not respond in time.',
  RestaurantRejected: 'The restaurant could not take your order.',
  PaymentCaptureFailed: 'We could not take your payment.',
};
