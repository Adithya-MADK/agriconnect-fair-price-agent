export type DataSource = 'dambulla_dec_live' | 'offline_estimate' | 'api_fallback';
export type Role = 'Farmer' | 'Officer';

export interface AuthUser {
  token: string;
  userId: string;
  fullName: string;
  role: Role;
}

export interface ReferenceItem {
  id: string;
  name: string;
}

export interface PriceEstimate {
  suggestedPriceMin: number;
  suggestedPriceMax: number;
  averagePrice: number;
  confidence: number;
  reasoningSummary: string;
  benchmarkWholesale: number;
  change24h: number | null;
  trend: 'rising' | 'falling' | 'stable' | 'unknown';
  dataSource: DataSource;
}

export interface TodayPriceItem extends PriceEstimate {
  cropId: string;
  name: string;
  category: string;
  unit: string;
  region: string;
  grade: string;
  imageUrl: string | null;
}

export interface PriceSuggestion {
  id: string;
  suggestedPriceMin: number;
  suggestedPriceMax: number;
  confidence: number;
  reasoningSummary: string;
  status: 'Proposed' | 'Approved' | 'Rejected';
  autoRejectedByValidation: boolean;
  validationSummary: string | null;
  checkpointName: string;
  escalationReasons: string[];
  dataSource: DataSource;
  officerNote: string | null;
}

export interface Listing {
  id: string;
  cropName: string;
  regionName: string;
  farmerName: string;
  quantity: number;
  unit: string;
  claimedGrade: string;
  status: 'PendingApproval' | 'Published' | 'Rejected';
  minPrice: number | null;
  approvedPriceMin: number | null;
  approvedPriceMax: number | null;
  priceSuggestion: PriceSuggestion | null;
}

export interface NewListing {
  cropId: string;
  regionId: string;
  quantity: number;
  claimedGrade: string;
  minPrice: number | null;
}

const USER_KEY = 'fairprice.user';

export const session = {
  get(): AuthUser | null {
    const raw = sessionStorage.getItem(USER_KEY);
    return raw ? (JSON.parse(raw) as AuthUser) : null;
  },
  set(user: AuthUser | null) {
    if (user) sessionStorage.setItem(USER_KEY, JSON.stringify(user));
    else sessionStorage.removeItem(USER_KEY);
  },
};

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const token = session.get()?.token;
  const response = await fetch(`/api${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
  });

  if (!response.ok) {
    // An expired token: sign out and show the login page again.
    if (response.status === 401 && token) {
      session.set(null);
      window.location.reload();
    }
    const body = await response.json().catch(() => null);
    throw new Error(body?.error ?? body?.title ?? `Request failed (${response.status})`);
  }
  return response.json() as Promise<T>;
}

const post = <T>(path: string, body: unknown) => request<T>(path, { method: 'POST', body: JSON.stringify(body) });

export const api = {
  login: (email: string, password: string) => post<AuthUser>('/auth/login', { email, password }),
  getCrops: () => request<ReferenceItem[]>('/reference/crops'),
  getRegions: () => request<ReferenceItem[]>('/reference/regions'),

  getTodayPrices: (region: string, grade: string) =>
    request<{ items: TodayPriceItem[] }>(`/prices/today?${new URLSearchParams({ region, grade })}`),

  getQuickPriceEstimate: (q: { cropId: string; regionId: string; quantity: number; grade: string }) =>
    request<PriceEstimate>(
      `/prices/estimate?${new URLSearchParams({ ...q, quantity: String(q.quantity) })}`,
    ),

  createListing: (listing: NewListing) => post<Listing>('/listings', listing),
  getMyListings: () => request<Listing[]>('/listings/mine'),
  requestProposal: (listingId: string) => post<Listing>('/price-proposals', { listingId }),

  getPendingProposals: () => request<Listing[]>('/price-proposals?status=Proposed'),
  approveProposal: (id: string, note: string) => post<Listing>(`/price-proposals/${id}/approve`, { note }),
  rejectProposal: (id: string, note: string) => post<Listing>(`/price-proposals/${id}/reject`, { note }),
};
