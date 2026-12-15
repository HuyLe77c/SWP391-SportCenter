import { readAllPages } from '../utils/pagination';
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

const collectionIds = {
  '/members': 'memberId', '/memberships': 'membershipId', '/payments': 'paymentId',
  '/audit-logs': 'changeId', '/employees': 'employeeId', '/notifications': 'notificationId',
  '/classes': 'classId', '/class-sessions': 'sessionId', '/support-requests': 'supportRequestId',
  '/coaches': 'coachId', '/plans': 'planId', '/bookings/my': 'bookingId',
  '/workout-plans': 'workoutPlanId', '/workout-results': 'workoutResultId',
};

export function fetchAllPages(path, { params, signal } = {}) {
  return readAllPages(async (page) => {
    const payload = await axiosClient.get(path, { params: { ...params, page, pageSize: 100 }, signal });
    const data = unwrapData(payload);
    return Array.isArray(data) ? { ...payload.meta, items: data } : data;
  }, collectionIds[path]);
}

const ERROR_CODE_MESSAGES = {
  INVALID_CREDENTIALS: 'Email/tên đăng nhập hoặc mật khẩu không chính xác (hoặc tài khoản chưa xác thực email).',
  AUTH_INVALID_CREDENTIALS: 'Email/tên đăng nhập hoặc mật khẩu không chính xác (hoặc tài khoản chưa xác thực email).',
  ACCOUNT_LOCKED: 'Tài khoản đang bị tạm khóa. Vui lòng thử lại sau.',
  AUTH_ACCOUNT_LOCKED: 'Tài khoản đang bị tạm khóa. Vui lòng thử lại sau.',
  ACCOUNT_DISABLED: 'Tài khoản chưa kích hoạt hoặc đã bị vô hiệu hóa.',
  AUTH_ACCOUNT_DISABLED: 'Tài khoản chưa kích hoạt hoặc đã bị vô hiệu hóa.',
  TOKEN_EXPIRED: 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.',
  FORBIDDEN: 'Bạn không có quyền thực hiện thao tác này.',
  AUTH_FORBIDDEN: 'Bạn không có quyền thực hiện thao tác này.',
  VALIDATION_ERROR: 'Dữ liệu nhập chưa hợp lệ. Vui lòng kiểm tra lại.',
  REGISTER_VALIDATION: 'Thông tin đăng ký chưa hợp lệ. Kiểm tra lại họ tên, email, SĐT (10 số bắt đầu bằng 0) và mật khẩu (≥ 8 ký tự gồm chữ hoa, thường và số).',
  REGISTER_EMAIL_TAKEN: 'Email này đã được đăng ký.',
  REGISTER_PHONE_TAKEN: 'Số điện thoại này đã được sử dụng.',
  REGISTER_CODE_INVALID: 'Mã xác thực 6 số không đúng hoặc đã sử dụng.',
  REGISTER_CODE_EXPIRED: 'Mã xác thực đã hết hạn. Vui lòng bấm gửi lại mã mới.',
  REGISTER_CODE_ATTEMPTS: 'Bạn đã nhập sai mã quá số lần quy định. Vui lòng yêu cầu mã mới.',
  REGISTER_ALREADY_VERIFIED: 'Tài khoản này đã được xác thực trước đó. Bạn có thể đăng nhập ngay.',
  SPORT_ALREADY_EXISTS: 'Bộ môn hoặc mã bộ môn này đã tồn tại.',
  CLASS_ALREADY_EXISTS: 'Lớp học hoặc mã lớp này đã tồn tại.',
  CLASS_SESSION_FULL: 'Lớp học đã đủ sĩ số.',
  CLASS_SESSION_IN_PAST: 'Buổi học này đã qua giờ bắt đầu, không thể đăng ký.',
  CLASS_SESSION_CANCELLED: 'Buổi học này đã bị hủy.',
  CLASS_SESSION_CLOSED: 'Buổi học này đã đóng đăng ký.',
  COACH_TIME_CONFLICT: 'Huấn luyện viên bị trùng lịch dạy trong khung giờ này.',
  COACH_NOT_AVAILABLE: 'Huấn luyện viên hiện không khả dụng trong khung giờ này.',
  COACH_ALREADY_ASSIGNED: 'Huấn luyện viên này đã được phân công cho buổi học.',
  BOOKING_REGISTRATION_TYPE: 'Lớp không hỗ trợ hình thức đăng ký này. Vui lòng tải lại lịch lớp.',
  BOOKING_DUPLICATE: 'Bạn đã đăng ký lớp học này rồi.',
  BOOKING_TIME_CONFLICT: 'Lịch tập bị trùng với một lớp khác bạn đã đăng ký.',
  MEMBER_BLOCKED: 'Tài khoản hội viên này đang bị khóa, không thể thực hiện thao tác.',
  MEMBER_INACTIVE: 'Hội viên này đang bị khóa hoặc ngừng hoạt động. Vui lòng mở khóa hội viên trước khi đăng ký gói/đặt lớp.',
  MEMBERSHIP_NOT_FOUND: 'Bạn chưa đăng ký gói thành viên nào. Vui lòng đăng ký gói tập trước khi đặt lớp!',
  MEMBERSHIP_EXPIRED: 'Gói thành viên của bạn đã hết hạn. Vui lòng gia hạn gói trước khi đặt lớp!',
  MEMBERSHIP_SUSPENDED: 'Gói thành viên của bạn đang tạm dừng, không thể đặt lớp.',
  MEMBERSHIP_CANCELLED: 'Gói thành viên của bạn đã bị hủy. Vui lòng đăng ký gói mới.',
  UPGRADE_CONFIRMATION_REQUIRED: 'Giá hoặc gói hiện tại đã thay đổi. Vui lòng kiểm tra lại trước khi nâng cấp.',
  UPGRADE_UNAVAILABLE: 'Không thể nâng cấp. Hãy kiểm tra trạng thái gói và quyền lợi cho các buổi lớp nhóm hoặc PT đã đặt.',
  MEMBERSHIP_ALREADY_ACTIVE: 'Hội viên hiện đã có gói thành viên đang hoạt động.',
  ORDER_ALREADY_PAID: 'Đơn hàng này đã được thanh toán.',
  PAYMENT_AMOUNT_MISMATCH: 'Số tiền xác nhận không khớp với giá trị đơn hàng.',
  PAYMENT_RECEIVER_REQUIRED: 'Cần có ít nhất 1 hồ sơ Nhân viên hoạt động (Quản lý/Lễ tân) để đứng tên thu ngân khi xác nhận thu tiền.',
  BOOKING_CANCELLATION_EXPIRED: 'Đã quá thời hạn cho phép hủy lớp trước giờ học.',
  MEMBERSHIP_BENEFIT_INVALID: 'Gói thành viên hiện tại không bao gồm quyền lợi đăng ký lớp này.',
  MEMBERSHIP_INSUFFICIENT_CREDIT: 'Bạn đã dùng hết số buổi tập của gói thành viên.',
};

function extractProblemMessage(error) {
  const data = error?.response?.data;
  if (data && typeof data === 'object') {
    if (data.code === 'MEMBERSHIP_INSUFFICIENT_CREDIT' && data.detail?.startsWith?.('Đã vượt giới hạn')) {
      return data.detail;
    }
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
  timeout: 60000,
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
      url.includes('/auth/login') ||
      url.includes('/auth/refresh') ||
      url.includes('/auth/register') ||
      url.includes('/auth/change-password') ||
      url.includes('/auth/reset-password');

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
