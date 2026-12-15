import axiosClient, { fetchAllPages, unwrapData, unwrapList } from './axiosClient';

export const reportsApi = {
  getDashboard: async (params = {}) => {
    const res = await axiosClient.get('/reports/dashboard', { params });
    return unwrapData(res);
  },

  getRevenueReport: async (params = {}) => {
    const res = await axiosClient.get('/reports/revenue', { params });
    return unwrapData(res);
  },

  getClassesReport: async (params = {}) => {
    const res = await axiosClient.get('/reports/classes', { params });
    return unwrapData(res);
  },

  getMembersReport: async (params = {}) => {
    const res = await axiosClient.get('/reports/members', { params });
    return unwrapData(res);
  },

  getMembershipsReport: async (params = {}) => {
    const res = await axiosClient.get('/reports/memberships', { params });
    return unwrapData(res);
  },

  // Audit logs
  getAuditLogs: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/audit-logs', { params });
    const res = await axiosClient.get('/audit-logs', { params });
    return unwrapList(res);
  },

  // Role permissions
  getRolePermissions: async () => {
    const res = await axiosClient.get('/roles/permissions');
    return unwrapData(res);
  },

  getMyRolePermissions: async () => {
    const res = await axiosClient.get('/roles/permissions/me');
    return unwrapData(res);
  },

  updateRolePermissions: async (backendRole, modules) => {
    const res = await axiosClient.put(`/roles/permissions/${backendRole}`, { modules });
    return unwrapData(res);
  },

  // Notifications
  getNotifications: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/notifications', { params });
    const res = await axiosClient.get('/notifications', { params });
    return unwrapList(res);
  },

  getUnreadCount: async () => {
    const res = await axiosClient.get('/notifications/unread-count');
    return unwrapData(res);
  },

  markNotificationRead: async (id) => {
    await axiosClient.post(`/notifications/${id}/read`);
  },

  markAllNotificationsRead: async () => {
    await axiosClient.post('/notifications/read-all');
  },

  sendCoachNotification: async (payload) => {
    const res = await axiosClient.post('/notifications', payload);
    return unwrapData(res);
  },
};
