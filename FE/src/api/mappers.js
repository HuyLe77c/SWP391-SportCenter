import dayjs from 'dayjs';
import { ROLES } from '@/constants/roles';
import { mapBackendRoleToFe } from '@/contexts/AuthContext';

const initials = (name) =>
  (name || 'U')
    .trim()
    .split(/\s+/)
    .slice(-2)
    .map((w) => w[0]?.toUpperCase() || '')
    .join('');

const DAY_LABELS = ['CN', '2', '3', '4', '5', '6', '7'];

export function mapMemberDto(m) {
  return {
    id: m.memberId,
    memberId: m.memberId,
    userId: m.userId,
    memberNumber: m.memberNumber,
    fullName: m.fullName,
    email: m.email || '',
    phone: m.phoneNumber || '',
    role: ROLES.MEMBER,
    status: m.status === 'Blocked' || m.status === 'Inactive' ? 'Locked' : 'Active',
    goal: m.notes || '',
    avatar: initials(m.fullName),
    raw: m,
  };
}

export function mapEmployeeDto(e) {
  const isCoachDto = Boolean(e.coachId && !e.employeeId);
  const resolvedId = e.employeeId || e.coachId;
  const pos = String(e.position || '').toLowerCase();
  const isManagerPos =
    pos.includes('manager') || pos.includes('quản lý') || pos.includes('giám đốc');
  const role =
    e.isCoach || isCoachDto
      ? ROLES.COACH
      : isManagerPos
        ? ROLES.MANAGER
        : ROLES.RECEPTIONIST;
  return {
    id: resolvedId,
    employeeId: resolvedId,
    coachId: e.coachId || (role === ROLES.COACH ? resolvedId : null),
    userId: e.userId,
    employeeNumber: e.employeeNumber,
    fullName: e.fullName,
    email: e.email || '',
    phone: e.phoneNumber || '',
    role,
    specialty:
      e.coachProfile?.specialization ||
      e.coachProfile?.specialties ||
      e.specialization ||
      e.position ||
      '',
    biography: e.coachProfile?.biography || e.biography || '',
    yearsOfExperience: e.coachProfile?.yearsOfExperience ?? e.yearsOfExperience ?? null,
    certification: e.coachProfile?.certification || e.certification || '',
    status: e.status === 'Terminated' || e.status === 'Inactive' ? 'Locked' : 'Active',
    avatar: initials(e.fullName),
    raw: e,
  };
}

export function mapPlanDto(p) {
  let durationDays = Number(p.durationValue || 30);
  const unit = String(p.durationUnit || '').toLowerCase();
  if (unit === 'month' || unit === 'months') durationDays = Number(p.durationValue || 1) * 30;
  if (unit === 'year' || unit === 'years') durationDays = Number(p.durationValue || 1) * 365;
  if (unit === 'week' || unit === 'weeks') durationDays = Number(p.durationValue || 1) * 7;

  const groupBenefit = Array.isArray(p.benefits)
    ? p.benefits.find((b) => String(b.type || '').toLowerCase() === 'groupclass')
    : null;
  const maxClassesPerWeek = groupBenefit
    ? groupBenefit.isUnlimited
      ? 99
      : Number(groupBenefit.value || 99)
    : 99;

  return {
    id: p.planId,
    code: p.code,
    name: p.name,
    price: Number(p.price || 0),
    durationDays,
    maxClassesPerWeek,
    description: p.description || '',
    status: p.isActive ? 'Active' : 'Inactive',
    activeMembers: p.activeMemberCount || 0,
    raw: p,
  };
}

export function mapSportDto(s, idx = 0) {
  const palette = ['#0F766E', '#0369A1', '#B45309', '#4F46E5', '#BE123C'];
  return {
    id: s.sportId,
    code: s.code,
    name: s.name,
    description: s.description || '',
    color: palette[idx % palette.length],
    isActive: s.isActive,
    raw: s,
  };
}

export function mapRoomDto(r) {
  return {
    id: r.roomId,
    roomId: r.roomId,
    code: r.code || '',
    name: r.name || '',
    capacity: Number(r.capacity || 20),
    description: r.description || '',
    status: r.isActive ? 'Active' : 'Maintenance',
    isActive: Boolean(r.isActive),
    createdAt: r.createdAt ? dayjs(r.createdAt).format('YYYY-MM-DD HH:mm') : '',
    raw: r,
  };
}

