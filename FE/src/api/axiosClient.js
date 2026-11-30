import axios from 'axios';
import { ENV } from '@/config/env';

const TOKEN_STORAGE_KEY = 'sporthub_access_token';
const USER_STORAGE_KEY = 'sporthub_current_user';

export const storage = {
  getToken: () => localStorage.getItem(TOKEN_STORAGE_KEY),
  setToken: (token) => localStorage.setItem(TOKEN_STORAGE_KEY, token),
  clearToken: () => localStorage.removeItem(TOKEN_STORAGE_KEY),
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
    localStorage.removeItem(USER_STORAGE_KEY);
  },
};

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

axiosClient.interceptors.response.use(
  (response) => {
    // Chuẩn hóa trả về data trực tiếp (hỗ trợ cả .NET trả thẳng JSON hoặc bọc { success, data })
    return response.data;
  },
  (error) => {
    const status = error?.response?.status;
    if (status === 401) {
      storage.clearAll();
      if (window.location.pathname !== '/login') {
        window.location.href = '/login';
      }
    }
    const serverMsg =
      error?.response?.data?.message ||
      error?.response?.data?.title ||
      error?.message ||
      'Đã xảy ra lỗi kết nối máy chủ.';
    return Promise.reject(new Error(serverMsg));
  }
);

export default axiosClient;
