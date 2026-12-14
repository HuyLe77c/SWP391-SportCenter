const AUDIT_ACTION_VI = {
  Create: 'Tạo mới',
  Update: 'Cập nhật',
  Delete: 'Xóa',
  Archive: 'Lưu trữ',
  Publish: 'Xuất bản',
  Pause: 'Tạm ngưng',
  Resume: 'Tiếp tục',
  Cancel: 'Hủy',
  Activate: 'Kích hoạt',
  Deactivate: 'Vô hiệu hóa',
  Terminate: 'Ngưng hợp đồng',
  Block: 'Khóa',
  Lock: 'Khóa tài khoản',
  Unlock: 'Mở khóa tài khoản',
  Login: 'Đăng nhập',
  Logout: 'Đăng xuất',
  AssignCoach: 'Phân công HLV',
  CheckIn: 'Điểm danh tại quầy',
  ConfirmCash: 'Xác nhận thu tiền mặt',
  EvaluateMember: 'Đánh giá học viên',
  Approve: 'Phê duyệt',
  Reply: 'Phản hồi',
  Assign: 'Phân công xử lý',
  Reschedule: 'Đổi lịch',
  RevokeSessions: 'Thu hồi phiên đăng nhập',
  Purchase: 'Đăng ký gói',
  Renew: 'Gia hạn gói',
  Record: 'Ghi nhận',
};

const AUDIT_RECORD_VI = {
  Member: 'hội viên',
  Employee: 'nhân viên',
  User: 'tài khoản',
  ApplicationUser: 'tài khoản',
  Membership: 'gói hội viên',
  MembershipPlan: 'gói thành viên',
  Plan: 'gói thành viên',
  SportClass: 'lớp học',
  Class: 'lớp học',
  ClassSession: 'buổi học',
  Booking: 'lượt đặt lớp',
  Payment: 'thanh toán',
  Order: 'đơn hàng',
  WorkoutPlan: 'kế hoạch tập luyện',
  WorkoutResult: 'kết quả buổi tập',
  SupportRequest: 'yêu cầu hỗ trợ',
  Room: 'phòng tập',
  Sport: 'bộ môn',
  RolePermission: 'phân quyền vai trò',
  Attendance: 'điểm danh',
  CheckIn: 'check-in',
  PtSession: 'buổi tập PT',
};

export const AUDIT_MODULE_LABELS_VI = {
  Users: 'Tài khoản',
  Membership: 'Gói tập',
  Schedule: 'Lớp & Lịch',
  Payment: 'Thanh toán',
  Permission: 'Phân quyền',
  Training: 'Huấn luyện',
  Support: 'Hỗ trợ',
};

export function translateAuditAction(action, recordType) {
  const act = String(action || '').trim();
  const rec = String(recordType || '').trim();
  const actVi = AUDIT_ACTION_VI[act] || act;
  const recVi = AUDIT_RECORD_VI[rec] || rec;
  return `${actVi}${recVi ? ` ${recVi}` : ''}`.trim();
}

export function translateAuditDetail(reason) {
  let text = String(reason || '').trim();
  if (!text) return '';

  const exactMap = {
    'Cash payment recorded': 'Đã ghi nhận thanh toán tiền mặt',
    'Membership activated': 'Đã kích hoạt gói thành viên',
    'Membership renewed': 'Đã gia hạn gói thành viên',
    'Support request created': 'Đã tạo yêu cầu hỗ trợ',
    'Role permissions updated': 'Đã cập nhật phân quyền vai trò',
    'Account locked by manager': 'Quản lý đã khóa tài khoản',
    'Account unlocked by manager': 'Quản lý đã mở khóa tài khoản',
    'Session cancelled': 'Buổi học đã bị hủy',
    'Booking cancelled': 'Lượt đặt lớp đã bị hủy',
  };
  if (exactMap[text]) return exactMap[text];

  text = text
    .replace(/^Cancelled by\s+/i, 'Đã hủy bởi ')
    .replace(/^Updated by\s+/i, 'Cập nhật bởi ')
    .replace(/^Created by\s+/i, 'Tạo bởi ')
    .replace(/^Terminated by\s+/i, 'Ngưng hoạt động bởi ')
    .replace(/^Deactivated by\s+/i, 'Vô hiệu hóa bởi ')
    .replace(/^Activated by\s+/i, 'Kích hoạt bởi ');

  return text;
}

