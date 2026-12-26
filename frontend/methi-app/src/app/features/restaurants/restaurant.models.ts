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

export interface OpeningPeriod {
  day: 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday';
  /** A time of day, such as `18:30:00`. */
  opensAt: string;
  closesAt: string;
}

export interface MenuItem {
  id: string;
  name: string;
  description: string;
  /** In Indian Rupees. */
  price: number;
  isVegetarian: boolean;
  isAvailable: boolean;
}

export interface MenuSection {
  id: string;
  name: string;
  items: MenuItem[];
}

export interface Restaurant extends RestaurantSummary {
  address: { line: string; city: string; pincode: string };
  openingPeriods: OpeningPeriod[];
  menuSections: MenuSection[];
}
