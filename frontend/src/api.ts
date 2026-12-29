import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios';

// An empty VITE_API_BASE_URL (the variable is unset in CI) must fall back to the local API —
// otherwise axios uses '' and posts to the static host, which answers 405 Method Not Allowed.
const configuredBase = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.trim();
export const API_BASE: string = configuredBase ? configuredBase.replace(/\/$/, '') : 'http://localhost:5080';

export const api = axios.create({ baseURL: API_BASE });

const ACCESS_KEY = 'pf_access_token';
const REFRESH_KEY = 'pf_refresh_token';

/** Fired when the session can no longer be refreshed, so the UI can return to the login screen. */
export const SESSION_EXPIRED_EVENT = 'pf:session-expired';
/** Email kept on the device when "Remember me" is ticked. Never a password or token. */
export const REMEMBERED_EMAIL_KEY = 'pf_remembered_email';

export function getAccessToken(): string | null { return sessionStorage.getItem(ACCESS_KEY); }

/** The refresh token lives in localStorage only when "Remember me" was ticked. */
export function getRefreshToken(): string | null {
  return localStorage.getItem(REFRESH_KEY) ?? sessionStorage.getItem(REFRESH_KEY);
}

export function setTokens(access: string, refresh: string, remember = true) {
  sessionStorage.setItem(ACCESS_KEY, access);
  if (remember) {
    localStorage.setItem(REFRESH_KEY, refresh);
    sessionStorage.removeItem(REFRESH_KEY);
  } else {
    sessionStorage.setItem(REFRESH_KEY, refresh);
    localStorage.removeItem(REFRESH_KEY);
  }
}

export function clearTokens() {
  sessionStorage.removeItem(ACCESS_KEY);
  sessionStorage.removeItem(REFRESH_KEY);
  localStorage.removeItem(REFRESH_KEY);
}

api.interceptors.request.use((config) => {
  const token = getAccessToken();
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

let refreshInFlight: Promise<string | null> | null = null;

async function refreshAccessToken(): Promise<string | null> {
  const refresh = getRefreshToken();
  if (!refresh) return null;

  const remember = localStorage.getItem(REFRESH_KEY) !== null;
  const { data } = await axios.post(`${API_BASE}/api/auth/refresh`, { refreshToken: refresh });
  setTokens(data.accessToken, data.refreshToken, remember);
  return data.accessToken as string;
}

api.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const original = error.config as (InternalAxiosRequestConfig & { _retry?: boolean }) | undefined;

    if (error.response?.status === 401 && original && !original._retry && getRefreshToken()) {
      original._retry = true;
      try {
        refreshInFlight ??= refreshAccessToken().finally(() => { refreshInFlight = null; });
        const token = await refreshInFlight;
        if (!token) throw error;
        original.headers.Authorization = `Bearer ${token}`;
        return api(original);
      } catch {
        clearTokens();
        window.dispatchEvent(new Event(SESSION_EXPIRED_EVENT));
      }
    }
    return Promise.reject(error);
  }
);

export function errorMessage(error: unknown, fallback = 'Something went wrong.'): string {
  const axiosError = error as AxiosError<{ message?: string }>;
  return axiosError?.response?.data?.message ?? axiosError?.message ?? fallback;
}

// ---- Types -------------------------------------------------------------------------------

export type Profile = {
  id: string; email: string; fullName: string; tenantId: string | null; tenantName: string | null;
  branchId: string | null; departmentId: string | null; roles: string[]; permissions: string[];
  mfaEnabled: boolean; mfaRequired: boolean;
};

export type Paged<T> = { items: T[]; total: number; page: number; pageSize: number };

export type Customer = {
  id: string; code: string; name: string; contactPerson?: string | null; email?: string | null; phone?: string | null;
  addressLine?: string | null; city?: string | null; state?: string | null; postalCode?: string | null;
  country?: string | null; gstin?: string | null; notes?: string | null; status: string; createdAtUtc: string;
};

export type PurchaseOrder = {
  id: string; poNumber: string; projectName: string; customerId: string; customerName?: string | null;
  currency: string; quantity: number; poDate: string; deliveryDate?: string | null; value: number;
  approvalStatus: string; confirmationStatus: string; currentRevision: number;
};

export type Project = {
  id: string; code: string; name: string; customerId: string; branchId: string; managerId?: string | null;
  startDate: string; expectedCompletionDate: string; actualCompletionDate?: string | null;
  quantity: number; value: number; priority: string; status: string; progressPercent: number;
};

export type ProjectStage = {
  id: string; name: string; sequence: number; status: string; progressPercent: number;
  assigneeId?: string | null; assigneeName?: string | null; startDate?: string | null;
  targetDate?: string | null; actualCompletionDate?: string | null; remarks?: string | null;
  requiresApproval: boolean; approvalGranted: boolean; departmentId?: string | null;
  dependsOn?: string[];
};

export type Material = {
  id: string; code: string; name: string; category: string; unit: string; availableQuantity: number;
  reservedQuantity: number; minimumStock: number; warehouse?: string | null; supplierName?: string | null; unitCost: number;
};

export type Invoice = {
  id: string; invoiceNumber: string; projectId: string; customerId: string; invoiceDate: string;
  dueDate?: string | null; currency: string; subTotal: number; taxPercent: number; taxAmount: number;
  totalAmount: number; amountPaid: number; paymentStatus: string;
};

export type Dispatch = {
  id: string; dispatchNumber: string; projectId: string; customerId: string; quantity: number;
  dispatchDate: string; transportMode?: string | null; vehicleNumber?: string | null;
  trackingNumber?: string | null; deliveryStatus: string;
};

export type AppUser = {
  id: string; email: string; fullName: string; branchId?: string | null; departmentId?: string | null;
  isActive: boolean; roles: string[]; createdAtUtc: string; lastLoginAtUtc?: string | null;
};

export type Company = {
  id: string; name: string; code: string; contactEmail?: string | null; contactPhone?: string | null;
  country?: string | null; gstin?: string | null; subscriptionPlan: string; isActive: boolean;
  isSuspended: boolean; createdAtUtc: string; userCount: number; projectCount: number;
  seatLimit?: number | null; subscriptionExpiresAtUtc?: string | null; enabledModules?: string | null;
  adminUserId?: string | null;
};

export type AuditLog = {
  id: number; tenantId?: string | null; userId?: string | null; username?: string | null; actionType: string;
  entityName: string; entityId?: string | null; oldValuesJson?: string | null; newValuesJson?: string | null;
  timestampUtc: string; source: string; ipAddress?: string | null;
};

export type NotificationItem = {
  id: number; title: string; message: string; link?: string | null; isRead: boolean; createdAtUtc: string;
};
