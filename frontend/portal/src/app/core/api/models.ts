/** Shapes of the backend API (camelCase JSON). Keep in step with the C# DTOs. */

export interface Me {
  id: string;
  userName: string;
  displayName: string;
  displayNameAr?: string | null;
  email?: string | null;
  department?: string | null;
  roles: string[];
  permissions: string[];
  amr: string[];
  provider: string;
  twoFactorEnabled: boolean;
}

export interface SignInResponse {
  status: 'Succeeded' | 'CodeRequired' | 'PasswordChangeRequired' | 'TwoFactorRequired' | 'TwoFactorEnrollmentRequired';
  stepToken?: string;
  accessToken?: string;
  accessTokenExpiresAt?: string;
  user?: Me;
  browserBindCode?: string;
  codeDestination?: string;
  authenticatorUri?: string;
  authenticatorKey?: string;
  recoveryCodes?: string[];
}

export interface SignInProvider {
  name: string;
  displayName: string;
  displayNameAr: string;
  sso: boolean;
  ssoBaseUrl?: string | null;
  ssoClientId?: string | null;
  external: boolean;
}

export interface ProvidersResponse {
  defaultProvider: string | null;
  providers: SignInProvider[];
  passwordPolicy: { minimumLength: number; requiredCharacterClasses: number; passwordHistory: number };
}

export interface ProblemDetails {
  title?: string;
  status?: number;
  code?: string;
  errors?: Record<string, string[]>;
}

export type RequestCategory = 'Access' | 'Hardware' | 'Software' | 'Data' | 'Other';
export type RequestPriority = 'Low' | 'Medium' | 'High' | 'Critical';
export type RequestStatus = 'Draft' | 'Submitted' | 'InProgress' | 'Completed' | 'Rejected';

export interface ServiceRequestInput {
  title: string;
  description?: string | null;
  category: RequestCategory | null;
  priority: RequestPriority | null;
  status?: RequestStatus | null;
  channel?: string | null;
  tags?: string[];
  dueDate?: string | null;
  estimatedCost?: number | null;
  progress?: number | null;
  notifyByEmail: boolean;
  contactEmail?: string | null;
  contactPhone?: string | null;
}

export interface ServiceRequest extends Omit<ServiceRequestInput, 'category' | 'priority' | 'status' | 'tags' | 'progress'> {
  id: string;
  reference: string;
  category: RequestCategory;
  priority: RequestPriority;
  status: RequestStatus;
  tags: string[];
  progress: number;
  requestedBy: string;
  createdAt: string;
  updatedAt?: string | null;
}

export interface CountItem {
  key: string;
  count: number;
}

export interface RequestStats {
  byStatus: CountItem[];
  byCategory: CountItem[];
  byPriority: CountItem[];
  perMonth: CountItem[];
  total: number;
  totalEstimatedCost: number;
}

export interface UserRow {
  id: string;
  userName: string;
  displayName: string;
  displayNameAr?: string | null;
  email?: string | null;
  department?: string | null;
  provider: string;
  roles: string[];
  isActive: boolean;
  createdAt: string;
  lastSignInAt?: string | null;
}

export interface RoleGrant {
  role: string;
  permissions: string[];
}

export interface Features {
  modules: string[];
  features: Record<string, { enabled: boolean; settings: Record<string, unknown> }>;
}

/** Every growing collection comes back as one page (?page=1&pageSize=20&sort=-createdAt). */
export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface PageQuery {
  page?: number;
  pageSize?: number;
  /** Field name; a leading '-' sorts descending. */
  sort?: string;
}

/** Turns a PrimeNG lazy-load event into a page query. */
export function toPageQuery(event: { first?: number | null; rows?: number | null; sortField?: string | string[] | null; sortOrder?: number | null }): PageQuery {
  const pageSize = event.rows ?? 10;
  const field = Array.isArray(event.sortField) ? event.sortField[0] : event.sortField;
  return {
    page: Math.floor((event.first ?? 0) / pageSize) + 1,
    pageSize,
    sort: field ? `${event.sortOrder === -1 ? '-' : ''}${field}` : undefined
  };
}
