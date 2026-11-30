import { createContext, useContext, useMemo, useState } from 'react';
import { ENV } from '@/config/env';
import axiosClient, { storage } from '@/api/axiosClient';
import { DEMO_ACCOUNTS } from '@/mocks/mockData';
import { ROLES, ROLE_META } from '@/constants/roles';

const AuthContext = createContext(null);

export function AuthProvider({ children }) {
  const [user, setUser] = useState(() => {
    const saved = storage.getUser();
    if (saved) return saved;
    // Khi đang bật chế độ Mock để dev nhanh, mặc định đăng nhập sẵn Manager
    if (ENV.USE_MOCK) {
      storage.setUser(DEMO_ACCOUNTS[ROLES.MANAGER]);
      storage.setToken('mock-jwt-token');
      return DEMO_ACCOUNTS[ROLES.MANAGER];
    }
    return null;
  });

  const login = async ({ email, password }) => {
    if (ENV.USE_MOCK) {
      const matched = Object.values(DEMO_ACCOUNTS).find(
        (acc) => acc.email.toLowerCase() === email?.trim().toLowerCase()
      );
      const loggedUser = matched || DEMO_ACCOUNTS[ROLES.MEMBER];
      storage.setUser(loggedUser);
      storage.setToken('mock-jwt-token');
      setUser(loggedUser);
      return loggedUser;
    }

    const res = await axiosClient.post('/auth/login', { email, password });
    const data = res?.data || res;
    if (data?.token) storage.setToken(data.token);
    if (data?.user) {
      storage.setUser(data.user);
      setUser(data.user);
    }
    return data?.user;
  };

  const switchDemoRole = (role) => {
    const nextUser = DEMO_ACCOUNTS[role];
    if (!nextUser) return;
    storage.setUser(nextUser);
    storage.setToken(`mock-jwt-token-${role.toLowerCase()}`);
    setUser(nextUser);
  };

  const logout = () => {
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
