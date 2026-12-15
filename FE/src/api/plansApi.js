import axiosClient, { createIdempotencyKey, fetchAllPages, unwrapData, unwrapList } from './axiosClient';

export const plansApi = {
  getPlans: (params) => fetchAllPages('/plans', { params }),

  getPlanById: async (id) => {
    const res = await axiosClient.get(`/plans/${id}`);
    return unwrapData(res);
  },

  createPlan: async (payload) => {
    const res = await axiosClient.post('/plans', payload);
    return unwrapData(res);
  },

  updatePlan: async (id, payload) => {
    const res = await axiosClient.patch(`/plans/${id}`, payload);
    return unwrapData(res);
  },

  deactivatePlan: async (id) => {
    const res = await axiosClient.post(`/plans/${id}/deactivate`);
    return unwrapData(res);
  },

  // Memberships
  getMemberships: async (params = {}) => {
    if (params.page == null) return fetchAllPages('/memberships', { params });
    const res = await axiosClient.get('/memberships', { params });
    return unwrapList(res);
  },

  getAllMemberships: () => fetchAllPages('/memberships'),

  getMyMemberships: (signal) => fetchAllPages('/memberships/my', { signal, params: { _: Date.now() } }),

  getEntitlement: async (memberId, benefitType, signal) => {
    const res = await axiosClient.get(`/members/${memberId}/entitlement`, {
      params: { benefitType },
      signal,
    });
    return unwrapData(res);
  },

  purchaseMembership: async ({ planId, paymentMethod = 'BankTransfer' }, key = createIdempotencyKey('purchase')) => {
    const res = await axiosClient.post(
      '/memberships/purchase',
      { planId, paymentMethod },
      { headers: { 'Idempotency-Key': key } }
    );
    return unwrapData(res);
  },

  renewMembershipOnline: async (
    membershipId,
    { planId, paymentMethod = 'BankTransfer', upgradePrice } = {},
    key = createIdempotencyKey('renew-online')
  ) => {
    const res = await axiosClient.post(
      `/memberships/${membershipId}/renew-online`,
      { ...(planId ? { planId } : {}), paymentMethod, upgradePrice },
      { headers: { 'Idempotency-Key': key } }
    );
    return unwrapData(res);
  },

  renewMembership: async (membershipId, payload, key = createIdempotencyKey('renew')) => {
    const res = await axiosClient.post(
      `/memberships/${membershipId}/renew`,
      payload,
      { headers: { 'Idempotency-Key': key } }
    );
    return unwrapData(res);
  },
};