export function mapSessionOrClassDto(session, fallbackClass = null) {
  const start = session?.startAt ? dayjs(session.startAt) : null;
  const end = session?.endAt ? dayjs(session.endAt) : null;
  const primaryCoach = session?.coaches?.[0];
  const dayCode = start && start.isValid() ? DAY_LABELS[start.day()] : '2';
  const dayOfWeek = dayCode === 'CN' ? 'CN' : `Thứ ${dayCode}`;
  const capacity = Number(session?.capacity || fallbackClass?.defaultCapacity || 20);
  const enrolled = Number(session?.bookedCount || 0);

  return {
    id: session?.sessionId || fallbackClass?.classId,
    sessionId: session?.sessionId || null,
    sessionStatus: session?.status ?? null,
    classStatus: fallbackClass?.status ?? null,
    classId: session?.classId || fallbackClass?.classId,
    name: session?.className || fallbackClass?.className || 'Lớp tập',
    sportId: session?.sportId || fallbackClass?.sportId,
    sportName: session?.sportName || fallbackClass?.sportName || '',
    roomId: session?.location || 'Studio',
    roomName: session?.location || 'Phòng tập chính',
    coachId: primaryCoach?.coachId || primaryCoach?.employeeId || null,
    coachName: primaryCoach?.coachName || primaryCoach?.fullName || 'Chưa phân công',
    dayOfWeek,
    sessionDate: start && start.isValid() ? start.format('DD/MM/YYYY') : '',
    isPast: Boolean(start && start.isValid() && start.isBefore(dayjs())),
    startTime: start && start.isValid() ? start.format('HH:mm') : '08:00',
    endTime: end && end.isValid() ? end.format('HH:mm') : '09:00',
    capacity,
    enrolled,
    status: enrolled >= capacity ? 'Full' : session?.status === 'Cancelled' ? 'Closed' : 'Open',
    raw: session || fallbackClass,
  };
}

const PAYMENT_METHOD_STORE_KEY = 'sporthub_payment_methods_v1';

export function savePaymentMethodLabel(keys, methodLabel) {
  if (!methodLabel) return;
  try {
    const raw = localStorage.getItem(PAYMENT_METHOD_STORE_KEY);
    const map = raw ? JSON.parse(raw) : {};
    (Array.isArray(keys) ? keys : [keys]).filter(Boolean).forEach((k) => {
      map[String(k)] = methodLabel;
    });
    localStorage.setItem(PAYMENT_METHOD_STORE_KEY, JSON.stringify(map));
  } catch {
    // ignore storage errors
  }
}

export function getSavedPaymentMethodLabel(p) {
  try {
    const raw = localStorage.getItem(PAYMENT_METHOD_STORE_KEY);
    if (!raw) return null;
    const map = JSON.parse(raw);
    return (
      (p?.paymentId && map[String(p.paymentId)]) ||
      (p?.paymentNumber && map[String(p.paymentNumber)]) ||
      null
    );
  } catch {
    return null;
  }
}

export function mapPaymentDto(p) {
  const methodMap = {
    Cash: 'Tiền mặt',
    BankTransfer: 'Quét mã VietQR',
    Card: 'Thẻ quốc tế / Visa',
    VietQR: 'Quét mã VietQR',
    DomesticCard: 'Thẻ nội địa',
  };
  const savedLabel = getSavedPaymentMethodLabel(p);
  return {
    id: p.paymentNumber || p.paymentId,
    paymentId: p.paymentId,
    orderId: p.orderId,
    memberId: p.memberId,
    memberName: p.memberName || 'Thành viên',
    itemName: p.orderNumber ? `Đơn hàng ${p.orderNumber}` : 'Thanh toán dịch vụ',
    amount: Number(p.amount || 0),
    method: savedLabel || methodMap[p.method] || p.method || 'Tiền mặt',
    status: p.status === 'Succeeded' ? 'Paid' : 'Pending',
    createdAt: p.paidAt || p.createdAt ? dayjs(p.paidAt || p.createdAt).format('YYYY-MM-DD HH:mm') : '',
    cashier: p.receivedByName || 'Hệ thống',
    receiptCode: p.receiptCode || '',
    raw: p,
  };
}

export function mapAuditLogDto(a) {
  return {
    id: a.changeId,
    actor: a.actorEmail || a.actorUserId || 'Hệ thống',
    action: `${a.action} ${a.recordType || ''}`.trim(),
    module: a.recordType || 'System',
    timestamp: a.createdAt ? dayjs(a.createdAt).format('YYYY-MM-DD HH:mm') : '',
    detail: a.reason || '',
    raw: a,
  };
}

export function mapNotificationDto(n) {
  return {
    id: n.notificationId,
    title: n.title,
    content: n.message,
    time: n.createdAt ? dayjs(n.createdAt).format('DD/MM HH:mm') : '',
    read: Boolean(n.isRead),
    type: (n.type || 'general').toLowerCase(),
    raw: n,
  };
}

