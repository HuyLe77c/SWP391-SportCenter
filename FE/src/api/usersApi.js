import axiosClient, { fetchAllPages, unwrapData, unwrapList } from './axiosClient';

export const usersApi = {
  // Members
  getMembers: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/members', { params });
    const res = await axiosClient.get('/members', { params });
    return unwrapList(res);
  },

  getAllMembers: () => fetchAllPages('/members'),

  getMemberById: async (id) => {
    const res = await axiosClient.get(`/members/${id}`);
    return unwrapData(res);
  },

  createMember: async (payload) => {
    const res = await axiosClient.post('/members', payload);
    return unwrapData(res);
  },

  updateMember: async (id, payload) => {
    const res = await axiosClient.patch(`/members/${id}`, payload);
    return unwrapData(res);
  },

  provisionMemberAccount: async (id) => {
    const res = await axiosClient.post(`/members/${id}/account`);
    return unwrapData(res);
  },

  blockMember: async (id, reason = 'Khóa bởi Quản lý Trung tâm') => {
    const res = await axiosClient.post(`/members/${id}/block`, { reason });
    return unwrapData(res);
  },

  activateMember: async (id) => {
    const res = await axiosClient.post(`/members/${id}/activate`);
    return unwrapData(res);
  },

  requestMemberProfileChange: async (payload) => {
    const res = await axiosClient.post('/members/me/profile-change/request', payload);
    return unwrapData(res);
  },

  confirmMemberProfileChange: async (code) => {
    await axiosClient.post('/members/me/profile-change/confirm', { code });
  },

  // Employees (Manager, Coach, Receptionist)
  getEmployees: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/employees', { params });
    const res = await axiosClient.get('/employees', { params });
    return unwrapList(res);
  },

  createEmployee: async (payload) => {
    const res = await axiosClient.post('/employees', payload);
    return unwrapData(res);
  },

  updateEmployee: async (id, payload) => {
    const res = await axiosClient.patch(`/employees/${id}`, payload);
    return unwrapData(res);
  },

  activateEmployee: async (id) => {
    const res = await axiosClient.post(`/employees/${id}/activate`);
    return unwrapData(res);
  },

  terminateEmployee: async (id, reason = 'Tạm khóa bởi Quản lý Trung tâm', status = 'Inactive') => {
    const res = await axiosClient.post(`/employees/${id}/terminate`, { status, reason });
    return unwrapData(res);
  },

  // Coaches directory
  getCoaches: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/coaches', { params });
    const res = await axiosClient.get('/coaches', { params });
    return unwrapList(res);
  },

  // Identity account lock / unlock / roles
  lockAccount: async (userId, reason = 'Khóa tài khoản bởi Quản lý') => {
    await axiosClient.post(`/users/${userId}/lock`, { reason });
  },

  unlockAccount: async (userId) => {
    await axiosClient.post(`/users/${userId}/unlock`);
  },

  updateUserRoles: async (userId, roles) => {
    const res = await axiosClient.put(`/users/${userId}/roles`, { roles });
    return unwrapData(res);
  },
};
