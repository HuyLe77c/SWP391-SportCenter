import { createContext, useContext, useEffect, useMemo, useState } from 'react';
import { ENV } from '@/config/env';
import axiosClient, { storage, unwrapData } from '@/api/axiosClient';
import { DEMO_ACCOUNTS, MOCK_USERS } from '@/mocks/mockData';
import { ROLES, ROLE_META } from '@/constants/roles';

const AuthContext = createContext(null);
const AVATAR_MAP_KEY = 'sporthub_user_avatars_v1';

function getSavedAvatarUrl(email, userId) {
  try {
    const raw = localStorage.getItem(AVATAR_MAP_KEY);
    if (!raw) return '';
    const map = JSON.parse(raw);
    const key = (email || userId || '').toString().toLowerCase();
    return (key && map[key]) || '';
  } catch {
    return '';
  }
}

function saveAvatarUrl(email, userId, avatarUrl) {
  try {
    const key = (email || userId || '').toString().toLowerCase();
    if (!key) return;
    const raw = localStorage.getItem(AVATAR_MAP_KEY);
    const map = raw ? JSON.parse(raw) : {};
    if (avatarUrl) map[key] = avatarUrl;
    else delete map[key];
    localStorage.setItem(AVATAR_MAP_KEY, JSON.stringify(map));
  } catch {
    // ignore storage quota errors
  }
}

/**
 * Chuẩn hóa tên Role giữa Backend .NET (BusinessRoles.CenterManager) và Frontend (ROLES.MANAGER)
 */
export function mapBackendRoleToFe(backendRole) {
  if (!backendRole) return ROLES.MEMBER;
  const normalized = String(backendRole).trim();
  if (normalized === 'CenterManager' || normalized === 'Manager') return ROLES.MANAGER;
  if (normalized === 'Coach') return ROLES.COACH;
  if (normalized === 'Receptionist') return ROLES.RECEPTIONIST;
  return ROLES.MEMBER;
}

export function mapFeRoleToBackend(feRole) {
  if (feRole === ROLES.MANAGER) return 'CenterManager';
  return feRole;
}

function buildAvatar(name) {
  return (name || 'U')
    .trim()
    .split(/\s+/)
    .slice(-2)
    .map((w) => w[0]?.toUpperCase() || '')
    .join('');
}

function normalizeBackendUser(meData, fallbackRoles = []) {
  const roles = meData?.roles || fallbackRoles || [];
  const primaryRole = mapBackendRoleToFe(roles[0]);
  const fullName = meData?.fullName || meData?.userName || meData?.email || 'Người dùng';
  const email = meData?.email || '';
  const isStaffRole =
    primaryRole === ROLES.COACH ||
    primaryRole === ROLES.RECEPTIONIST ||
    primaryRole === ROLES.MANAGER;
  const resolvedId = isStaffRole
    ? meData?.employeeId || meData?.userId || meData?.memberId
    : meData?.memberId || meData?.userId || meData?.employeeId;
  return {
    id: resolvedId,
    userId: meData?.userId,
    memberId: meData?.memberId || null,
    employeeId: meData?.employeeId || null,
    userName: meData?.userName,
    fullName,
    email,
    phone: meData?.phoneNumber || meData?.phone || '',
    status: meData?.status || 'Active',
    role: primaryRole,
    roles,
    avatar: buildAvatar(fullName),
    avatarUrl: getSavedAvatarUrl(email, meData?.userId),
  };
}