export function mapWorkoutPlanDto(wp) {
  let exercises = [];
  try {
    exercises = wp.itemsJson ? JSON.parse(wp.itemsJson) : [];
  } catch {
    exercises = [];
  }
  return {
    id: wp.workoutPlanId,
    coachId: wp.coachId,
    coachName: 'Huấn luyện viên',
    title: wp.name,
    scope: wp.memberId ? 'Individual' : 'Class',
    targetId: wp.memberId,
    targetName: wp.memberName || 'Học viên',
    level: 'Trung bình',
    durationWeeks:
      wp.startDate && wp.endDate
        ? Math.max(1, Math.round(dayjs(wp.endDate).diff(dayjs(wp.startDate), 'day') / 7))
        : 4,
    goal: wp.goal || '',
    createdAt: wp.createdAt ? dayjs(wp.createdAt).format('YYYY-MM-DD') : '',
    exercises: Array.isArray(exercises) ? exercises : [],
    raw: wp,
  };
}

export function mapWorkoutResultDto(r) {
  return {
    id: r.workoutResultId || r.resultId || r.id,
    coachId: r.coachId,
    coachName: r.coachName || 'Huấn luyện viên',
    memberId: r.memberId,
    memberName: r.memberName || 'Học viên',
    classId: r.workoutPlanId || r.ptSessionId,
    className: r.workoutPlanName || r.exerciseName || 'Buổi tập',
    date: r.performedAt ? dayjs(r.performedAt).format('YYYY-MM-DD') : '',
    durationMins: r.actualDurationSeconds ? Math.round(r.actualDurationSeconds / 60) : 60,
    caloriesBurned: 0,
    completionRate: r.status === 'Complete' ? 100 : r.status === 'Partial' ? 60 : 0,
    metrics: [
      r.actualSets ? `${r.actualSets} hiệp` : null,
      r.actualRepetitions ? `${r.actualRepetitions} lần` : null,
      r.actualWeight ? `${r.actualWeight} kg` : null,
    ]
      .filter(Boolean)
      .join(' · ') || r.status || '',
    progressStatus:
      r.status === 'Complete'
        ? 'Vượt mục tiêu'
        : r.status === 'Partial'
          ? 'Đúng tiến độ'
          : 'Cần cố gắng',
    rating: Number(r.rating || 4),
    feedback: r.notes || '',
    raw: r,
  };
}

export function mapRevenueReportToSeries(report) {
  const rows = report?.rows;
  if (!Array.isArray(rows) || rows.length === 0) return [];
  return rows.map((row) => ({
    month: row.date ? dayjs(row.date).format('DD/MM') : row.period || '',
    revenue: Number(row.collectedAmount ?? row.amount ?? 0),
    members: Number(row.paymentCount ?? row.count ?? 0),
  }));
}

export function mapRolePermissionsMatrix(apiResponse, fallbackMatrix) {
  const matrix = apiResponse?.matrix;
  if (!matrix || typeof matrix !== 'object') return fallbackMatrix;
  const mapped = { ...fallbackMatrix };
  for (const [beRole, modules] of Object.entries(matrix)) {
    const feRole = mapBackendRoleToFe(beRole);
    if (modules && typeof modules === 'object') {
      mapped[feRole] = {
        ...(fallbackMatrix?.[feRole] || {}),
        ...modules,
      };
    }
  }
  return mapped;
}

const SUPPORT_CATEGORY_TO_BE = {
  'Tài khoản': 'Account',
  'Bảo lưu gói': 'Membership',
  'Gói tập & Thanh toán': 'Membership',
  'Lịch lớp học': 'Booking',
  'Hóa đơn / Thanh toán': 'Payment',
  'Huấn luyện & Giáo án': 'Training',
  'Tủ đồ / Thiết bị': 'Technical',
  'Tủ đồ & Tiện ích': 'Technical',
  'Phản hồi dịch vụ': 'Other',
};

const SUPPORT_CATEGORY_TO_VI = {
  Account: 'Tài khoản',
  Membership: 'Bảo lưu / Gói tập',
  Booking: 'Lịch lớp học',
  Payment: 'Hóa đơn / Thanh toán',
  Training: 'Huấn luyện & Giáo án',
  Technical: 'Tủ đồ / Thiết bị',
  Other: 'Phản hồi dịch vụ',
};

export function mapFeSupportCategoryToBe(cat) {
  if (!cat) return 'Other';
  if (SUPPORT_CATEGORY_TO_VI[cat]) return cat;
  return SUPPORT_CATEGORY_TO_BE[cat] || 'Other';
}

export function mapBeSupportStatusToFe(status) {
  if (status === 'Open') return 'New';
  if (status === 'InProgress') return 'In Progress';
  if (status === 'Resolved') return 'Resolved';
  if (status === 'Closed') return 'Closed';
  return status || 'New';
}

