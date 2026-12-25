import { Role } from '../../core/auth/session.models';

/** The answer of `GET /api/v1/me`. */
export interface Account {
  name: string;
  email: string;
  roles: Role[];
}
