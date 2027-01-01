import axios, { AxiosError, type InternalAxiosRequestConfig } from 'axios';
import type { AuthResponse } from '../types/api';

const baseURL = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.replace(/\/$/, '') || '';

let inMemoryAccessToken: string | null = null;
let isRefreshing = false;
let pendingQueue: Array<{
  resolve: (token: string) => void;
  reject: (reason: unknown) => void;
}> = [];
let onAuthCleared: (() => void) | null = null;
let onTokenRefreshed: ((auth: AuthResponse) => void) | null = null;

export function getAccessToken(): string | null {
  return inMemoryAccessToken;
}

export function setAccessToken(token: string | null): void {
  inMemoryAccessToken = token;
}

export function registerAuthCallbacks(callbacks: {
  onRefreshed: (auth: AuthResponse) => void;
  onCleared: () => void;
}): void {
  onTokenRefreshed = callbacks.onRefreshed;
  onAuthCleared = callbacks.onCleared;
}

export const api = axios.create({
  baseURL,
  withCredentials: true,
  headers: {
    'Content-Type': 'application/json',
  },
});

const refreshClient = axios.create({
  baseURL,
  withCredentials: true,
});

function drainQueue(error: unknown, token: string | null): void {
  pendingQueue.forEach((entry) => {
    if (error || !token) {
      entry.reject(error ?? new Error('Token refresh failed'));
    } else {
      entry.resolve(token);
    }
  });
  pendingQueue = [];
}

api.interceptors.request.use((config: InternalAxiosRequestConfig) => {
  if (inMemoryAccessToken && config.headers) {
    config.headers.Authorization = `Bearer ${inMemoryAccessToken}`;
  }
  return config;
});

interface RetryableConfig extends InternalAxiosRequestConfig {
  _retry?: boolean;
}

api.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    const originalRequest = error.config as RetryableConfig | undefined;
    const status = error.response?.status;
    const url = originalRequest?.url ?? '';

    const isAuthEndpoint =
      url.includes('/api/auth/login') ||
      url.includes('/api/auth/register') ||
      url.includes('/api/auth/refresh') ||
      url.includes('/api/auth/logout');

    if (status !== 401 || !originalRequest || originalRequest._retry || isAuthEndpoint) {
      return Promise.reject(error);
    }

    if (isRefreshing) {
      return new Promise<string>((resolve, reject) => {
        pendingQueue.push({ resolve, reject });
      }).then((newToken) => {
        originalRequest._retry = true;
        originalRequest.headers.Authorization = `Bearer ${newToken}`;
        return api(originalRequest);
      });
    }

    originalRequest._retry = true;
    isRefreshing = true;

    try {
      const { data } = await refreshClient.post<AuthResponse>('/api/auth/refresh');
      inMemoryAccessToken = data.accessToken;
      onTokenRefreshed?.(data);
      drainQueue(null, data.accessToken);
      originalRequest.headers.Authorization = `Bearer ${data.accessToken}`;
      return api(originalRequest);
    } catch (refreshError) {
      inMemoryAccessToken = null;
      drainQueue(refreshError, null);
      onAuthCleared?.();
      return Promise.reject(refreshError);
    } finally {
      isRefreshing = false;
    }
  },
);

export async function silentRefresh(): Promise<AuthResponse | null> {
  try {
    const { data } = await refreshClient.post<AuthResponse>('/api/auth/refresh');
    inMemoryAccessToken = data.accessToken;
    return data;
  } catch {
    inMemoryAccessToken = null;
    return null;
  }
}

export function getApiUrl(path: string): string {
  return `${baseURL}${path}`;
}