export function mapFeSupportStatusToBe(status) {
  if (status === 'New' || status === 'Open') return 'Open';
  if (status === 'In Progress' || status === 'InProgress') return 'InProgress';
  if (status === 'Resolved') return 'Resolved';
  if (status === 'Closed') return 'Closed';
  return status || 'InProgress';
}

export function mapSupportRequestDto(sr) {
  return {
    id: sr.requestCode || sr.supportRequestId,
    supportRequestId: sr.supportRequestId,
    requestCode: sr.requestCode || sr.supportRequestId,
    memberId: sr.memberId,
    memberName: sr.memberName || 'Hội viên',
    phone: sr.memberPhone || '',
    category: SUPPORT_CATEGORY_TO_VI[sr.category] || sr.category || 'Khác',
    rawCategory: sr.category || 'Other',
    priority: sr.category === 'Payment' || sr.category === 'Account' ? 'Cao' : 'Trung bình',
    title: sr.subject || '',
    subject: sr.subject || '',
    description: sr.description || '',
    detail: sr.description || '',
    status: mapBeSupportStatusToFe(sr.status),
    rawStatus: sr.status,
    handledBy: sr.assignedToName || 'Chưa phân công',
    assignedToUserId: sr.assignedToUserId || null,
    relatedType: sr.relatedType || null,
    relatedId: sr.relatedId || null,
    createdAt: sr.createdAt ? dayjs(sr.createdAt).format('YYYY-MM-DD HH:mm') : '',
    resolvedAt: sr.resolvedAt ? dayjs(sr.resolvedAt).format('YYYY-MM-DD HH:mm') : null,
    replyCount: Number(sr.replyCount || 0),
    replies: Array.isArray(sr.replies)
      ? sr.replies.map((rp) => ({
          id: rp.replyId,
          senderUserId: rp.senderUserId,
          senderName: rp.senderName || 'Người dùng',
          senderKind: rp.senderKind || 'Staff',
          body: rp.body || '',
          createdAt: rp.createdAt ? dayjs(rp.createdAt).format('YYYY-MM-DD HH:mm') : '',
        }))
      : [],
    raw: sr,
  };
}

export function mapCheckInDayDto(dayRes) {
  const sessions = Array.isArray(dayRes?.sessions) ? dayRes.sessions : [];
  const todayCheckinBookings = [];
  const checkins = [];

  sessions.forEach((session) => {
    const startFmt = session.startAt ? dayjs(session.startAt).format('HH:mm') : '';
    const endFmt = session.endAt ? dayjs(session.endAt).format('HH:mm') : '';
    const bookings = Array.isArray(session.bookings) ? session.bookings : [];

    bookings.forEach((b) => {
      const row = {
        bookingId: b.bookingId,
        bookingNumber: b.bookingNumber,
        sessionId: session.sessionId,
        className: session.className,
        sportName: session.sportName,
        timeWindow: startFmt && endFmt ? `${startFmt}–${endFmt}` : startFmt,
        location: session.location || '',
        memberId: b.memberId,
        memberName: b.memberName,
        phone: b.memberPhone || '—',
        membershipStatus: b.membershipStatus ?? null,
        attendanceId: b.attendanceId || null,
        attendanceStatus: b.attendanceStatus || null,
        checkInAt: b.checkInAt ? dayjs(b.checkInAt).format('YYYY-MM-DD HH:mm') : null,
        isLocked: Boolean(b.isLocked),
        checkedIn: Boolean(b.checkInAt || b.attendanceId),
      };
      todayCheckinBookings.push(row);

      if (row.checkedIn) {
        checkins.push({
          id: b.attendanceId || b.bookingId,
          bookingId: b.bookingId,
          bookingNumber: b.bookingNumber,
          memberId: b.memberId,
          memberName: b.memberName,
          phone: b.memberPhone || '—',
          membershipPackage: `${session.className}${row.timeWindow ? ` (${row.timeWindow})` : ''}`,
          checkedInAt: row.checkInAt || dayjs().format('YYYY-MM-DD HH:mm'),
          staffName: 'Lễ tân (API)',
          status: b.attendanceStatus || 'Present',
        });
      }
    });
  });

  return { todayCheckinBookings, checkins };
}

export function mapMemberAttendanceDto(a) {
  return {
    id: a.attendanceId,
    date: a.startAt ? dayjs(a.startAt).format('YYYY-MM-DD') : a.recordedAt ? dayjs(a.recordedAt).format('YYYY-MM-DD') : '',
    className: a.title || 'Buổi tập',
    location: a.location || '',
    bookingNumber: a.bookingNumber || '',
    status: a.status || 'Present',
    note: a.notes || '—',
    checkInAt: a.checkInAt ? dayjs(a.checkInAt).format('HH:mm DD/MM/YYYY') : null,
    raw: a,
  };
}
