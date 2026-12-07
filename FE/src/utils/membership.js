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
  if (loadStatus !== 'Ready') return { status: loadStatus, records: [] };

  // The database allows at most one Active/Suspended membership per member.
  const current = records.filter(({ status }) => status === 'Active' || status === 'Suspended');
  const selected = records.length === 1 ? records[0] : current.length === 1 ? current[0] : null;
  const statuses = new Set(records.map(({ status }) => status));
  let status = selected?.status;
  if (!selected) {
    if (records.length === 0) status = 'None';
    else if (statuses.size === 1) [status] = statuses;
    else status = 'Multiple';
  }
  return { status: Object.hasOwn(membershipLabels, status) ? status : 'Unknown', selected, records };
}

export function membershipName({ status, selected, records }) {
  if (selected?.planName) return selected.planName;
  if (records.length > 1) return 'Xem lịch sử gói tập';
  return status === 'None' ? 'Chưa đăng ký gói' : membershipLabels[status];
}
