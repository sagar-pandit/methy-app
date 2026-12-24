// The shapes in api/gateway.openapi.yml.

export interface RestaurantSummary {
  id: string;
  name: string;
  cuisine: string;
  isOpen: boolean;
}

export interface RestaurantPage {
  items: RestaurantSummary[];
  page: number;
  pageSize: number;
  totalCount: number;
}
