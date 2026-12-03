import axiosClient, { unwrapData } from './axiosClient';

export const authApi = {
  login: async ({ login, password }) => {
    const res = await axiosClient.post('/auth/login', { login, password });
    return unwrapData(res);
  },

  me: async () => {
    const res = await axiosClient.get('/auth/me');
    return unwrapData(res);
  },

  refresh: async (refreshToken) => {
    const res = await axiosClient.post('/auth/refresh', { refreshToken });
    return unwrapData(res);
  },

  logout: async (refreshToken) => {
    await axiosClient.post('/auth/logout', { refreshToken });
  },

  register: async (payload, config) => {
    const res = await axiosClient.post('/auth/register', payload, config);
    return unwrapData(res);
  },

  verifyRegistration: async ({ email, code }) => {
    await axiosClient.post('/auth/register/verify', { email, code });
  },

  resendRegistrationCode: async (email) => {
    await axiosClient.post('/auth/register/resend', { email });
  },

  changePassword: async (payload) => {
    await axiosClient.post('/auth/change-password', payload);
  },

  forgotPassword: async (email) => {
    await axiosClient.post('/auth/forgot-password', { email });
  },

  resetPassword: async (payload) => {
    await axiosClient.post('/auth/reset-password', payload);
  },

  resetPasswordWithCode: async ({ email, code, newPassword }) => {
    await axiosClient.post('/auth/reset-password/code', { email, code, newPassword });
  },
};
