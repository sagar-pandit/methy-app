export type Role = 'customer' | 'restaurant-staff' | 'driver' | 'admin';

/** The answer of `GET /api/v1/session`. The name and roles come only when someone is signed in. */
export interface Session {
  isSignedIn: boolean;
  /** The gateway cannot tell for now, because sessions cannot be reached. Set by the app itself. */
  isUnavailable?: boolean;
  name?: string;
  roles?: Role[];
}
