import axiosClient, { fetchAllPages, createIdempotencyKey, unwrapData, unwrapList } from './axiosClient';

export const paymentsApi = {
  getPayments: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/payments', { params });
    const res = await axiosClient.get('/payments', { params });
    return unwrapList(res);
  },

  getPaymentById: async (id, signal, waitForChange = false) => {
    const res = await axiosClient.get(`/payments/${id}${waitForChange ? '/changes' : ''}`, {
      signal, timeout: waitForChange ? 25000 : 15000, params: { _: Date.now() },
    });
    return unwrapData(res);
  },

  createOrder: async ({ memberId, orderType = 'Membership', planId }) => {
    const res = await axiosClient.post(
      '/orders',
      { memberId, orderType, planId },
      { headers: { 'Idempotency-Key': createIdempotencyKey('order') } }
    );
    return unwrapData(res);
  },

  createPayment: async ({ orderId, method = 'Cash' }) => {
    const res = await axiosClient.post(
      '/payments',
      { orderId, method },
      { headers: { 'Idempotency-Key': createIdempotencyKey('payment') } }
    );
    return unwrapData(res);
  },

  purchaseMemberMembershipAtCounter: async (memberId, payload, key = createIdempotencyKey('counter-membership')) => {
    const res = await axiosClient.post(
      `/members/${memberId}/memberships`,
      payload,
      { headers: { 'Idempotency-Key': key } }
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

  getReceipt: async (paymentId, signal) => {
    const res = await axiosClient.get(`/receipts/${paymentId}`, { signal });
    return unwrapData(res);
  },
};
