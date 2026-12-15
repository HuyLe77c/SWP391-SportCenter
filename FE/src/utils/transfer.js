// All online transfers created by the member checkout are for membership orders.
// A payment proves receipt of funds, not entitlement to a class or plan.
export function missingMembershipPayment(transactions, records, memberId) {
  if (!memberId || !Array.isArray(records)) return null;
  const paid = transactions.filter((tx) => tx.memberId === memberId && tx.paymentId &&
    tx.raw?.method === 'BankTransfer' && tx.status === 'Paid')
    .sort((a, b) => Date.parse(b.raw.paidAt) - Date.parse(a.raw.paidAt))[0];
  if (!paid || records.some((r) => r.paymentId === paid.paymentId)) return null;
  // A newer membership supersedes a historical transfer.
  if (records.some((r) => Date.parse(r.createdAt) >= Date.parse(paid.raw.paidAt))) return null;
  return paid;
}

export function mergePayment(transactions, payment) {
  const existing = transactions.find((tx) => tx.paymentId === payment.paymentId);
  if (!existing) return [payment, ...transactions];
  if (existing.status === 'Paid' && payment.status !== 'Paid') return transactions;
  return transactions.map((tx) => tx === existing ? payment : tx);
}
