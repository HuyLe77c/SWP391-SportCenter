export const ROLES = {
  MANAGER: 'Manager',
  COACH: 'Coach',
  MEMBER: 'Member',
  RECEPTIONIST: 'Receptionist',
};

export const ROLE_META = {
  [ROLES.MANAGER]: {
    label: 'Quản lý Trung tâm',
    shortLabel: 'Manager',
    color: '#6366f1',
    tagColor: 'geekblue',
    homePath: '/manager/dashboard',
  },
  [ROLES.COACH]: {
    label: 'Huấn luyện viên',
    shortLabel: 'Coach',
    color: '#10b981',
    tagColor: 'green',
    homePath: '/coach/schedule',
  },
  [ROLES.MEMBER]: {
    label: 'Học viên / Thành viên',
    shortLabel: 'Member',
    color: '#0ea5e9',
    tagColor: 'blue',
    homePath: '/member/schedule',
  },
  [ROLES.RECEPTIONIST]: {
    label: 'Nhân viên Lễ tân',
    shortLabel: 'Receptionist',
    color: '#f59e0b',
    tagColor: 'gold',
    homePath: '/receptionist/members',
  },
};

/**
 * Menu sidebar theo từng vai trò — khớp đủ 32 đầu việc của đề bài SWP391.
 * Mỗi item có owner ('FE1' | 'FE2') để team dễ theo dõi phân công.
 */
export const ROLE_MENUS = {
  [ROLES.MANAGER]: [
    { key: '/manager/dashboard', label: 'Tổng quan & Báo cáo', icon: 'BarChart3', owner: 'FE1' },
    { key: '/manager/users', label: 'Thành viên & Nhân sự', icon: 'Users', owner: 'FE1' },
    { key: '/manager/packages', label: 'Gói thành viên & Học phí', icon: 'CreditCard', owner: 'FE1' },
    { key: '/manager/classes', label: 'Lớp học, Bộ môn & Phòng', icon: 'CalendarDays', owner: 'FE1' },
    { key: '/payment/transactions', label: 'Thanh toán & Hóa đơn', icon: 'Receipt', owner: 'FE1' },
    { key: '/manager/roles', label: 'Phân quyền hệ thống', icon: 'ShieldCheck', owner: 'FE1' },
    { key: '/manager/audit-logs', label: 'Lịch sử thao tác', icon: 'History', owner: 'FE1' },
  ],
  [ROLES.COACH]: [
    { key: '/coach/schedule', label: 'Lịch dạy & Lớp phụ trách', icon: 'CalendarDays', owner: 'FE1' },
    { key: '/coach/students', label: 'Học viên & Mục tiêu', icon: 'Users', owner: 'FE1' },
    { key: '/coach/plans', label: 'Kế hoạch tập luyện', icon: 'ClipboardList', owner: 'FE1' },
    { key: '/coach/attendance', label: 'Điểm danh buổi tập', icon: 'CheckSquare', owner: 'FE1' },
    { key: '/coach/results', label: 'Kết quả & Đánh giá', icon: 'TrendingUp', owner: 'FE1' },
    { key: '/coach/ai-recommend', label: 'AI Gợi ý bài tập', icon: 'Sparkles', owner: 'FE1' },
  ],
  [ROLES.MEMBER]: [
    { key: '/member/schedule', label: 'Lịch tập cá nhân', icon: 'CalendarDays', owner: 'FE1' },
    { key: '/member/classes', label: 'Đăng ký lớp học', icon: 'BookOpen', owner: 'FE1' },
    { key: '/member/packages', label: 'Gói thành viên', icon: 'CreditCard', owner: 'FE2' },
    { key: '/member/training', label: 'Kế hoạch & Kết quả tập', icon: 'TrendingUp', owner: 'FE2' },
    { key: '/payment/transactions', label: 'Lịch sử thanh toán', icon: 'Receipt', owner: 'FE1' },
    { key: '/member/notices', label: 'Thông báo', icon: 'Bell', owner: 'FE2' },
    { key: '/member/ai-assistant', label: 'Trợ lý AI SportHub', icon: 'Bot', owner: 'FE1' },
  ],
  [ROLES.RECEPTIONIST]: [
    { key: '/receptionist/members', label: 'Quản lý & Đăng ký hội viên', icon: 'UserPlus', owner: 'FE2' },
    { key: '/receptionist/checkin', label: 'Điểm danh tại quầy', icon: 'ScanLine', owner: 'FE2' },
    { key: '/receptionist/booking', label: 'Đặt / Hủy lớp hộ HV', icon: 'CalendarCheck', owner: 'FE2' },
    { key: '/payment/transactions', label: 'Thu phí & In hóa đơn', icon: 'Receipt', owner: 'FE1' },
    { key: '/receptionist/support', label: 'Yêu cầu hỗ trợ', icon: 'Headphones', owner: 'FE2' },
  ],
};
