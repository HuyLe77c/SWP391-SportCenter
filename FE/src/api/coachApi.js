import axiosClient, { fetchAllPages, unwrapData, unwrapList } from './axiosClient';

export const coachApi = {
  getCoachSchedule: async (coachId, params = {}) => {
    const res = await axiosClient.get(`/coaches/${coachId}/schedule`, { params });
    return unwrapData(res);
  },

  getMyStudents: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/coaches/me/students', { params });
    const res = await axiosClient.get('/coaches/me/students', { params });
    return unwrapList(res);
  },

  // Attendance
  getMyAttendanceHistory: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/attendances/my', { params });
    const res = await axiosClient.get('/attendances/my', { params });
    return unwrapList(res);
  },

  getSessionAttendance: async (sessionId) => {
    const res = await axiosClient.get(`/class-sessions/${sessionId}/attendance`);
    return unwrapData(res);
  },

  recordSessionAttendance: async (sessionId, entries) => {
    const res = await axiosClient.post(`/class-sessions/${sessionId}/attendance`, { entries });
    return unwrapData(res);
  },

  updateAttendance: async (attendanceId, payload) => {
    const res = await axiosClient.patch(`/attendances/${attendanceId}`, payload);
    return unwrapData(res);
  },

  lockSessionAttendance: async (sessionId, reason = 'Chốt điểm danh buổi học') => {
    const res = await axiosClient.post(`/class-sessions/${sessionId}/attendance/lock`, { reason });
    return unwrapData(res);
  },

  unlockSessionAttendance: async (sessionId, reason = 'Mở khóa điểm danh bởi Quản lý') => {
    const res = await axiosClient.post(`/class-sessions/${sessionId}/attendance/unlock`, { reason });
    return unwrapData(res);
  },

  // Workout Plans
  getWorkoutPlans: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/workout-plans', { params });
    const res = await axiosClient.get('/workout-plans', { params });
    return unwrapList(res);
  },

  createWorkoutPlan: async (payload) => {
    const res = await axiosClient.post('/workout-plans', payload);
    return unwrapData(res);
  },

  updateWorkoutPlan: async (id, payload) => {
    const res = await axiosClient.put(`/workout-plans/${id}`, payload);
    return unwrapData(res);
  },

  archiveWorkoutPlan: async (id) => {
    await axiosClient.post(`/workout-plans/${id}/archive`);
  },

  evaluateWorkoutPlan: async (id, payload) => {
    const res = await axiosClient.post(`/workout-plans/${id}/evaluate`, payload);
    return unwrapData(res);
  },

  // Workout Results
  getWorkoutResults: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/workout-results', { params });
    const res = await axiosClient.get('/workout-results', { params });
    return unwrapList(res);
  },

  createWorkoutResult: async (payload) => {
    const res = await axiosClient.post('/workout-results', payload);
    return unwrapData(res);
  },

  getExercises: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/exercises', { params });
    const res = await axiosClient.get('/exercises', { params });
    return unwrapList(res);
  },
};
