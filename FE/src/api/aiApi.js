import axiosClient, { unwrapData } from './axiosClient';

export const aiApi = {
  /**
   * Member AI Assistant (POST /api/v1/ai/assistant)
   * BE tự gắn context hội viên từ JWT (gói tập, lịch đặt, lớp mở, kế hoạch & kết quả tập).
   */
  askAssistant: async (question) => {
    const trimmed = String(question || '').trim().slice(0, 1000);
    const res = await axiosClient.post(
      '/ai/assistant',
      { question: trimmed },
      { timeout: 30000 }
    );
    return unwrapData(res);
  },

  /**
   * Coach AI Workout Recommendation (POST /api/v1/ai/workout-recommendation)
   */
  recommendWorkout: async (payload) => {
    const res = await axiosClient.post('/ai/workout-recommendation', payload, {
      timeout: 30000,
    });
    return unwrapData(res);
  },
};
