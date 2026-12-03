import { createContext, useContext, useEffect, useMemo, useState } from 'react';
import { ENV } from '@/config/env';
import axiosClient, { storage, unwrapData } from '@/api/axiosClient';
import { DEMO_ACCOUNTS } from '@/mocks/mockData';
import { ROLES, ROLE_META } from '@/constants/roles';

const AuthContext = createContext(null);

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
  return {
    id: meData?.memberId || meData?.employeeId || meData?.userId,
    userId: meData?.userId,
    memberId: meData?.memberId || null,
    employeeId: meData?.employeeId || null,
    userName: meData?.userName,
    fullName,
    email: meData?.email || '',
    status: meData?.status || 'Active',
    role: primaryRole,
    roles,
    avatar: buildAvatar(fullName),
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
      const matched = Object.values(DEMO_ACCOUNTS).find(
        (acc) => acc.email.toLowerCase() === identifier.toLowerCase()
      );
      const loggedUser = matched || DEMO_ACCOUNTS[ROLES.MEMBER];
      storage.setUser(loggedUser);
      storage.setToken('mock-jwt-token');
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
