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
  Terminate: 'Ngưng hoạt động',
  Block: 'Khóa',
  Lock: 'Khóa tài khoản',
  Unlock: 'Mở khóa tài khoản',
  Login: 'Đăng nhập',
  Logout: 'Đăng xuất',
  AssignCoach: 'Phân công HLV',
  Assign: 'Phân công',
  CheckIn: 'Điểm danh tại quầy',
  ConfirmCash: 'Xác nhận thu tiền mặt',
  Confirm: 'Xác nhận',
  EvaluateMember: 'Đánh giá học viên',
  Evaluate: 'Đánh giá',
  Approve: 'Phê duyệt',
  Reply: 'Phản hồi',
  Reschedule: 'Đổi lịch',
  RevokeSessions: 'Thu hồi phiên đăng nhập',
  Revoke: 'Thu hồi',
  Purchase: 'Đăng ký',
  Renew: 'Gia hạn',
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
  Session: 'buổi học',
  Booking: 'lượt đặt lớp',
  CourseBooking: 'khóa học',
  Payment: 'thanh toán',
  CashPayment: 'thanh toán tiền mặt',
  Order: 'đơn hàng',
  WorkoutPlan: 'kế hoạch tập luyện',
  WorkoutResult: 'kết quả buổi tập',
  SupportRequest: 'yêu cầu hỗ trợ',
  Room: 'phòng tập',
  Sport: 'bộ môn',
  RolePermission: 'phân quyền vai trò',
  RolePermissions: 'phân quyền vai trò',
  Attendance: 'điểm danh',
  CheckIn: 'check-in',
  PtSession: 'buổi tập PT',
  Account: 'tài khoản',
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

const CATEGORY_VI = {
  Membership: 'Gói tập',
  Booking: 'Lịch lớp',
  Training: 'Huấn luyện',
  Account: 'Tài khoản',
  Technical: 'Kỹ thuật',
  Payment: 'Thanh toán',
  Other: 'Khác',
};

export function translateAuditAction(action, recordType) {
  const act = String(action || '').trim();
  const rec = String(recordType || '').trim();
  if (AUDIT_ACTION_VI[act]) {
    const recVi = AUDIT_RECORD_VI[rec] || rec;
    return `${AUDIT_ACTION_VI[act]}${recVi ? ` ${recVi}` : ''}`.trim();
  }

  // Hỗ trợ action ghép dạng PascalCase như CreateRoom, DeactivateSport, PublishClass, CreateClassSession...
  const verbs = Object.keys(AUDIT_ACTION_VI).sort((a, b) => b.length - a.length);
  for (const verb of verbs) {
    if (act.startsWith(verb)) {
      const rest = act.slice(verb.length);
      const targetVi = AUDIT_RECORD_VI[rest] || AUDIT_RECORD_VI[rec] || rest || rec;
      return `${AUDIT_ACTION_VI[verb]}${targetVi ? ` ${targetVi}` : ''}`.trim();
    }
  }

  const recVi = AUDIT_RECORD_VI[rec] || rec;
  return `${act}${recVi ? ` ${recVi}` : ''}`.trim();
}

