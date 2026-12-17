import axiosClient, { createIdempotencyKey, fetchAllPages, unwrapData, unwrapList } from './axiosClient';

const getBooking = async (id, signal) =>
  unwrapData(await axiosClient.get(`/bookings/${id}`, { signal }));

export const classesApi = {
  // Sports
  getSports: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/sports', { params });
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

  activateSport: async (id) => {
    await axiosClient.post(`/sports/${id}/activate`);
  },

  deactivateSport: async (id) => {
    await axiosClient.post(`/sports/${id}/deactivate`);
  },

  // Rooms (RoomsController: /api/v1/rooms)
  getRooms: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/rooms', { params });
    const res = await axiosClient.get('/rooms', { params });
    return unwrapList(res);
  },

  getRoomById: async (id) => {
    const res = await axiosClient.get(`/rooms/${id}`);
    return unwrapData(res);
  },

  createRoom: async (payload) => {
    const res = await axiosClient.post('/rooms', payload);
    return unwrapData(res);
  },

  updateRoom: async (id, payload) => {
    const res = await axiosClient.patch(`/rooms/${id}`, payload);
    return unwrapData(res);
  },

  activateRoom: async (id) => {
    await axiosClient.post(`/rooms/${id}/activate`);
  },

  deactivateRoom: async (id) => {
    await axiosClient.post(`/rooms/${id}/deactivate`);
  },

  deleteRoom: async (id) => {
    await axiosClient.delete(`/rooms/${id}`);
  },

  // Classes
  getClasses: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/classes', { params });
    const res = await axiosClient.get('/classes', { params });
    return unwrapList(res);
  },

  getAllClasses: () => fetchAllPages('/classes'),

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
  getClassSessions: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/class-sessions', { params });
    const res = await axiosClient.get('/class-sessions', { params });
    return unwrapList(res);
  },

  getAllClassSessions: () => fetchAllPages('/class-sessions'),

  getAvailability: async (sessionId, signal) =>
    unwrapData(await axiosClient.get(`/class-sessions/${sessionId}/availability`, { signal })),

  createClassSession: async (payload) => {
    const res = await axiosClient.post('/class-sessions', payload);
    return unwrapData(res);
  },

  updateClassSession: async (id, payload) => {
    const res = await axiosClient.patch(`/class-sessions/${id}`, payload);
    return unwrapData(res);
  },

  rescheduleSession: async (sessionId, { startAt, endAt, reason = 'Cập nhật lịch học từ Quản lý' }) => {
    const res = await axiosClient.post(`/class-sessions/${sessionId}/reschedule`, {
      startAt,
      endAt,
      reason,
    });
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

  // Member & Coach Bookings
  getAllMyBookings: () => fetchAllPages('/bookings/my'),

  getMyBookings: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/bookings/my', { params });
    const res = await axiosClient.get('/bookings/my', { params });
    return unwrapList(res);
  },

  getBooking,

  getMemberBookings: async (memberId, signal) => {
    const history = await fetchAllPages(`/members/${memberId}/history`, {
      params: { group: 'bookings' }, signal,
    });
    const confirmed = history.filter((item) => item.status === 'Confirmed');
    if (confirmed.some((item) => !item.id)) throw new Error('Lịch sử hội viên thiếu mã lượt đặt.');
    const bookingIds = [...new Set(confirmed.map((item) => item.id))];
    const bookings = [];
    for (let offset = 0; offset < bookingIds.length; offset += 6) {
      const details = await Promise.all(bookingIds.slice(offset, offset + 6).map(async (id) => {
        const booking = await getBooking(id, signal);
        if (booking?.bookingId !== id || booking.memberId !== memberId || !booking.sessionId) {
          throw new Error('Chi tiết lượt đặt không khớp với lịch sử hội viên.');
        }
        return booking;
      }));
      bookings.push(...details.filter((booking) => booking.status === 'Confirmed'));
    }
    return bookings;
  },

  getSessionBookings: (sessionId, params) =>
    fetchAllPages(`/class-sessions/${sessionId}/bookings`, { params }),

  bookCourse: async (classId) =>
    unwrapData(await axiosClient.post('/bookings/course/' + classId)),

  bookCourseForMember: async (classId, memberId) =>
    unwrapData(await axiosClient.post(`/members/${memberId}/bookings/course/${classId}`)),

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
