import axios from 'axios';
import { ENV } from '@/config/env';

const TOKEN_STORAGE_KEY = 'sporthub_access_token';
const REFRESH_TOKEN_STORAGE_KEY = 'sporthub_refresh_token';
const USER_STORAGE_KEY = 'sporthub_current_user';

export const storage = {
  getToken: () => localStorage.getItem(TOKEN_STORAGE_KEY),
  setToken: (token) => localStorage.setItem(TOKEN_STORAGE_KEY, token),
  clearToken: () => localStorage.removeItem(TOKEN_STORAGE_KEY),
  getRefreshToken: () => localStorage.getItem(REFRESH_TOKEN_STORAGE_KEY),
  setRefreshToken: (token) => localStorage.setItem(REFRESH_TOKEN_STORAGE_KEY, token),
  clearRefreshToken: () => localStorage.removeItem(REFRESH_TOKEN_STORAGE_KEY),
  getUser: () => {
    try {
      const raw = localStorage.getItem(USER_STORAGE_KEY);
      return raw ? JSON.parse(raw) : null;
    } catch {
      return null;
    }
  },
  setUser: (user) => localStorage.setItem(USER_STORAGE_KEY, JSON.stringify(user)),
  clearUser: () => localStorage.removeItem(USER_STORAGE_KEY),
  clearAll: () => {
    localStorage.removeItem(TOKEN_STORAGE_KEY);
    localStorage.removeItem(REFRESH_TOKEN_STORAGE_KEY);
    localStorage.removeItem(USER_STORAGE_KEY);
  },
};

/**
 * Tạo Idempotency-Key chuẩn UUID v4 cho các endpoint POST có hỗ trợ retry ở Backend .NET
 */
export function createIdempotencyKey(prefix = 'fe') {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return `${prefix}-${crypto.randomUUID()}`;
  }
  return `${prefix}-${Date.now()}-${Math.random().toString(36).slice(2, 11)}`;
}

/**
 * Giải nén envelope chuẩn của BE: { success, message, data, meta, errors }
 */
export function unwrapData(payload) {
  if (payload && typeof payload === 'object' && 'data' in payload && 'success' in payload) {
    return payload.data;
  }
  return payload;
}

export function unwrapList(payload) {
  const data = unwrapData(payload);
  if (Array.isArray(data)) return data;
  if (data && Array.isArray(data.items)) return data.items;
  return [];
}

const ERROR_CODE_MESSAGES = {
  INVALID_CREDENTIALS: 'Email/tên đăng nhập hoặc mật khẩu không chính xác.',
  ACCOUNT_LOCKED: 'Tài khoản đang bị tạm khóa. Vui lòng thử lại sau.',
  ACCOUNT_DISABLED: 'Tài khoản đã bị vô hiệu hóa.',
  TOKEN_EXPIRED: 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.',
  FORBIDDEN: 'Bạn không có quyền thực hiện thao tác này.',
  VALIDATION_ERROR: 'Dữ liệu nhập chưa hợp lệ. Vui lòng kiểm tra lại.',
  REGISTER_EMAIL_TAKEN: 'Email này đã được đăng ký.',
  REGISTER_PHONE_TAKEN: 'Số điện thoại này đã được sử dụng.',
};

function extractProblemMessage(error) {
  const data = error?.response?.data;
  if (data && typeof data === 'object') {
    if (data.code && ERROR_CODE_MESSAGES[data.code]) {
      return ERROR_CODE_MESSAGES[data.code];
    }
    if (data.errors && typeof data.errors === 'object') {
      const firstErr = Object.values(data.errors).flat().find(Boolean);
      if (firstErr) return String(firstErr);
    }
    if (data.detail) return data.detail;
    if (data.message) return data.message;
    if (data.title) return data.title;
  }
  if (error?.code === 'ERR_NETWORK') {
    return `Không kết nối được tới máy chủ Backend (${ENV.API_BASE_URL}).`;
  }
  return error?.message || 'Đã xảy ra lỗi kết nối máy chủ.';
}

const axiosClient = axios.create({
  baseURL: ENV.API_BASE_URL,
  timeout: 15000,
  headers: {
    'Content-Type': 'application/json',
  },
});

axiosClient.interceptors.request.use(
  (config) => {
    const token = storage.getToken();
    if (token) {
      config.headers.Authorization = `Bearer ${token}`;
    }
    return config;
  },
  (error) => Promise.reject(error)
);

// Tự động xoay vòng Refresh Token khi gặp 401 (tránh bắn nhiều request refresh cùng lúc)
let refreshPromise = null;

async function refreshAccessToken() {
  const refreshToken = storage.getRefreshToken();
  if (!refreshToken) {
    throw new Error('Không có refresh token.');
  }
  const response = await axios.post(
    `${ENV.API_BASE_URL}/auth/refresh`,
    { refreshToken },
    { headers: { 'Content-Type': 'application/json' }, timeout: 10000 }
  );
  const payload = unwrapData(response.data);
  if (!payload?.accessToken) {
    throw new Error('Làm mới phiên đăng nhập thất bại.');
  }
  storage.setToken(payload.accessToken);
  if (payload.refreshToken) {
    storage.setRefreshToken(payload.refreshToken);
  }
  return payload.accessToken;
}

axiosClient.interceptors.response.use(
  (response) => response.data,
  async (error) => {
    const status = error?.response?.status;
    const originalConfig = error?.config;
    const url = originalConfig?.url || '';
    const isAuthEndpoint =
      url.includes('/auth/login') || url.includes('/auth/refresh') || url.includes('/auth/register');

    if (status === 401 && !ENV.USE_MOCK && originalConfig && !originalConfig._retry && !isAuthEndpoint) {
      originalConfig._retry = true;
      try {
        if (!refreshPromise) {
          refreshPromise = refreshAccessToken().finally(() => {
            refreshPromise = null;
          });
        }
        const nextToken = await refreshPromise;
        originalConfig.headers.Authorization = `Bearer ${nextToken}`;
        return axiosClient(originalConfig);
      } catch {
        storage.clearAll();
        if (window.location.pathname !== '/login') {
          window.location.href = '/login';
        }
      }
    }

    const errObj = new Error(extractProblemMessage(error));
    errObj.status = status;
    errObj.code = error?.response?.data?.code;
    errObj.problem = error?.response?.data;
    return Promise.reject(errObj);
  }
);

export default axiosClient;