const NOTI_TITLE_EXACT = {
  'Account created': 'Tài khoản đã được tạo',
  'Payment received': 'Đã nhận thanh toán',
  'Cash payment recorded': 'Đã ghi nhận thanh toán tiền mặt',
  'Membership activated': 'Gói thành viên đã kích hoạt',
  'Membership renewed': 'Gói thành viên đã gia hạn',
  'Membership expiring': 'Gói thành viên sắp hết hạn',
  'Membership expiring soon': 'Gói thành viên sắp hết hạn',
  'Membership expired': 'Gói thành viên đã hết hạn',
  'Booking confirmed': 'Đặt lớp thành công',
  'Course booking confirmed': 'Đăng ký khóa học thành công',
  'Booking cancelled': 'Đã hủy đặt lớp',
  'Session rescheduled': 'Lịch buổi học đã thay đổi',
  'Class session rescheduled': 'Lịch buổi học đã thay đổi',
  'Session cancelled': 'Buổi học đã bị hủy',
  'Class session cancelled': 'Buổi học đã bị hủy',
  'PT session confirmed': 'Đã xác nhận buổi tập PT',
  'PT session cancelled': 'Buổi tập PT đã bị hủy',
  'Support request created': 'Có yêu cầu hỗ trợ mới',
  'Support request updated': 'Cập nhật yêu cầu hỗ trợ',
  'Support request reply': 'Phản hồi yêu cầu hỗ trợ',
  'Workout plan shared': 'Kế hoạch tập luyện mới',
  'Workout plan assigned': 'Bạn có kế hoạch tập luyện mới',
  'Workout result recorded': 'Đã ghi nhận kết quả buổi tập',
};

export function translateNotificationTitle(title) {
  const clean = String(title || '').trim();
  if (!clean) return 'Thông báo hệ thống';
  if (NOTI_TITLE_EXACT[clean]) return NOTI_TITLE_EXACT[clean];
  return clean;
}

export function translateNotificationMessage(message) {
  const clean = String(message || '').trim();
  if (!clean) return '';

  const exactMap = {
    'Your SePay bank transfer was verified.': 'Giao dịch chuyển khoản SePay của bạn đã được xác nhận.',
    'Your membership is active.': 'Gói thành viên của bạn đã được kích hoạt.',
    'Your membership has been activated.': 'Gói thành viên của bạn đã được kích hoạt.',
    'Your account has been created.': 'Tài khoản của bạn đã được tạo thành công.',
    'Your booking has been confirmed.': 'Lượt đặt lớp của bạn đã được xác nhận.',
    'Your booking has been cancelled.': 'Lượt đặt lớp của bạn đã được hủy.',
    'A coach shared a new workout plan with you.': 'Huấn luyện viên vừa chia sẻ một kế hoạch tập luyện mới cho bạn.',
  };
  if (exactMap[clean]) return exactMap[clean];

  let out = clean;
  out = out.replace(
    /^You recorded payment ([^\s]+) of ([\d,\.]+) VND\.?$/i,
    'Bạn đã ghi nhận thanh toán $1 với số tiền $2 VNĐ.'
  );
  out = out.replace(
    /^A class session you booked moved to (\d{4}-\d{2}-\d{2}) at (\d{2}:\d{2})\.?$/i,
    'Buổi học bạn đã đặt vừa được dời sang ngày $1 lúc $2.'
  );
  out = out.replace(
    /^A class session booked for (\d{4}-\d{2}-\d{2}) was cancelled\.?$/i,
    'Buổi học bạn đã đặt vào ngày $1 đã bị hủy.'
  );
  out = out.replace(
    /^Your membership (.+?) expires on (\d{4}-\d{2}-\d{2})\.?$/i,
    'Gói thành viên $1 của bạn sẽ hết hạn vào ngày $2.'
  );
  out = out.replace(
    /^Your membership (.+?) has expired\.?$/i,
    'Gói thành viên $1 của bạn đã hết hạn.'
  );

  return out;
}
