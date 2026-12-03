import axiosClient, { createIdempotencyKey, unwrapData, unwrapList } from './axiosClient';

export const paymentsApi = {
  getPayments: async (params = { page: 1, pageSize: 100 }) => {
    const res = await axiosClient.get('/payments', { params });
    return unwrapList(res);
  },

  getPaymentById: async (id) => {
    const res = await axiosClient.get(`/payments/${id}`);
    return unwrapData(res);
  },

  createOrder: async ({ memberId, orderType = 'NewMembership', planId }) => {
    const res = await axiosClient.post(
      '/orders',
      { memberId, orderType, planId },
      { headers: { 'Idempotency-Key': createIdempotencyKey('order') } }
    );
    return unwrapData(res);
  },

  createPayment: async ({ orderId, method }) => {
    const res = await axiosClient.post(
      '/payments',
      { orderId, method },
      { headers: { 'Idempotency-Key': createIdempotencyKey('payment') } }
    );
    return unwrapData(res);
  },

  confirmCashPayment: async (paymentId, payload = {}) => {
    const res = await axiosClient.post(
      `/payments/${paymentId}/cash-confirmation`,
      payload,
      { headers: { 'Idempotency-Key': createIdempotencyKey('cash-confirm') } }
    );
    return unwrapData(res);
  },

  getReceipt: async (paymentId) => {
    const res = await axiosClient.get(`/receipts/${paymentId}`);
    return unwrapData(res);
  },
};
