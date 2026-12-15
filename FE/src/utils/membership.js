export const membershipLabels = {
  None: 'Chưa đăng ký',
  Active: 'Còn hạn',
  Expired: 'Đã hết hạn',
  Suspended: 'Tạm ngưng',
  Cancelled: 'Đã hủy',
  Scheduled: 'Chờ kích hoạt',
  Multiple: 'Nhiều trạng thái',
  Loading: 'Đang tải gói',
  Error: 'Lỗi tải gói',
  Unknown: 'Chưa xác định',
};

export const membershipColors = {
  Active: 'green',
  Expired: 'red',
  Suspended: 'orange',
  Cancelled: 'default',
  Scheduled: 'blue',
  Error: 'red',
};

export function summarizeMemberships(records, loadStatus = 'Ready') {
  if (loadStatus !== 'Ready') return { status: loadStatus, records: [], selected: null, scheduled: null };

  const current = records.filter((r) => ['Active', 'Suspended'].includes(r.status));
  const scheduled = records.filter((r) => r.status === 'Scheduled')
    .sort((a, b) => Date.parse(a.startAt) - Date.parse(b.startAt))[0] ?? null;
  // Only a current record can supply benefits or be the source of a renewal.
  const selected = current.length === 1 ? current[0] : null;
  const historyOnly = records.every((r) => ['Expired', 'Cancelled'].includes(r.status));
  const status = selected?.status ?? (current.length > 1 ? 'Multiple'
    : scheduled ? 'Scheduled'
    : !records.length ? 'None'
    : historyOnly ? (records.some((r) => r.status === 'Expired') ? 'Expired' : 'Cancelled')
    : 'Unknown');
  return { status, selected, scheduled, records };
}

export function membershipBlockReason({ status, scheduled, unmatchedPayment }) {
  if (unmatchedPayment) return 'Đã thanh toán · Chờ đồng bộ gói';
  if (scheduled) return 'Đã có gói chờ kích hoạt';
  if (status === 'Suspended') return 'Cần khôi phục gói đang tạm ngưng';
  if (status === 'Loading') return 'Đang tải thông tin gói';
  if (!['None', 'Active', 'Expired', 'Cancelled'].includes(status)) return 'Cần xác minh trạng thái gói';
  return '';
}

export function matchesPlan(record, plan) {
  if (!record || !plan) return false;
  return record.planId != null
    ? record.planId === plan.id
    : (record.planNameAtPurchase || record.planName) === plan.name;
}

export function planName(record) {
  return record?.planNameAtPurchase || record?.planName || 'Gói thành viên';
}

export function membershipName({ status, selected, records }) {
  if (selected) return planName(selected);
  if (status === 'Scheduled') return 'Chưa có gói đang hoạt động';
  if (records.length === 1) return planName(records[0]);
  if (records.length > 1) return 'Xem lịch sử gói tập';
  return status === 'None' ? 'Chưa đăng ký gói' : membershipLabels[status];
}

export function canUpgrade(current, plan) {
  return current?.status === 'Active' && Boolean(plan) && !matchesPlan(current, plan) &&
    current.priority >= 1 && Number(plan.priority) > Number(current.priority);
}

export function excludesGroupClasses(record) {
  if (!Array.isArray(record?.benefits)) return false;
  return !record.benefits.some((b) =>
    b.type?.toLowerCase() === 'groupclass' && (b.isUnlimited || (b.value == null ? Number(b.weeklyLimit) > 0 : Number(b.value) > 0)));
}