export function AuthProvider({ children }) {
  const [user, setUser] = useState(() => {
    const savedToken = storage.getToken();
    if (!ENV.USE_MOCK && savedToken && savedToken.startsWith('mock-jwt-token')) {
      storage.clearAll();
      return null;
    }
    const saved = storage.getUser();
    return saved || null;
  });

  // Khi chạy API thật và đã có token lưu sẵn -> đồng bộ lại thông tin /auth/me
  useEffect(() => {
    if (ENV.USE_MOCK || !storage.getToken()) return;
    let cancelled = false;
    axiosClient
      .get('/auth/me')
      .then((res) => {
        if (cancelled) return;
        const me = unwrapData(res);
        if (me?.userId) {
          const normalized = normalizeBackendUser(me);
          storage.setUser(normalized);
          setUser(normalized);
        }
      })
      .catch(() => {
        // Interceptor sẽ xử lý nếu token hết hạn không refresh được
      });
    return () => {
      cancelled = true;
    };
  }, []);

  const login = async ({ email, login: loginInput, password }) => {
    const identifier = (loginInput || email || '').trim();

    if (ENV.USE_MOCK) {
      let liveMockUsers = [];
      try {
        const rawStore = localStorage.getItem('sporthub_mock_store_v2');
        const parsedStore = rawStore ? JSON.parse(rawStore) : null;
        if (Array.isArray(parsedStore?.users)) {
          liveMockUsers = parsedStore.users;
        }
      } catch {
        // ignore storage parse errors
      }

      const pool = [...liveMockUsers, ...MOCK_USERS, ...Object.values(DEMO_ACCOUNTS)];
      const normalizedId = identifier.toLowerCase();
      const matched = pool.find(
        (acc) =>
          acc?.email?.toLowerCase() === normalizedId ||
          (acc?.phone && String(acc.phone).trim() === identifier)
      );

      if (!matched) {
        throw new Error('Không tìm thấy tài khoản mẫu khớp với email/SĐT vừa nhập.');
      }
      if (matched.status === 'Locked') {
        throw new Error('Tài khoản này đang bị khóa. Vui lòng liên hệ Quản lý trung tâm để mở khóa.');
      }

      const loggedUser = {
        ...matched,
        avatarUrl: getSavedAvatarUrl(matched.email, matched.userId || matched.id),
      };
      storage.setUser(loggedUser);
      storage.setToken(`mock-jwt-token-${String(loggedUser.role || 'member').toLowerCase()}`);
      setUser(loggedUser);
      return loggedUser;
    }

    // Backend .NET: POST /api/v1/auth/login nhận { login, password }
    const loginRes = await axiosClient.post('/auth/login', {
      login: identifier,
      password,
    });
    const loginData = unwrapData(loginRes);

    if (loginData?.accessToken) {
      storage.setToken(loginData.accessToken);
    }
    if (loginData?.refreshToken) {
      storage.setRefreshToken(loginData.refreshToken);
    }

    // Gọi GET /api/v1/auth/me để lấy đầy đủ fullName, email, memberId, employeeId
    let normalizedUser;
    try {
      const meRes = await axiosClient.get('/auth/me');
      normalizedUser = normalizeBackendUser(unwrapData(meRes), loginData?.roles);
    } catch {
      normalizedUser = normalizeBackendUser(
        {
          userId: loginData?.userId,
          userName: loginData?.userName,
          email: identifier,
          roles: loginData?.roles,
        },
        loginData?.roles
      );
    }

    storage.setUser(normalizedUser);
    setUser(normalizedUser);
    return normalizedUser;
  };

  const switchDemoRole = (role) => {
    const nextUser = DEMO_ACCOUNTS[role];
    if (!nextUser) return;
    storage.setUser(nextUser);
    storage.setToken(`mock-jwt-token-${role.toLowerCase()}`);
    setUser(nextUser);
  };

  const updateProfile = (patch) => {
    if (!patch) return null;
    const baseUser = user || storage.getUser();
    if (!baseUser) return null;

    const nextName = patch.fullName !== undefined ? patch.fullName : baseUser.fullName;
    const updatedUser = {
      ...baseUser,
      ...patch,
      avatar: patch.avatar || buildAvatar(nextName) || baseUser.avatar,
    };

    if (patch.avatarUrl !== undefined) {
      saveAvatarUrl(updatedUser.email, updatedUser.userId || updatedUser.id, patch.avatarUrl);
    }

    try {
      storage.setUser(updatedUser);
    } catch {
      // ignore storage quota errors
    }
    setUser(updatedUser);
    return updatedUser;
  };

  const logout = async () => {
    if (!ENV.USE_MOCK) {
      const refreshToken = storage.getRefreshToken();
      if (refreshToken) {
        try {
          await axiosClient.post('/auth/logout', { refreshToken });
        } catch {
          // vẫn tiếp tục xóa session local
        }
      }
    }
    storage.clearAll();
    setUser(null);
  };

  const value = useMemo(
    () => ({
      user,
      isAuthenticated: Boolean(user),
      role: user?.role || null,
      homePath: user?.role ? ROLE_META[user.role]?.homePath || '/' : '/login',
      login,
      logout,
      switchDemoRole,
      updateProfile,
    }),
    [user]
  );

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth phải được dùng bên trong AuthProvider');
  return ctx;
}
