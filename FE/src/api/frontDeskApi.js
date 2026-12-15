import axiosClient, { fetchAllPages, unwrapData, unwrapList } from './axiosClient';

export const frontDeskApi = {
  // Check-ins (CheckInsController: /api/v1/check-ins)
  getTodayCheckIns: async (date) => {
    const params = date ? { date } : undefined;
    const res = await axiosClient.get('/check-ins/today', { params });
    return unwrapData(res);
  },

  checkIn: async ({ bookingId, bookingNumber }) => {
    const payload = {};
    if (bookingId) payload.bookingId = bookingId;
    if (bookingNumber) payload.bookingNumber = bookingNumber;
    const res = await axiosClient.post('/check-ins', payload);
    return unwrapData(res);
  },

  // Support Requests (SupportRequestsController: /api/v1/support-requests)
  getSupportRequests: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/support-requests', { params });
    const res = await axiosClient.get('/support-requests', { params });
    return unwrapList(res);
  },

  getSupportRequestById: async (id) => {
    const res = await axiosClient.get(`/support-requests/${id}`);
    return unwrapData(res);
  },

  createSupportRequest: async (payload) => {
    const res = await axiosClient.post('/support-requests', payload);
    return unwrapData(res);
  },

  assignSupportRequest: async (id, employeeId) => {
    const res = await axiosClient.post(`/support-requests/${id}/assign`, { employeeId });
    return unwrapData(res);
  },

  replySupportRequest: async (id, body) => {
    const res = await axiosClient.post(`/support-requests/${id}/replies`, { body });
    return unwrapData(res);
  },

  changeSupportRequestStatus: async (id, status) => {
    const res = await axiosClient.post(`/support-requests/${id}/status`, { status });
    return unwrapData(res);
  },
};