export function translateAuditDetail(reason) {
  let text = String(reason || '').trim();
  if (!text) return '';

  const exactMap = {
    'Room created.': 'Đã tạo phòng tập mới.',
    'Room updated.': 'Đã cập nhật thông tin phòng tập.',
    'Room activated.': 'Đã kích hoạt phòng tập.',
    'Room deactivated.': 'Đã tạm ngưng phòng tập.',
    'Room deleted.': 'Đã xóa phòng tập.',
    'Sport created.': 'Đã tạo bộ môn mới.',
    'Sport updated.': 'Đã cập nhật bộ môn.',
    'Sport activated for new classes.': 'Đã kích hoạt bộ môn cho các lớp học mới.',
    'Sport deactivated. Existing classes and their history stay unchanged.':
      'Đã vô hiệu hóa bộ môn. Các lớp học và lịch sử hiện có vẫn được giữ nguyên.',
    'Class session created with a coach.': 'Đã tạo buổi học và phân công HLV.',
    'Class session created.': 'Đã tạo buổi học mới.',
    'Class session updated.': 'Đã cập nhật buổi học.',
    'Class created.': 'Đã tạo lớp học mới.',
    'Class created as Draft.': 'Đã tạo lớp học ở trạng thái nháp.',
    'Class published.': 'Đã xuất bản lớp học.',
    'Class updated.': 'Đã cập nhật lớp học.',
    'Class paused.': 'Đã tạm ngưng lớp học.',
    'Class archived.': 'Đã lưu trữ lớp học.',
    'Plan created.': 'Đã tạo gói thành viên mới.',
    'Plan updated.': 'Đã cập nhật gói thành viên.',
    'Plan deactivated.': 'Đã ngừng kinh doanh gói thành viên.',
    'Cash payment recorded': 'Đã ghi nhận thanh toán tiền mặt',
    'Cash payment recorded.': 'Đã ghi nhận thanh toán tiền mặt.',
    'Membership activated': 'Đã kích hoạt gói thành viên',
    'Membership activated.': 'Đã kích hoạt gói thành viên.',
    'Membership renewed': 'Đã gia hạn gói thành viên',
    'Membership renewed.': 'Đã gia hạn gói thành viên.',
    'Support request created': 'Đã tạo yêu cầu hỗ trợ',
    'Support request created.': 'Đã tạo yêu cầu hỗ trợ.',
    'Role permissions updated': 'Đã cập nhật phân quyền vai trò',
    'Role permissions updated.': 'Đã cập nhật phân quyền vai trò.',
    'Account locked by manager': 'Quản lý đã khóa tài khoản',
    'Account unlocked by manager': 'Quản lý đã mở khóa tài khoản',
    'Session cancelled': 'Buổi học đã bị hủy',
    'Booking cancelled': 'Lượt đặt lớp đã bị hủy',
    'Workout plan created.': 'Đã tạo kế hoạch tập luyện.',
    'Workout result recorded.': 'Đã ghi nhận kết quả buổi tập.',
  };
  if (exactMap[text]) return exactMap[text];

  text = text
    .replace(
      /^Class published\.\s*(\d+)\s*future session\(s\) opened for booking\.?$/i,
      'Đã xuất bản lớp học. Đã mở $1 buổi học sắp tới cho hội viên đăng ký.'
    )
    .replace(/^Session cancelled:\s*/i, 'Buổi học đã bị hủy: ')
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
  'New support request': 'Yêu cầu hỗ trợ mới',
  'Support request created': 'Yêu cầu hỗ trợ mới',
  'Support request updated': 'Cập nhật yêu cầu hỗ trợ',
  'Support request reply': 'Phản hồi yêu cầu hỗ trợ',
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
  'Workout plan shared': 'Kế hoạch tập luyện mới',
  'Workout plan assigned': 'Bạn có kế hoạch tập luyện mới',
  'Workout result recorded': 'Đã ghi nhận kết quả buổi tập',
};

export function translateEntitlementReason(reason) {
  const clean = String(reason || '').trim();
  if (!clean) return '';

  const exactMap = {
    'The member has no active membership.': 'Hội viên hiện chưa có gói tập đang hoạt động.',
    'The member has no active membership': 'Hội viên hiện chưa có gói tập đang hoạt động.',
    'Membership has expired.': 'Gói tập của hội viên đã hết hạn.',
    'Membership is suspended.': 'Gói tập của hội viên đang tạm ngưng.',
    'Group class booking is not included in this membership plan.':
      'Gói tập hiện tại không bao gồm quyền đặt lớp nhóm.',
  };

  return exactMap[clean] || clean;
}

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
    'Your SportHub account is verified. Sign in to choose a membership plan and book a class.':
      'Tài khoản SportHub của bạn đã được xác thực. Hãy đăng nhập để chọn gói thành viên và đặt lớp học.',
    'Your SePay bank transfer was verified.':
      'Giao dịch chuyển khoản SePay của bạn đã được xác nhận.',
    'Your membership is active.': 'Gói thành viên của bạn đã được kích hoạt.',
    'Your membership has been activated.': 'Gói thành viên của bạn đã được kích hoạt.',
    'Your account has been created.': 'Tài khoản của bạn đã được tạo thành công.',
    'Your booking has been confirmed.': 'Lượt đặt lớp của bạn đã được xác nhận.',
    'Your booking has been cancelled.': 'Lượt đặt lớp của bạn đã được hủy.',
    'A coach shared a new workout plan with you.':
      'Huấn luyện viên vừa chia sẻ một kế hoạch tập luyện mới cho bạn.',
  };
  if (exactMap[clean]) return exactMap[clean];

  let out = clean;
  out = out.replace(
    /^Request\s+([^\s]+)\s*\(([^)]+)\)\s+is waiting for a handler\.?$/i,
    (_, code, cat) => `Yêu cầu ${code} (${CATEGORY_VI[cat] || cat}) đang chờ người tiếp nhận.`
  );
  out = out.replace(
    /^You recorded payment ([^\s]+) of ([\d,.]+) VND\.?$/i,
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
