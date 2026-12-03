import axiosClient, { createIdempotencyKey, unwrapData, unwrapList } from './axiosClient';

export const classesApi = {
  // Sports
  getSports: async (params = { page: 1, pageSize: 100 }) => {
    const res = await axiosClient.get('/sports', { params });
    return unwrapList(res);
  },

  createSport: async (payload) => {
    const res = await axiosClient.post('/sports', payload);
    return unwrapData(res);
  },

  updateSport: async (id, payload) => {
    const res = await axiosClient.patch(`/sports/${id}`, payload);
    return unwrapData(res);
  },

  deactivateSport: async (id) => {
    await axiosClient.post(`/sports/${id}/deactivate`);
  },

  // Classes
  getClasses: async (params = { page: 1, pageSize: 100 }) => {
    const res = await axiosClient.get('/classes', { params });
    return unwrapList(res);
  },

  createClass: async (payload) => {
    const res = await axiosClient.post('/classes', payload);
    return unwrapData(res);
  },

  updateClass: async (id, payload) => {
    const res = await axiosClient.patch(`/classes/${id}`, payload);
    return unwrapData(res);
  },

  publishClass: async (id) => {
    await axiosClient.post(`/classes/${id}/publish`);
  },

  archiveClass: async (id) => {
    await axiosClient.post(`/classes/${id}/archive`);
  },

  // Class Sessions
  getClassSessions: async (params = { page: 1, pageSize: 100 }) => {
    const res = await axiosClient.get('/class-sessions', { params });
    return unwrapList(res);
  },

  createClassSession: async (payload) => {
    const res = await axiosClient.post('/class-sessions', payload);
    return unwrapData(res);
  },

  updateClassSession: async (id, payload) => {
    const res = await axiosClient.patch(`/class-sessions/${id}`, payload);
    return unwrapData(res);
  },

  assignCoachToSession: async (sessionId, coachId, reason = 'Phân công từ Quản lý') => {
    const res = await axiosClient.post(`/class-sessions/${sessionId}/assign-coach`, {
      coachId,
      reason,
    });
    return unwrapData(res);
  },

  cancelSession: async (sessionId, reason = 'Hủy bởi Quản lý') => {
    await axiosClient.post(`/class-sessions/${sessionId}/cancel`, { reason });
  },

  // Member Bookings
  getMyBookings: async (params = { page: 1, pageSize: 100 }) => {
    const res = await axiosClient.get('/bookings/my', { params });
    return unwrapList(res);
  },

  createBooking: async ({ sessionId, membershipId, memberId }) => {
    const res = await axiosClient.post(
      '/bookings',
      { sessionId, membershipId, memberId },
      { headers: { 'Idempotency-Key': createIdempotencyKey('booking') } }
    );
    return unwrapData(res);
  },

  cancelBooking: async (bookingId, reason = 'Học viên hủy đăng ký') => {
    const res = await axiosClient.post(`/bookings/${bookingId}/cancel`, { reason });
    return unwrapData(res);
  },
};
