import { mergePayment, missingMembershipPayment } from '@/utils/transfer';
import { planTerms, termLabel } from '@/utils/plan';
import { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react';
import dayjs from 'dayjs';
import {
  MOCK_AUDIT_LOGS,
  MOCK_CLASSES,
  MOCK_NOTIFICATIONS,
  MOCK_PACKAGES,
  MOCK_REVENUE_SERIES,
  MOCK_ROOMS,
  MOCK_SPORTS,
  MOCK_TRANSACTIONS,
  MOCK_USERS,
} from '@/mocks/mockData';
import { ROLES } from '@/constants/roles';
import { allowsSingle, allowsCourse } from '@/utils/registrationType';
import { ENV } from '@/config/env';
import { useAuth, mapFeRoleToBackend } from '@/contexts/AuthContext';
import {
  classesApi,
  coachApi,
  frontDeskApi,
  paymentsApi,
  plansApi,
  reportsApi,
  usersApi,
} from '@/api';
import {
  mapAuditLogDto,
  mapCheckInDayDto,
  mapEmployeeDto,
  mapFeSupportCategoryToBe,
  mapFeSupportStatusToBe,
  mapMemberAttendanceDto,
  mapMemberDto,
  mapNotificationDto,
  mapPaymentDto,
  mapPlanDto,
  mapRevenueReportToSeries,
  mapRolePermissionsMatrix,
  mapRoomDto,
  mapSessionOrClassDto,
  mapSportDto,
  mapSupportRequestDto,
  mapWorkoutPlanDto,
  mapWorkoutResultDto,
} from '@/api/mappers';
import { summarizeMemberships } from '@/utils/membership';
import { saveCustomRoomImage } from '@/utils/roomMedia';
import { notify } from '@/utils/notify';

const STORE_KEY = 'sporthub_mock_store_v2';

const DEFAULT_ROLE_PERMISSIONS = {
  [ROLES.MANAGER]: {
    users: { view: true, create: true, edit: true, delete: true },
    packages: { view: true, create: true, edit: true, delete: true },
    classes: { view: true, create: true, edit: true, delete: true },
    payments: { view: true, create: true, edit: true, delete: true },
    reports: { view: true, create: true, edit: true, delete: true },
    roles: { view: true, create: true, edit: true, delete: true },
    audit: { view: true, create: true, edit: true, delete: true },
    coach: { view: true, create: true, edit: true, delete: true },
    operations: { view: true, create: true, edit: true, delete: true },
  },
  [ROLES.RECEPTIONIST]: {
    users: { view: true, create: true, edit: true, delete: false },
    packages: { view: true, create: true, edit: true, delete: false },
    classes: { view: true, create: false, edit: false, delete: false },
    payments: { view: true, create: true, edit: true, delete: false },
    reports: { view: false, create: false, edit: false, delete: false },
    roles: { view: false, create: false, edit: false, delete: false },
    audit: { view: false, create: false, edit: false, delete: false },
    coach: { view: false, create: false, edit: false, delete: false },
    operations: { view: true, create: true, edit: true, delete: false },
  },
  [ROLES.COACH]: {
    users: { view: true, create: false, edit: false, delete: false },
    packages: { view: true, create: false, edit: false, delete: false },
    classes: { view: true, create: false, edit: false, delete: false },
    payments: { view: false, create: false, edit: false, delete: false },
    reports: { view: true, create: false, edit: false, delete: false },
    roles: { view: false, create: false, edit: false, delete: false },
    audit: { view: false, create: false, edit: false, delete: false },
    coach: { view: true, create: true, edit: true, delete: false },
    operations: { view: true, create: true, edit: true, delete: false },
  },
  [ROLES.MEMBER]: {
    users: { view: true, create: false, edit: false, delete: false },
    packages: { view: true, create: false, edit: false, delete: false },
    classes: { view: true, create: false, edit: false, delete: false },
    payments: { view: true, create: true, edit: false, delete: false },
    reports: { view: false, create: false, edit: false, delete: false },
    roles: { view: false, create: false, edit: false, delete: false },
    audit: { view: false, create: false, edit: false, delete: false },
    coach: { view: false, create: false, edit: false, delete: false },
    operations: { view: true, create: true, edit: true, delete: false },
  },
};

const INITIAL_BOOKINGS = [
  { id: 1, memberId: 3, classId: 101, bookedAt: '2026-11-28 10:00', status: 'Confirmed' },
  { id: 2, memberId: 3, classId: 102, bookedAt: '2026-11-29 08:30', status: 'Confirmed' },
  { id: 3, memberId: 7, classId: 103, bookedAt: '2026-11-27 16:20', status: 'Confirmed' },
  { id: 4, memberId: 7, classId: 101, bookedAt: '2026-11-28 11:15', status: 'Confirmed' },
  { id: 5, memberId: 8, classId: 103, bookedAt: '2026-11-26 09:00', status: 'Confirmed' },
];

const INITIAL_WORKOUT_PLANS = [
  {
    id: 1,
    coachId: 2,
    coachName: 'Trần Hoàng Long',
    title: 'Lộ trình Đốt Mỡ & Tăng Sức Bền 4 Tuần',
    scope: 'Individual',
    targetId: 3,
    targetName: 'Lê Thị Thu Hà',
    level: 'Trung bình',
    durationWeeks: 4,
    goal: 'Giảm 5kg mỡ & tăng sức bền tim mạch',
    createdAt: '2026-11-25',
    exercises: [
      { name: 'Chạy bộ biến tốc HIIT (Treadmill)', sets: 4, reps: '3 phút chạy / 1 phút đi bộ', note: 'Giữ nhịp tim 145–160 bpm' },
      { name: 'Kettlebell Swing', sets: 4, reps: '15 lần', note: 'Siết core, đẩy hông dứt khoát' },
    ],
  },
];

const INITIAL_ATTENDANCE = [];
const INITIAL_TRAINING_RESULTS = [];
const INITIAL_COACH_MESSAGES = [];

const INITIAL_CHECKINS = [
  {
    id: 1,
    memberId: 3,
    memberName: 'Lê Thị Thu Hà',
    phone: '0987654321',
    membershipPackage: 'Gói Pro 3 Tháng',
    checkedInAt: `${dayjs().format('YYYY-MM-DD')} 07:15`,
    staffName: 'Phạm Bảo Ngọc',
    status: 'Verified',
  },
  {
    id: 2,
    memberId: 7,
    memberName: 'Ngô Quang Huy',
    phone: '0977112233',
    membershipPackage: 'Gói VIP 12 Tháng',
    checkedInAt: `${dayjs().format('YYYY-MM-DD')} 08:40`,
    staffName: 'Phạm Bảo Ngọc',
    status: 'Verified',
  },
];

const INITIAL_SUPPORT_TICKETS = [
  {
    id: 'TK-101',
    memberId: 3,
    memberName: 'Lê Thị Thu Hà',
    phone: '0987654321',
    category: 'Tủ đồ & Tiện ích',
    priority: 'Medium',
    subject: 'Quên mã khóa tủ đồ số 24 khu nữ',
    detail: 'Hội viên nhờ lễ tân hỗ trợ reset khóa tủ đồ cá nhân sau buổi tập CrossFit sáng.',
    status: 'In Progress',
    createdAt: `${dayjs().format('YYYY-MM-DD')} 07:35`,
    handledBy: 'Phạm Bảo Ngọc',
  },
  {
    id: 'TK-102',
    memberId: 8,
    memberName: 'Bùi Thanh Tùng',
    phone: '0966223344',
    category: 'Gói tập & Thanh toán',
    priority: 'High',
    subject: 'Hỏi thủ tục gia hạn gói và mở khóa tài khoản',
    detail: 'Gói Cơ Bản 1 Tháng đã hết hạn, hội viên muốn nâng cấp lên Gói Pro 3 Tháng.',
    status: 'New',
    createdAt: `${dayjs().format('YYYY-MM-DD')} 09:10`,
    handledBy: 'Phạm Bảo Ngọc',
  },
  {
    id: 'TK-103',
    memberId: 7,
    memberName: 'Ngô Quang Huy',
    phone: '0977112233',
    category: 'Lịch lớp học',
    priority: 'Low',
    subject: 'Xin đổi khung giờ lớp Boxing tối Thứ 5 sang sáng Thứ 7',
    detail: 'Đã kiểm tra chỗ trống lớp cuối tuần và hướng dẫn đặt lịch thành công.',
    status: 'Resolved',
    createdAt: `${dayjs().subtract(1, 'day').format('YYYY-MM-DD')} 17:20`,
    handledBy: 'Phạm Bảo Ngọc',
  },
];

/**
 * State sạch hoàn toàn dùng cho chế độ API thật (VITE_USE_MOCK=false)
 * Không bao giờ nạp dữ liệu giả từ MOCK_* khi kết nối Backend thật.
 */
const getEmptyLiveState = () => ({
  users: [],
  packages: [],
  sports: [],
  rooms: [],
  classes: [],
  bookings: [],
  transactions: [],
  revenueSeries: [],
  auditLogs: [],
  notifications: [],
  rolePermissions: DEFAULT_ROLE_PERMISSIONS,
  workoutPlans: [],
  attendanceRecords: [],
  trainingResults: [],
  coachMessages: [],
  checkins: [],
  todayCheckinBookings: [],
  supportTickets: [],
  myAttendanceHistory: [],
});

const getDefaultSeed = () => ({
  users: MOCK_USERS,
  packages: MOCK_PACKAGES,
  sports: MOCK_SPORTS,
  rooms: MOCK_ROOMS,
  classes: MOCK_CLASSES,
  bookings: INITIAL_BOOKINGS,
  transactions: MOCK_TRANSACTIONS,
  revenueSeries: MOCK_REVENUE_SERIES,
  auditLogs: MOCK_AUDIT_LOGS,
  notifications: MOCK_NOTIFICATIONS,
  rolePermissions: DEFAULT_ROLE_PERMISSIONS,
  workoutPlans: INITIAL_WORKOUT_PLANS,
  attendanceRecords: INITIAL_ATTENDANCE,
  trainingResults: INITIAL_TRAINING_RESULTS,
  coachMessages: INITIAL_COACH_MESSAGES,
  checkins: INITIAL_CHECKINS,
  todayCheckinBookings: [],
  supportTickets: INITIAL_SUPPORT_TICKETS,
  myAttendanceHistory: [],
});

const getInitialState = () => {
  if (!ENV.USE_MOCK) {
    return getEmptyLiveState();
  }
  const defaults = getDefaultSeed();
  try {
    const raw = localStorage.getItem(STORE_KEY);
    if (raw) {
      const parsed = JSON.parse(raw);
      if (parsed && Array.isArray(parsed.users) && Array.isArray(parsed.classes)) {
        return { ...defaults, ...parsed };
      }
    }
  } catch {
    // fallback to default seed
  }
  return defaults;
};

/** Tính DateTimeOffset ISO tiếp theo cho 1 buổi học tương lai (BE từ chối startAt ở quá khứ) */
function computeNextSessionWindow(dayOfWeek, startTime = '18:00', endTime = '19:00') {
  const [sh, sm] = String(startTime || '18:00').split(':').map(Number);
  const [eh, em] = String(endTime || '19:00').split(':').map(Number);

  const dayMap = { CN: 0, '2': 1, '3': 2, '4': 3, '5': 4, '6': 5, '7': 6 };
  const firstToken = String(dayOfWeek || '2')
    .replace(/Thứ\s*/gi, '')
    .split(',')[0]
    ?.trim();
  const targetDow = dayMap[firstToken] ?? 1;

  let candidate = dayjs().hour(sh || 18).minute(sm || 0).second(0).millisecond(0);
  const diff = (targetDow - candidate.day() + 7) % 7;
  candidate = candidate.add(diff, 'day');
  if (!candidate.isAfter(dayjs().add(10, 'minute'))) {
    candidate = candidate.add(7, 'day');
  }

  let end = candidate.hour(eh || (sh || 18) + 1).minute(em || 0);
  if (!end.isAfter(candidate)) {
    end = candidate.add(60, 'minute');
  }

  return {
    startAt: candidate.toISOString(),
    endAt: end.toISOString(),
    durationMinutes: Math.max(15, end.diff(candidate, 'minute')),
  };
}

const DataContext = createContext(null);

export function DataProvider({ children }) {
  const { user, isAuthenticated, role } = useAuth();
  const userRef = useRef(user);
  userRef.current = user;
  const [state, setState] = useState(getInitialState);
  const [apiLoading, setApiLoading] = useState(false);
  // A stale list response must never undo a successful acknowledgement.
  const mergeNotifications = (previous, incoming) => {
    const readIds = new Set(previous.filter(n => n.read).map(n => n.id));
    return incoming.map(mapNotificationDto).map(n => readIds.has(n.id) ? { ...n, read: true } : n);
  };
  const refreshSequence = useRef(0);
  const cancellationsInFlight = useRef(new Set());
  const membershipScope = isAuthenticated ? `${role}:${user?.userId}` : null;
  const membershipSnapshot = state.membershipSnapshot?.scope === membershipScope
    ? state.membershipSnapshot
    : null;

  const recordTransfer = useCallback((tx) => {
    setState((prev) => ({ ...prev, transactions: mergePayment(prev.transactions, tx) }));
  }, []);

  const unmatchedPayment = !ENV.USE_MOCK && role === ROLES.MEMBER && membershipSnapshot
    ? missingMembershipPayment(state.transactions, membershipSnapshot.ownRecords ?? [], user?.memberId)
    : null;
  const unmatchedId = unmatchedPayment?.paymentId;

  // The payment and membership endpoints can be read on opposite sides of a settlement.
  // Retry only the member's own records, never another purchase or activation.
  useEffect(() => {
    if (!unmatchedId) return;
    const controller = new AbortController();
    let timer;
    let attempt = 0;
    const retry = async () => {
      try {
        const records = await plansApi.getMyMemberships(controller.signal);
        if (controller.signal.aborted) return;
        if (records.some((r) => r.paymentId === unmatchedId && r.memberId === user.memberId)) {
          const current = summarizeMemberships(records).selected;
          setState((prev) => {
            if (prev.membershipSnapshot?.scope !== membershipScope) return prev;
            return {
              ...prev,
              membershipSnapshot: {
                ...prev.membershipSnapshot, status: 'Ready', error: null, ownRecords: records,
                byMember: new Map([[user.memberId, records]]),
              },
              users: prev.users.map((u) => u.memberId === user.memberId ? {
                ...u, membershipPackage: current?.planName ?? null,
                membershipExpiry: current?.endAt ?? null,
              } : u),
            };
          });
          return;
        }
      } catch {
        // Keep the reconciliation warning visible while the service is unavailable.
      }
      if (!controller.signal.aborted && ++attempt < 6) timer = setTimeout(retry, 5000);
    };
    retry();
    return () => { controller.abort(); clearTimeout(timer); };
  }, [unmatchedId, membershipScope, user?.memberId]);

  const getMemberMembership = useCallback((member) => {
    if (ENV.USE_MOCK) {
      const plan = state.packages.find((p) => p.id === member?.membershipPlanId || p.name === member?.membershipPackage);
      return summarizeMemberships(member?.membershipPackage ? [{
        planId: member.membershipPlanId,
        priority: plan?.priority ?? 1,
        benefits: plan?.maxClassesPerWeek === 0 ? [] : undefined,
        planName: member.membershipPackage,
        endAt: member.membershipExpiry,
        status: member.membershipStatus,
      }] : []);
    }
    const records = membershipSnapshot?.ownRecords ?? membershipSnapshot?.byMember.get(member?.memberId) ?? [];
    const summary = summarizeMemberships(
      records.map((record) => ({
        ...record,
        priority: state.packages.find((pkg) => pkg.id === record.planId)?.priority,
      })),
      membershipSnapshot?.status || 'Loading',
    );
    return unmatchedPayment ? { ...summary, unmatchedPayment } : summary;
  }, [membershipSnapshot, state.packages, unmatchedPayment]);

  useEffect(() => {
    if (!ENV.USE_MOCK) return;
    try {
      localStorage.setItem(STORE_KEY, JSON.stringify(state));
    } catch {
      // ignore storage quota errors
    }
  }, [state]);

  const refreshClassesSlice = useCallback(async () => {
    if (ENV.USE_MOCK || !isAuthenticated) return;
    try {
      const [sessionsRes, classesRes] = await Promise.allSettled([
        classesApi.getAllClassSessions(),
        classesApi.getAllClasses(),
      ]);
      setState((prev) => {
        const roomByName = new Map(
          (prev.rooms || []).map((r) => [String(r.name || '').trim().toLowerCase(), r])
        );
        const rawSessions =
          sessionsRes.status === 'fulfilled' && Array.isArray(sessionsRes.value) ? sessionsRes.value : [];
        const rawClasses =
          classesRes.status === 'fulfilled' && Array.isArray(classesRes.value) ? classesRes.value : [];
        let nextClasses = prev.classes;
        if (rawSessions.length > 0) {
          const classById = new Map(rawClasses.map((c) => [c.classId, c]));
          nextClasses = rawSessions.map((s) => {
            const mapped = mapSessionOrClassDto(s, classById.get(s.classId) || null);
            const matchedRoom = roomByName.get(String(mapped.roomName || '').trim().toLowerCase());
            return matchedRoom ? { ...mapped, roomId: matchedRoom.id } : mapped;
          });
        } else if (role === ROLES.MEMBER) {
          nextClasses = [];
        } else if (rawClasses.length > 0) {
          nextClasses = rawClasses.map((c) => mapSessionOrClassDto(null, c));
        }
        return { ...prev, classes: nextClasses };
      });
    } catch {
      // ignore slice refresh errors; full refresh will reconcile
    }
  }, [isAuthenticated, role]);

  const refreshSlice = useCallback(async (kind) => {
    if (ENV.USE_MOCK || !isAuthenticated) return;
    try {
      if (kind === 'sports') {
        const list = await classesApi.getSports();
        if (Array.isArray(list)) {
          setState((prev) => ({ ...prev, sports: list.filter((s) => s.isActive !== false).map(mapSportDto) }));
        }
      } else if (kind === 'rooms') {
        const list = await classesApi.getRooms();
        if (Array.isArray(list)) setState((prev) => ({ ...prev, rooms: list.map(mapRoomDto) }));
      } else if (kind === 'plans') {
        const [plansRes, membershipsRes] = await Promise.allSettled([
          plansApi.getPlans(),
          role === ROLES.RECEPTIONIST
            ? plansApi.getAllMemberships()
            : role === ROLES.MANAGER
              ? plansApi.getMemberships()
              : Promise.resolve(null),
        ]);
        if (plansRes.status === 'fulfilled' && Array.isArray(plansRes.value)) {
          const membershipsList =
            membershipsRes.status === 'fulfilled' && Array.isArray(membershipsRes.value)
              ? membershipsRes.value
              : null;
          const activeCountByPlanId = new Map();
          if (membershipsList) {
            for (const ms of membershipsList) {
              if (ms.status === 'Active' && ms.planId) {
                activeCountByPlanId.set(ms.planId, (activeCountByPlanId.get(ms.planId) || 0) + 1);
              }
            }
          }
          setState((prev) => {
            const prevCountById = new Map(
              (prev.packages || []).map((pkg) => [pkg.id, pkg.activeMembers])
            );
            const nextPackages = plansRes.value.map((p) => {
              const mapped = mapPlanDto(p);
              if (membershipsList) {
                return { ...mapped, activeMembers: activeCountByPlanId.get(mapped.id) || 0 };
              }
              const prevCount = prevCountById.get(mapped.id);
              return prevCount !== undefined && mapped.activeMembers === 0
                ? { ...mapped, activeMembers: prevCount }
                : mapped;
            });
            return { ...prev, packages: nextPackages.sort((a, b) => a.priority - b.priority) };
          });
        }
      } else if (kind === 'workoutPlans') {
        const list = await coachApi.getWorkoutPlans();
        if (Array.isArray(list)) setState((prev) => ({ ...prev, workoutPlans: list.map(mapWorkoutPlanDto) }));
      } else if (kind === 'workoutResults') {
        const list = await coachApi.getWorkoutResults();
        if (Array.isArray(list)) setState((prev) => ({ ...prev, trainingResults: list.map(mapWorkoutResultDto) }));
      } else if (kind === 'support') {
        const list = await frontDeskApi.getSupportRequests();
        if (Array.isArray(list)) setState((prev) => ({ ...prev, supportTickets: list.map(mapSupportRequestDto) }));
      } else if (kind === 'checkins') {
        const day = await frontDeskApi.getTodayCheckIns();
        if (day) {
          const mappedDay = mapCheckInDayDto(day);
          setState((prev) => ({
            ...prev,
            todayCheckinBookings: mappedDay.todayCheckinBookings,
            checkins: mappedDay.checkins,
            ...(role === ROLES.RECEPTIONIST ? { checkinDayState: Array.isArray(day.sessions) ? 'loaded' : 'unknown' } : {}),
          }));
        }
      } else if (kind === 'bookings') {
        const [bookingsList, , notificationsRes] = await Promise.allSettled([
          role === ROLES.MEMBER ? classesApi.getAllMyBookings() : Promise.resolve(null),
          refreshClassesSlice(),
          reportsApi.getNotifications(),
        ]);
        const hasBookings = bookingsList.status === 'fulfilled' && Array.isArray(bookingsList.value);
        const hasNotifications =
          notificationsRes.status === 'fulfilled' && Array.isArray(notificationsRes.value);
        if (hasBookings || hasNotifications) {
          setState((prev) => ({
            ...prev,
            ...(hasBookings
              ? {
                  bookings: bookingsList.value.map((b) => ({
                    id: b.bookingId,
                    bookingId: b.bookingId,
                    bookingNumber: b.bookingNumber || '',
                    memberId: b.memberId, membershipId: b.membershipId,
                    classId: b.sessionId || b.classId,
                    courseId: b.classId,
                    sessionId: b.sessionId,
                    classNumber: b.classNumber || '',
                    className: b.className || '',
                    sportName: b.sportName || '',
                    startAt: b.startAt || null,
                    endAt: b.endAt || null,
                    location: b.location || '',
                    sessionStatus: b.sessionStatus || '',
                    bookedAt: b.bookedAt ? dayjs(b.bookedAt).format('YYYY-MM-DD HH:mm') : '',
                    status: b.status === 'Confirmed' ? 'Confirmed' : b.status,
                    cancelledAt: b.cancelledAt || null,
                    cancellationReason: b.cancellationReason || '',
                  })),
                }
              : {}),
            ...(hasNotifications
              ? { notifications: mergeNotifications(prev.notifications ?? [], notificationsRes.value) }
              : {}),
          }));
        }
      }
    } catch {
      // ignore slice refresh errors
    }
  }, [isAuthenticated, role, refreshClassesSlice]);

  // Đồng bộ 100% dữ liệu thật từ Backend .NET khi VITE_USE_MOCK=false
  const refreshFromApi = useCallback(async ({ silent = false } = {}) => {
    if (ENV.USE_MOCK || !isAuthenticated) return;
    const sequence = ++refreshSequence.current;
    if (!silent) setApiLoading(true);
    try {
      const [
        plansRes,
        sportsRes,
        roomsRes,
        sessionsRes,
        classesRes,
        notificationsRes,
        membersRes,
        employeesRes,
        paymentsRes,
        auditRes,
        revenueRes,
        rolesPermRes,
        bookingsRes,
        myMembershipsRes,
        coachesRes,
        coachStudentsRes,
        workoutPlansRes,
        workoutResultsRes,
        checkInsDayRes,
        supportRes,
        myAttendanceRes,
        allMembershipsRes,
      ] = await Promise.allSettled([
        plansApi.getPlans(),
        classesApi.getSports(),
        classesApi.getRooms(),
        classesApi.getAllClassSessions(),
        classesApi.getAllClasses(),
        reportsApi.getNotifications(),
        role === ROLES.RECEPTIONIST ? usersApi.getAllMembers()
          : role === ROLES.MANAGER ? usersApi.getMembers() : Promise.resolve(null),
        role === ROLES.MANAGER ? usersApi.getEmployees() : Promise.resolve(null),
        role !== ROLES.COACH ? paymentsApi.getPayments() : Promise.resolve(null),
        role === ROLES.MANAGER ? reportsApi.getAuditLogs() : Promise.resolve(null),
        role === ROLES.MANAGER ? reportsApi.getRevenueReport() : Promise.resolve(null),
        role === ROLES.MANAGER ? reportsApi.getRolePermissions() : reportsApi.getMyRolePermissions(),
        role === ROLES.MEMBER ? classesApi.getAllMyBookings() : Promise.resolve(null),
        role === ROLES.MEMBER ? plansApi.getMyMemberships() : Promise.resolve(null),
        role === ROLES.MEMBER || role === ROLES.RECEPTIONIST ? usersApi.getCoaches() : Promise.resolve(null),
        role === ROLES.COACH ? coachApi.getMyStudents() : Promise.resolve(null),
        role === ROLES.COACH || role === ROLES.MEMBER ? coachApi.getWorkoutPlans() : Promise.resolve(null),
        role === ROLES.COACH || role === ROLES.MEMBER ? coachApi.getWorkoutResults() : Promise.resolve(null),
        role === ROLES.MANAGER || role === ROLES.RECEPTIONIST ? frontDeskApi.getTodayCheckIns() : Promise.resolve(null),
        role === ROLES.MANAGER || role === ROLES.RECEPTIONIST || role === ROLES.MEMBER
          ? frontDeskApi.getSupportRequests()
          : Promise.resolve(null),
        role === ROLES.MEMBER ? coachApi.getMyAttendanceHistory() : Promise.resolve(null),
        role === ROLES.RECEPTIONIST ? plansApi.getAllMemberships()
          : role === ROLES.MANAGER ? plansApi.getMemberships() : Promise.resolve(null),
      ]);

      if (sequence !== refreshSequence.current) return;
      const collectionErrors = Object.entries({
        users: membersRes, employees: employeesRes, auditLogs: auditRes, payments: paymentsRes,
        memberships: allMembershipsRes, notifications: notificationsRes, support: supportRes,
        plans: plansRes, sessions: sessionsRes, classes: classesRes, students: coachStudentsRes,
        workoutPlans: workoutPlansRes, workoutResults: workoutResultsRes, bookings: bookingsRes,
        myMemberships: myMembershipsRes, attendance: myAttendanceRes,
      }).filter(([, result]) => result.status === 'rejected').map(([key]) => key);
      // Với vai trò Coach, tải thêm danh sách booking của từng buổi học được phân công để hiển thị đúng học viên ở /coach/students, /coach/plans, /coach/attendance, /coach/results
      let coachSessionBookings = null;
      if (role === ROLES.COACH && sessionsRes.status === 'fulfilled' && Array.isArray(sessionsRes.value)) {
        const sessionIds = sessionsRes.value.filter((s) => s.bookedCount !== 0).map((s) => s.sessionId).filter(Boolean);
        if (sessionIds.length > 0) {
          coachSessionBookings = [];
          for (let i = 0; i < sessionIds.length; i += 6) {
            const results = await Promise.allSettled(
              sessionIds.slice(i, i + 6).map((sid) => classesApi.getSessionBookings(sid))
            );
            if (sequence !== refreshSequence.current) return;
            if (results.some(result => result.status === 'rejected')) {
              collectionErrors.push('bookings');
              coachSessionBookings = null;
              break;
            }
            for (const result of results) {
              if (result.status === 'fulfilled') coachSessionBookings.push(...result.value);
            }
          }
        } else {
          coachSessionBookings = [];
        }
      }

      if (sequence !== refreshSequence.current) return;
      if (collectionErrors.length) notify.error('Một số danh sách chưa tải đủ. Vui lòng tải lại trước khi thao tác.');
      setState((prev) => {
        const next = { ...prev, collectionErrors };
        if (role === ROLES.RECEPTIONIST || role === ROLES.MEMBER) {
          const result = role === ROLES.MEMBER ? myMembershipsRes : allMembershipsRes;
          const byMember = new Map();
          if (result.status === 'fulfilled') {
            for (const membership of new Map(result.value.map((record) => [record.membershipId, record])).values()) {
              const records = byMember.get(membership.memberId) || [];
              records.push(membership);
              byMember.set(membership.memberId, records);
            }
          }
          next.membershipSnapshot = {
            scope: membershipScope,
            status: result.status === 'fulfilled' ? 'Ready' : 'Error',
            error: result.reason?.message,
            memberError: role === ROLES.RECEPTIONIST && membersRes.status === 'rejected'
              ? membersRes.reason?.message || 'Không tải được danh sách hội viên.'
              : null,
            byMember,
            ownRecords: role === ROLES.MEMBER && result.status === 'fulfilled' ? result.value : null,
          };
        }

        const allMemberships =
          allMembershipsRes.status === 'fulfilled' && Array.isArray(allMembershipsRes.value)
            ? allMembershipsRes.value
            : [];

        // Đếm số hội viên đang có gói Active theo từng planId và ghép gói hiện tại theo memberId
        const activeCountByPlanId = new Map();
        const activeMembershipByMemberId = new Map();
        for (const ms of allMemberships) {
          if (ms.status === 'Active') {
            if (ms.planId) {
              activeCountByPlanId.set(ms.planId, (activeCountByPlanId.get(ms.planId) || 0) + 1);
            }
            if (ms.memberId && !activeMembershipByMemberId.has(ms.memberId)) {
              activeMembershipByMemberId.set(ms.memberId, ms);
            }
          }
        }
        // A suspended contract or a scheduled term takes precedence over history.
        for (const status of ['Suspended', 'Scheduled', 'Expired', 'Cancelled']) {
          for (const ms of allMemberships) {
            if (ms.status === status && ms.memberId && !activeMembershipByMemberId.has(ms.memberId)) {
              activeMembershipByMemberId.set(ms.memberId, ms);
            }
          }
        }

        if (plansRes.status === 'fulfilled' && Array.isArray(plansRes.value)) {
          next.packages = plansRes.value.map((p) => {
            const mapped = mapPlanDto(p);
            const realCount = activeCountByPlanId.get(mapped.id);
            return realCount !== undefined ? { ...mapped, activeMembers: realCount } : mapped;
          }).sort((a, b) => a.priority - b.priority);
        }
        if (sportsRes.status === 'fulfilled' && Array.isArray(sportsRes.value)) {
          next.sports = sportsRes.value.filter((s) => s.isActive !== false).map(mapSportDto);
        }
        if (roomsRes.status === 'fulfilled' && Array.isArray(roomsRes.value)) {
          next.rooms = roomsRes.value.map(mapRoomDto);
        }

        const roomByName = new Map(
          (next.rooms || []).map((r) => [String(r.name || '').trim().toLowerCase(), r])
        );

        const rawSessions =
          sessionsRes.status === 'fulfilled' && Array.isArray(sessionsRes.value) ? sessionsRes.value : [];
        const rawClasses =
          classesRes.status === 'fulfilled' && Array.isArray(classesRes.value) ? classesRes.value : [];
        if (rawSessions.length > 0) {
          const classById = new Map(rawClasses.map((c) => [c.classId, c]));
          next.classes = rawSessions.map((s) => {
            const mapped = mapSessionOrClassDto(s, classById.get(s.classId) || null);
            const matchedRoom = roomByName.get(String(mapped.roomName || '').trim().toLowerCase());
            return matchedRoom ? { ...mapped, roomId: matchedRoom.id } : mapped;
          });
        } else if (role === ROLES.MEMBER) {
          // Hội viên chỉ hiển thị các buổi học (ClassSessions) sắp diễn ra có sessionId & HLV thật,
          // tuyệt đối không fallback sang Class template (thiếu sessionId và coach)
          next.classes = [];
        } else {
          next.classes = rawClasses.map((c) => mapSessionOrClassDto(null, c));
        }

        if (notificationsRes.status === 'fulfilled' && Array.isArray(notificationsRes.value)) {
          next.notifications = mergeNotifications(prev.notifications ?? [], notificationsRes.value);
        }

        // Users theo từng vai trò
        if (role === ROLES.MANAGER || role === ROLES.RECEPTIONIST) {
          const mappedMembers =
            membersRes.status === 'fulfilled' && Array.isArray(membersRes.value)
              ? [...new Map(membersRes.value.map((member) => [member.memberId, member])).values()].map((m) => {
                  const base = mapMemberDto(m);
                  const ms = role === ROLES.MANAGER ? activeMembershipByMemberId.get(base.memberId) : null;
                  if (!ms) return base;
                  return {
                    ...base,
                    membershipId: ms.membershipId,
                    membershipPlanId: ms.planId,
                    membershipPackage: ms.planNameAtPurchase || ms.planName || null,
                    membershipExpiry: ms.endAt ?? null,
                    membershipStatus: ms.status,
                  };
                })
              : [];
          const mappedEmployees =
            employeesRes.status === 'fulfilled' && Array.isArray(employeesRes.value)
              ? employeesRes.value.map(mapEmployeeDto)
              : [];
          const mappedCoaches =
            role === ROLES.RECEPTIONIST && coachesRes.status === 'fulfilled' && Array.isArray(coachesRes.value)
              ? coachesRes.value.map(mapEmployeeDto)
              : [];
          const staffUserIds = new Set(
            [...mappedEmployees, ...mappedCoaches]
              .filter((e) => e.userId && e.status === 'Active')
              .map((e) => e.userId)
          );
          const uniqueMembers = mappedMembers.filter((m) => !m.userId || !staffUserIds.has(m.userId));
          next.users = [...mappedEmployees, ...mappedCoaches, ...uniqueMembers];
        } else if (role === ROLES.COACH) {
          const students =
            coachStudentsRes.status === 'fulfilled' && Array.isArray(coachStudentsRes.value)
              ? coachStudentsRes.value.map(mapMemberDto)
              : [];
          next.users = students;
        } else if (role === ROLES.MEMBER) {
          const activeMembership =
            myMembershipsRes.status === 'fulfilled' && Array.isArray(myMembershipsRes.value)
              ? summarizeMemberships(myMembershipsRes.value).selected
              : null;
          const currentUser = userRef.current;
          const selfUser = currentUser
            ? {
                ...currentUser,
                membershipPackage: activeMembership?.planNameAtPurchase || activeMembership?.planName || null,
                membershipExpiry: activeMembership?.endAt ?? null,
              }
            : null;
          const coaches =
            coachesRes.status === 'fulfilled' && Array.isArray(coachesRes.value)
              ? coachesRes.value.map(mapEmployeeDto)
              : [];
          next.users = [...(selfUser ? [selfUser] : []), ...coaches];
        }

        if (paymentsRes.status === 'fulfilled' && Array.isArray(paymentsRes.value)) {
          const transactions = paymentsRes.value.map(mapPaymentDto);
          // A slower list request can still show Pending after the detail endpoint has settled.
          const paid = new Map(prev.transactions.filter((tx) => tx.status === 'Paid')
            .map((tx) => [tx.paymentId, tx]));
          next.transactions = transactions.map((tx) =>
            tx.status === 'Pending' && paid.get(tx.paymentId)?.memberId === tx.memberId
              ? paid.get(tx.paymentId) ?? tx : tx
          );
        }
        if (auditRes.status === 'fulfilled' && Array.isArray(auditRes.value)) {
          next.auditLogs = auditRes.value.map(mapAuditLogDto);
        }
        if (revenueRes.status === 'fulfilled' && revenueRes.value) {
          next.revenueSeries = mapRevenueReportToSeries(revenueRes.value);
        }
        if (rolesPermRes.status === 'fulfilled' && rolesPermRes.value) {
          if (rolesPermRes.value.matrix) {
            next.rolePermissions = mapRolePermissionsMatrix(rolesPermRes.value, DEFAULT_ROLE_PERMISSIONS);
          } else if (rolesPermRes.value.modules && role) {
            next.rolePermissions = {
              ...prev.rolePermissions,
              [role]: {
                ...(prev.rolePermissions?.[role] || {}),
                ...rolesPermRes.value.modules,
              },
            };
          }
        }
        if (bookingsRes.status === 'fulfilled' && Array.isArray(bookingsRes.value)) {
          next.bookings = bookingsRes.value.map((b) => ({
            id: b.bookingId,
            bookingId: b.bookingId,
            bookingNumber: b.bookingNumber || '',
            memberId: b.memberId, membershipId: b.membershipId,
            classId: b.sessionId || b.classId,
            courseId: b.classId,
            sessionId: b.sessionId,
            classNumber: b.classNumber || '',
            className: b.className || '',
            sportName: b.sportName || '',
            startAt: b.startAt || null,
            endAt: b.endAt || null,
            location: b.location || '',
            sessionStatus: b.sessionStatus || '',
            bookedAt: b.bookedAt ? dayjs(b.bookedAt).format('YYYY-MM-DD HH:mm') : '',
            status: b.status === 'Confirmed' ? 'Confirmed' : b.status,
            cancelledAt: b.cancelledAt || null,
            cancellationReason: b.cancellationReason || '',
          }));
        } else if (Array.isArray(coachSessionBookings)) {
          next.bookings = coachSessionBookings.map((b) => ({
            id: b.bookingId,
            bookingId: b.bookingId,
            memberId: b.memberId, membershipId: b.membershipId,
            memberName: b.memberName,
            classId: b.sessionId || b.classId,
            courseId: b.classId,
            sessionId: b.sessionId,
            bookedAt: b.bookedAt ? dayjs(b.bookedAt).format('YYYY-MM-DD HH:mm') : '',
            status: b.status === 'Confirmed' ? 'Confirmed' : b.status,
          }));
        }
        if (workoutPlansRes.status === 'fulfilled' && Array.isArray(workoutPlansRes.value)) {
          next.workoutPlans = workoutPlansRes.value.map(mapWorkoutPlanDto);
        }
        if (workoutResultsRes.status === 'fulfilled' && Array.isArray(workoutResultsRes.value)) {
          next.trainingResults = workoutResultsRes.value.map(mapWorkoutResultDto);
        }
        if (role === ROLES.RECEPTIONIST) {
          next.checkinDayState = checkInsDayRes.status === 'rejected'
            ? 'error'
            : Array.isArray(checkInsDayRes.value?.sessions) ? 'loaded' : 'unknown';
        }
        if (checkInsDayRes.status === 'fulfilled' && checkInsDayRes.value) {
          const mappedDay = mapCheckInDayDto(checkInsDayRes.value);
          next.todayCheckinBookings = mappedDay.todayCheckinBookings;
          next.checkins = mappedDay.checkins;
        }
        if (supportRes.status === 'fulfilled' && Array.isArray(supportRes.value)) {
          next.supportTickets = supportRes.value.map(mapSupportRequestDto);
        }
        if (myAttendanceRes.status === 'fulfilled' && Array.isArray(myAttendanceRes.value)) {
          next.myAttendanceHistory = myAttendanceRes.value.map(mapMemberAttendanceDto);
        }

        return next;
      });
    } finally {
      if (sequence === refreshSequence.current) setApiLoading(false);
    }
  }, [isAuthenticated, role, user?.userId, membershipScope]);

  useEffect(() => {
    if (ENV.USE_MOCK) return;
    if (isAuthenticated) {
      refreshFromApi();
    } else {
      setState(getEmptyLiveState());
    }
  }, [isAuthenticated, user?.userId, role, refreshFromApi]);

  const nowStr = () => dayjs().format('YYYY-MM-DD HH:mm');

  const appendAudit = (prev, actor, action, module, detail) => [
    {
      id: Date.now() + Math.floor(Math.random() * 1000),
      actor: actor || 'Hệ thống',
      action,
      module,
      timestamp: nowStr(),
      detail,
    },
    ...prev.auditLogs,
  ];

  // ===================== FLOW 1: USERS =====================
  const saveUser = async (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      try {
        const isCreating = !payload.memberId && !payload.employeeId;
        const existingUser = state.users.find((u) => u.id === payload.id);
        const isSelf =
          Boolean(existingUser) &&
          (existingUser.id === user?.id || (existingUser.userId && existingUser.userId === user?.userId));

        // Chặn tạo thêm tài khoản Manager hoặc nâng role người khác lên Manager
        if (payload.role === ROLES.MANAGER && (isCreating || existingUser?.role !== ROLES.MANAGER)) {
          return {
            ok: false,
            message: 'Không được phép tạo thêm tài khoản Quản lý hoặc nâng vai trò người khác lên Quản lý.',
          };
        }

        // Chặn Manager tự sửa role của bản thân hoặc sửa role / khóa tài khoản Manager khác
        if (existingUser && payload.role && payload.role !== existingUser.role) {
          if (isSelf) {
            return { ok: false, message: 'Không được phép tự chỉnh sửa vai trò của chính mình.' };
          }
          if (existingUser.role === ROLES.MANAGER) {
            return { ok: false, message: 'Không được phép thay đổi vai trò của tài khoản Quản lý Trung tâm.' };
          }
        }
        if (
          existingUser &&
          existingUser.role === ROLES.MANAGER &&
          payload.status === 'Locked' &&
          existingUser.status !== 'Locked'
        ) {
          return { ok: false, message: 'Không được phép khóa tài khoản Quản lý Trung tâm.' };
        }

        const isExistingMember = Boolean(payload.memberId);
        const isExistingEmployee = Boolean(payload.employeeId);
        const isMember = isExistingMember || (!isExistingEmployee && payload.role === ROLES.MEMBER);
        let createdDto = null;
        let warningMsg = '';

        if (isMember) {
          if (payload.memberId) {
            // Chỉ gửi các trường thực sự thay đổi (partial PATCH — không bắt buộc sửa hết)
            const patch = {};
            const nextName = payload.fullName?.trim();
            const nextEmail = payload.email?.trim() || null;
            const nextPhone = payload.phone?.trim();
            const nextNotes = payload.goal?.trim() ?? null;
            if (nextName && nextName !== existingUser?.fullName) patch.fullName = nextName;
            if (nextEmail !== (existingUser?.email || null)) patch.email = nextEmail;
            if (nextPhone && nextPhone !== existingUser?.phone) patch.phoneNumber = nextPhone;
            if (nextNotes !== (existingUser?.goal || null)) patch.notes = nextNotes;

            if (Object.keys(patch).length > 0) {
              createdDto = await usersApi.updateMember(payload.memberId, patch);
            }

            // Nếu đổi vai trò từ Member -> Coach hoặc Receptionist trên hội viên đã có userId
            if (existingUser?.userId && payload.role && payload.role !== ROLES.MEMBER) {
              const beRole = mapFeRoleToBackend(payload.role);
              await usersApi.updateUserRoles(existingUser.userId, [beRole]);
              try {
                await usersApi.createEmployee({
                  fullName: (payload.fullName || existingUser.fullName || '').trim(),
                  email: (payload.email || existingUser.email || '').trim(),
                  phoneNumber: (payload.phone || existingUser.phone || '').trim(),
                  position: payload.specialty || (beRole === 'Coach' ? 'Huấn luyện viên' : 'Lễ tân'),
                  hireDate: dayjs().format('YYYY-MM-DD'),
                  role: beRole,
                  userId: existingUser.userId,
                  coachProfile:
                    beRole === 'Coach'
                      ? {
                          specialization: payload.specialty || 'Huấn luyện thể hình',
                          yearsOfExperience: 1,
                          isPublic: true,
                        }
                      : null,
                });
              } catch {
                // Bỏ qua nếu đã có hồ sơ Employee cho userId/SĐT này
              }
            }
          } else {
            createdDto = await usersApi.createMember({
              fullName: payload.fullName?.trim(),
              email: payload.email?.trim() || null,
              phoneNumber: payload.phone?.trim(),
              notes: payload.goal || null,
            });
            // Tự động cấp tài khoản đăng nhập (Users) khi có email
            if (createdDto?.memberId && payload.email?.trim()) {
              try {
                createdDto = await usersApi.provisionMemberAccount(createdDto.memberId);
              } catch (provErr) {
                warningMsg = `Đã lưu hồ sơ hội viên nhưng chưa cấp được tài khoản đăng nhập: ${provErr.message}`;
              }
            }
          }

          const targetMemberId = createdDto?.memberId || payload.memberId;

          // Đồng bộ thay đổi trạng thái Active/Locked nếu sửa trực tiếp trong Modal
          if (existingUser && payload.status && payload.status !== existingUser.status) {
            const wantLock = payload.status === 'Locked';
            if (wantLock) {
              await usersApi.blockMember(targetMemberId);
              if (existingUser.userId) await usersApi.lockAccount(existingUser.userId);
            } else {
              await usersApi.activateMember(targetMemberId);
              if (existingUser.userId) await usersApi.unlockAccount(existingUser.userId);
            }
          }
        } else if (payload.employeeId) {
          // Chỉ gửi các trường thực sự thay đổi (partial PATCH — cho phép chỉ đổi 1 trường như Email hoặc Role)
          const patch = {};
          const nextName = payload.fullName?.trim();
          const nextEmail = payload.email?.trim();
          const nextPhone = payload.phone?.trim();
          const nextPosition = payload.specialty?.trim();
          if (nextName && nextName !== existingUser?.fullName) patch.fullName = nextName;
          if (nextEmail && nextEmail !== existingUser?.email) patch.email = nextEmail;
          if (nextPhone && nextPhone !== existingUser?.phone) patch.phoneNumber = nextPhone;
          if (nextPosition && nextPosition !== existingUser?.specialty) patch.position = nextPosition;

          if (Object.keys(patch).length > 0) {
            createdDto = await usersApi.updateEmployee(payload.employeeId, patch);
          }
          // Nếu đổi vai trò trên nhân viên có userId (Coach <-> Receptionist <-> Member)
          if (existingUser?.userId && payload.role && payload.role !== existingUser.role) {
            const beRole = mapFeRoleToBackend(payload.role);
            await usersApi.updateUserRoles(existingUser.userId, [beRole]);
            if (payload.role === ROLES.MEMBER) {
              try {
                await usersApi.createMember({
                  fullName: (payload.fullName || existingUser.fullName || '').trim(),
                  email: (payload.email || existingUser.email || '').trim() || null,
                  phoneNumber: (payload.phone || existingUser.phone || '').trim(),
                  userId: existingUser.userId,
                });
              } catch {
                // Bỏ qua nếu đã có hồ sơ Member
              }
              await usersApi.terminateEmployee(payload.employeeId, 'Chuyển vai trò sang Hội viên', 'Inactive');
              // Mở khóa lại tài khoản đăng nhập vì terminateEmployee tự động khóa Users
              if (payload.status !== 'Locked') {
                await usersApi.unlockAccount(existingUser.userId);
              }
            }
          }
          // Đồng bộ thay đổi trạng thái Active/Locked nếu sửa trực tiếp trong Modal
          if (existingUser && payload.status && payload.status !== existingUser.status) {
            const wantLock = payload.status === 'Locked';
            if (wantLock) {
              await usersApi.terminateEmployee(payload.employeeId);
              if (existingUser.userId) await usersApi.lockAccount(existingUser.userId);
            } else {
              await usersApi.activateEmployee(payload.employeeId);
              if (existingUser.userId) await usersApi.unlockAccount(existingUser.userId);
            }
          }
        } else {
          const beRole = mapFeRoleToBackend(payload.role);
          createdDto = await usersApi.createEmployee({
            fullName: payload.fullName?.trim(),
            email: payload.email?.trim(),
            phoneNumber: payload.phone?.trim(),
            position: payload.specialty || (beRole === 'Coach' ? 'Huấn luyện viên' : 'Lễ tân'),
            hireDate: dayjs().format('YYYY-MM-DD'),
            role: beRole,
            coachProfile:
              beRole === 'Coach'
                ? {
                    specialization: payload.specialty || 'Huấn luyện thể hình',
                    yearsOfExperience: 1,
                    isPublic: true,
                  }
                : null,
          });
        }
        if (existingUser) {
          setState((prev) => ({
            ...prev,
            users: prev.users.map((u) =>
              u.id === existingUser.id
                ? {
                    ...u,
                    fullName: payload.fullName?.trim() || u.fullName,
                    email: payload.email?.trim() || u.email,
                    phone: payload.phone?.trim() || u.phone,
                    specialty: payload.specialty?.trim() ?? u.specialty,
                    goal: payload.goal?.trim() ?? u.goal,
                    role: payload.role || u.role,
                    status: payload.status || u.status,
                  }
                : u
            ),
          }));
        }
        refreshFromApi({ silent: true });
        return { ok: true, data: createdDto, warning: warningMsg || null };
      } catch (err) {
        return { ok: false, message: err.message || 'Lưu tài khoản thất bại.' };
      }
    }

    const exists = payload.id && state.users.some((u) => u.id === payload.id);
    const assignedId = exists ? payload.id : Math.max(0, ...state.users.map((u) => u.id)) + 1;
    const avatar = (payload.fullName || 'U')
      .trim()
      .split(/\s+/)
      .slice(-2)
      .map((w) => w[0]?.toUpperCase() || '')
      .join('');

    const savedRecord = exists
      ? { ...(state.users.find((u) => u.id === payload.id) || {}), ...payload, id: assignedId, avatar }
      : {
          ...payload,
          id: assignedId,
          status: payload.status || 'Active',
          avatar,
        };

    setState((prev) => {
      const prevExists = prev.users.some((u) => u.id === assignedId);
      const nextUsers = prevExists
        ? prev.users.map((u) => (u.id === assignedId ? { ...u, ...savedRecord } : u))
        : [savedRecord, ...prev.users];

      const nextState = {
        ...prev,
        users: nextUsers,
        auditLogs: appendAudit(
          prev,
          actorName,
          prevExists ? `Cập nhật tài khoản ${payload.fullName}` : `Tạo tài khoản mới ${payload.fullName}`,
          'Users',
          `Vai trò: ${payload.role} | Email: ${payload.email}`
        ),
      };

      try {
        localStorage.setItem(STORE_KEY, JSON.stringify(nextState));
      } catch {
        // ignore storage quota errors
      }

      return nextState;
    });
    return { ok: true, data: savedRecord };
  };

  const toggleUserStatus = async (userId, actorName) => {
    if (!ENV.USE_MOCK) {
      const target = state.users.find((u) => u.id === userId);
      if (!target) return { ok: false, message: 'Không tìm thấy tài khoản.' };
      if (target.role === ROLES.MANAGER) {
        return { ok: false, message: 'Không được phép khóa hoặc vô hiệu hóa tài khoản Quản lý Trung tâm.' };
      }
      if (target.id === user?.id || (target.userId && target.userId === user?.userId)) {
        return { ok: false, message: 'Không thể tự khóa tài khoản đang đăng nhập.' };
      }
      try {
        const isActive = target.status === 'Active';
        if (target.role === ROLES.MEMBER) {
          if (isActive) {
            await usersApi.blockMember(target.memberId || target.id);
            if (target.userId) await usersApi.lockAccount(target.userId);
          } else {
            await usersApi.activateMember(target.memberId || target.id);
            if (target.userId) await usersApi.unlockAccount(target.userId);
          }
        } else {
          if (isActive) {
            await usersApi.terminateEmployee(target.employeeId || target.id);
            if (target.userId) await usersApi.lockAccount(target.userId);
          } else {
            await usersApi.activateEmployee(target.employeeId || target.id);
            if (target.userId) await usersApi.unlockAccount(target.userId);
          }
        }
        const nextStatus = isActive ? 'Locked' : 'Active';
        setState((prev) => ({
          ...prev,
          users: prev.users.map((u) => (u.id === userId ? { ...u, status: nextStatus } : u)),
        }));
        refreshFromApi({ silent: true });
        return { ok: true };
      } catch (err) {
        return { ok: false, message: err.message || 'Cập nhật trạng thái thất bại.' };
      }
    }

    setState((prev) => {
      const target = prev.users.find((u) => u.id === userId);
      if (!target) return prev;
      const nextStatus = target.status === 'Active' ? 'Locked' : 'Active';
      return {
        ...prev,
        users: prev.users.map((u) => (u.id === userId ? { ...u, status: nextStatus } : u)),
        auditLogs: appendAudit(
          prev,
          actorName,
          nextStatus === 'Locked' ? `Khóa tài khoản ${target.fullName}` : `Mở khóa tài khoản ${target.fullName}`,
          'Users',
          `Trạng thái: ${target.status} -> ${nextStatus}`
        ),
      };
    });
    return { ok: true };
  };

  // ===================== FLOW 1: PACKAGES =====================
  const savePackage = async (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      try {
        const existingPkg = payload.id ? state.packages.find((p) => p.id === payload.id) : null;
        const dto = {
          code: payload.code || `PLAN-${Date.now().toString().slice(-6)}`,
          name: payload.name?.trim(),
          description: payload.description?.trim() || null,
          price: Number(payload.price),
          ...planTerms(payload, existingPkg),
          isActive: payload.status !== 'Inactive',
        };
        if (payload.id) {
          const { code: _code, ...patchDto } = dto;
          const updatedPlan = await plansApi.updatePlan(payload.id, patchDto);
          if (updatedPlan?.planId) {
            const mapped = mapPlanDto(updatedPlan);
            setState((prev) => ({
              ...prev,
              packages: prev.packages
                .map((pkg) => pkg.id === mapped.id ? { ...mapped, activeMembers: pkg.activeMembers } : pkg)
                .sort((a, b) => a.priority - b.priority),
            }));
          }
        } else {
          const createdPlan = await plansApi.createPlan(dto);
          if (createdPlan?.planId) {
            setState((prev) => ({
              ...prev,
              packages: [mapPlanDto(createdPlan), ...prev.packages],
            }));
          }
        }
        refreshSlice('plans');
        return { ok: true };
      } catch (err) {
        return { ok: false, message: err.message || 'Lưu gói thành viên thất bại.' };
      }
    }

    setState((prev) => {
      const exists = payload.id && prev.packages.some((p) => p.id === payload.id);
      const nextPackages = exists
        ? prev.packages.map((p) => (p.id === payload.id ? { ...p, ...payload } : p))
        : [
            {
              ...payload,
              id: Math.max(0, ...prev.packages.map((p) => p.id)) + 1,
              activeMembers: 0,
              status: payload.status || 'Active',
            },
            ...prev.packages,
          ];

      return {
        ...prev,
        packages: nextPackages,
        auditLogs: appendAudit(
          prev,
          actorName,
          exists ? `Cập nhật gói tập ${payload.name}` : `Tạo gói tập mới ${payload.name}`,
          'Membership',
          `Giá gói: ${Number(payload.price).toLocaleString('vi-VN')}đ | ${termLabel(payload)}`
        ),
      };
    });
    return { ok: true };
  };

  const togglePackageStatus = async (packageId, actorName) => {
    if (!ENV.USE_MOCK) {
      const target = state.packages.find((p) => p.id === packageId);
      if (!target) return { ok: false, message: 'Không tìm thấy gói thành viên.' };
      try {
        if (target.status === 'Active') {
          await plansApi.deactivatePlan(packageId);
        } else {
          await plansApi.updatePlan(packageId, { isActive: true });
        }
        const nextStatus = target.status === 'Active' ? 'Inactive' : 'Active';
        setState((prev) => ({
          ...prev,
          packages: prev.packages.map((p) => (p.id === packageId ? { ...p, status: nextStatus } : p)),
        }));
        refreshSlice('plans');
        return { ok: true };
      } catch (err) {
        return { ok: false, message: err.message || 'Cập nhật trạng thái gói thất bại.' };
      }
    }

    setState((prev) => {
      const target = prev.packages.find((p) => p.id === packageId);
      if (!target) return prev;
      const nextStatus = target.status === 'Active' ? 'Inactive' : 'Active';
      return {
        ...prev,
        packages: prev.packages.map((p) => (p.id === packageId ? { ...p, status: nextStatus } : p)),
        auditLogs: appendAudit(
          prev,
          actorName,
          `Đổi trạng thái gói ${target.name}`,
          'Membership',
          `${target.status} -> ${nextStatus}`
        ),
      };
    });
    return { ok: true };
  };

  // ===================== FLOW 1: ROLES & PERMISSIONS =====================
  const syncRolePermissionsToApi = async (nextPermissions, targetRole = null) => {
    if (ENV.USE_MOCK) return { ok: true };
    try {
      const entries = Object.entries(nextPermissions).filter(
        ([feRole]) => feRole !== ROLES.MANAGER && (!targetRole || feRole === targetRole)
      );
      // Gửi tuần tự từng vai trò để tránh DbUpdateConcurrencyException trên cùng dòng setting role_permissions
      for (const [feRole, perms] of entries) {
        await reportsApi.updateRolePermissions(mapFeRoleToBackend(feRole), perms);
      }
      return { ok: true };
    } catch (err) {
      return { ok: false, message: err.message || 'Không thể lưu phân quyền lên máy chủ.' };
    }
  };

  const saveRolePermissions = async (nextPermissions, actorName, targetRole = null) => {
    if (!ENV.USE_MOCK) {
      const res = await syncRolePermissionsToApi(nextPermissions, targetRole);
      if (!res.ok) return res;
      setState((prev) => ({ ...prev, rolePermissions: nextPermissions }));
      refreshFromApi({ silent: true });
      return { ok: true };
    }
    setState((prev) => ({
      ...prev,
      rolePermissions: nextPermissions,
      auditLogs: appendAudit(
        prev,
        actorName,
        'Cập nhật ma trận phân quyền hệ thống',
        'Permission',
        'Đã lưu cấu hình quyền truy cập cho các vai trò'
      ),
    }));
    return { ok: true };
  };

  const resetRolePermissions = async (actorName) => {
    return saveRolePermissions(DEFAULT_ROLE_PERMISSIONS, actorName);
  };

  // ===================== FLOW 2: SPORTS, ROOMS, CLASSES =====================
  const saveSport = async (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      try {
        if (payload.id) {
          await classesApi.updateSport(payload.id, {
            name: payload.name?.trim(),
            description: payload.description?.trim() || null,
          });
          setState((prev) => ({
            ...prev,
            sports: prev.sports.map((s) =>
              s.id === payload.id
                ? { ...s, name: payload.name?.trim(), description: payload.description?.trim() || '' }
                : s
            ),
          }));
        } else {
          const cleanName = payload.name?.trim() || '';
          const cleanDesc = payload.description?.trim() || null;
          try {
            const createdSport = await classesApi.createSport({
              name: cleanName,
              description: cleanDesc,
            });
            if (createdSport?.sportId) {
              setState((prev) => ({
                ...prev,
                sports: [...prev.sports, mapSportDto(createdSport)],
              }));
            }
          } catch (createErr) {
            const isConflict =
              createErr?.status === 409 ||
              /tồn tại|already exists/i.test(createErr?.message || '');
            if (!isConflict) throw createErr;

            const allSports = await classesApi.getSports();
            const inactiveMatch = Array.isArray(allSports)
              ? allSports.find(
                  (s) =>
                    s.isActive === false &&
                    s.name?.trim().toLowerCase() === cleanName.toLowerCase()
                )
              : null;
            if (!inactiveMatch) throw createErr;

            await classesApi.activateSport(inactiveMatch.sportId);
            if (cleanDesc && cleanDesc !== (inactiveMatch.description || '')) {
              await classesApi.updateSport(inactiveMatch.sportId, {
                name: cleanName,
                description: cleanDesc,
              });
            }
            setState((prev) => ({
              ...prev,
              sports: [
                ...prev.sports,
                {
                  ...mapSportDto(inactiveMatch),
                  name: cleanName,
                  description: cleanDesc || inactiveMatch.description || '',
                  isActive: true,
                },
              ],
            }));
          }
        }
        refreshSlice('sports');
        return { ok: true };
      } catch (err) {
        return { ok: false, message: err.message || 'Lưu bộ môn thất bại.' };
      }
    }

    setState((prev) => {
      const exists = payload.id && prev.sports.some((s) => s.id === payload.id);
      const nextSports = exists
        ? prev.sports.map((s) => (s.id === payload.id ? { ...s, ...payload } : s))
        : [...prev.sports, { ...payload, id: Math.max(0, ...prev.sports.map((s) => s.id)) + 1 }];
      return {
        ...prev,
        sports: nextSports,
        auditLogs: appendAudit(
          prev,
          actorName,
          exists ? `Cập nhật bộ môn ${payload.name}` : `Thêm bộ môn ${payload.name}`,
          'Schedule',
          `Màu hiển thị: ${payload.color}`
        ),
      };
    });
    return { ok: true };
  };

  const deleteSport = async (sportId, actorName) => {
    if (!ENV.USE_MOCK) {
      try {
        await classesApi.deactivateSport(sportId);
        setState((prev) => ({
          ...prev,
          sports: prev.sports.filter((s) => s.id !== sportId),
        }));
        refreshSlice('sports');
        return { ok: true };
      } catch (err) {
        notify.error(err.message || 'Ngừng kích hoạt bộ môn thất bại.');
        return { ok: false, message: err.message };
      }
    }

    setState((prev) => {
      const target = prev.sports.find((s) => s.id === sportId);
      return {
        ...prev,
        sports: prev.sports.filter((s) => s.id !== sportId),
        auditLogs: appendAudit(prev, actorName, `Xóa bộ môn ${target?.name || sportId}`, 'Schedule', ''),
      };
    });
    return { ok: true };
  };

  const saveRoom = async (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      try {
        const cleanName = (payload.name || '').trim();
        const cleanCode = (payload.code || '').trim();
        const cleanDesc = (payload.description || '').trim() || null;
        const capacity = Number(payload.capacity || 20);
        const wantActive = payload.status !== 'Maintenance';

        if (payload.roomId) {
          const existing = state.rooms.find((r) => r.id === payload.roomId || r.roomId === payload.roomId);
          await classesApi.updateRoom(payload.roomId, {
            name: cleanName,
            capacity,
            description: cleanDesc,
          });
          if (existing && Boolean(existing.isActive) !== wantActive) {
            if (wantActive) await classesApi.activateRoom(payload.roomId);
            else await classesApi.deactivateRoom(payload.roomId);
          }
          if (payload.imageUrl !== undefined) {
            saveCustomRoomImage(
              { roomId: payload.roomId, code: existing?.code, name: cleanName },
              payload.imageUrl || null
            );
          }
          setState((prev) => ({
            ...prev,
            rooms: prev.rooms.map((r) =>
              r.id === payload.roomId || r.roomId === payload.roomId
                ? {
                    ...r,
                    name: cleanName,
                    capacity,
                    description: cleanDesc || '',
                    ...(payload.imageUrl !== undefined ? { imageUrl: payload.imageUrl || null } : {}),
                    isActive: wantActive,
                    status: wantActive ? 'Active' : 'Maintenance',
                  }
                : r
            ),
          }));
        } else {
          const created = await classesApi.createRoom({
            ...(cleanCode ? { code: cleanCode } : {}),
            name: cleanName,
            capacity,
            description: cleanDesc,
          });
          if (!wantActive && created?.roomId) {
            await classesApi.deactivateRoom(created.roomId);
          }
          if (payload.imageUrl !== undefined) {
            saveCustomRoomImage(
              { roomId: created?.roomId, code: created?.code || cleanCode, name: cleanName },
              payload.imageUrl || null
            );
          }
          if (created?.roomId) {
            setState((prev) => ({
              ...prev,
              rooms: [
                ...prev.rooms,
                {
                  ...mapRoomDto(created),
                  ...(payload.imageUrl ? { imageUrl: payload.imageUrl } : {}),
                  isActive: wantActive,
                  status: wantActive ? 'Active' : 'Maintenance',
                },
              ],
            }));
          }
        }
        refreshSlice('rooms');
        return { ok: true };
      } catch (err) {
        return { ok: false, message: err.message || 'Lưu phòng tập thất bại.' };
      }
    }

    setState((prev) => {
      const exists = payload.id && prev.rooms.some((r) => r.id === payload.id);
      const nextRooms = exists
        ? prev.rooms.map((r) =>
            r.id === payload.id
              ? { ...r, ...payload, isActive: payload.status !== 'Maintenance' }
              : r
          )
        : [
            ...prev.rooms,
            {
              ...payload,
              id: payload.id || `Room-${Date.now()}`,
              code: payload.code || `RM${prev.rooms.length + 1}`,
              isActive: payload.status !== 'Maintenance',
            },
          ];
      return {
        ...prev,
        rooms: nextRooms,
        auditLogs: appendAudit(
          prev,
          actorName,
          exists ? `Cập nhật phòng tập ${payload.name}` : `Thêm phòng tập ${payload.name}`,
          'Schedule',
          `Sức chứa: ${payload.capacity} | Trạng thái: ${payload.status}`
        ),
      };
    });
    return { ok: true };
  };

  const toggleRoomStatus = async (roomId, actorName) => {
    const target = state.rooms.find((r) => r.id === roomId || r.roomId === roomId);
    if (!target) return { ok: false, message: 'Không tìm thấy phòng tập.' };
    const nextActive = target.status !== 'Active';

    if (!ENV.USE_MOCK) {
      try {
        if (nextActive) await classesApi.activateRoom(target.roomId || roomId);
        else await classesApi.deactivateRoom(target.roomId || roomId);
        setState((prev) => ({
          ...prev,
          rooms: prev.rooms.map((r) =>
            r.id === roomId || r.roomId === roomId
              ? { ...r, status: nextActive ? 'Active' : 'Maintenance', isActive: nextActive }
              : r
          ),
        }));
        refreshSlice('rooms');
        return { ok: true };
      } catch (err) {
        return { ok: false, message: err.message || 'Đổi trạng thái phòng tập thất bại.' };
      }
    }

    setState((prev) => ({
      ...prev,
      rooms: prev.rooms.map((r) =>
        r.id === roomId
          ? { ...r, status: nextActive ? 'Active' : 'Maintenance', isActive: nextActive }
          : r
      ),
      auditLogs: appendAudit(
        prev,
        actorName,
        `${nextActive ? 'Kích hoạt' : 'Chuyển bảo trì'} phòng tập ${target.name}`,
        'Schedule',
        ''
      ),
    }));
    return { ok: true };
  };

  const deleteRoom = async (roomId, actorName) => {
    const target = state.rooms.find((r) => r.id === roomId || r.roomId === roomId);
    if (!ENV.USE_MOCK) {
      try {
        await classesApi.deleteRoom(target?.roomId || roomId);
        setState((prev) => ({
          ...prev,
          rooms: prev.rooms.filter((r) => r.id !== roomId && r.roomId !== roomId),
        }));
        refreshSlice('rooms');
        return { ok: true };
      } catch (err) {
        return { ok: false, message: err.message || 'Xóa phòng tập thất bại.' };
      }
    }

    setState((prev) => ({
      ...prev,
      rooms: prev.rooms.filter((r) => r.id !== roomId),
      auditLogs: appendAudit(
        prev,
        actorName,
        `Xóa phòng tập ${target?.name || roomId}`,
        'Schedule',
        ''
      ),
    }));
    return { ok: true };
  };

  const saveClass = async (payload, actorName) => {
    const { schedule, ...details } = payload;
    if (!payload.id && !schedule?.length) return { ok: false, message: 'Chưa có lịch học.' };
    if (!ENV.USE_MOCK) {
      try {
        const isGuid = (v) =>
          typeof v === 'string' &&
          /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(v.trim());
        const room = state.rooms.find((r) => r.id === payload.roomId || r.roomId === payload.roomId);
        const resolvedRoomId =
          (isGuid(room?.roomId) && room.roomId) ||
          (isGuid(room?.id) && room.id) ||
          (isGuid(payload.roomId) && payload.roomId) ||
          null;
        const location = room?.name || payload.roomName || String(payload.roomId || 'Phòng tập chính');
        const { startAt, endAt, durationMinutes } = computeNextSessionWindow(
          payload.dayOfWeek,
          payload.startTime,
          payload.endTime
        );

        if (payload.classId || payload.sessionId) {
          const targetClassId = payload.classId || payload.id;
          const existingSession = state.classes.find(
            (c) => c.id === payload.id || (payload.sessionId && c.sessionId === payload.sessionId)
          );
          await classesApi.updateClass(targetClassId, {
            className: payload.name?.trim(),
            defaultCapacity: Number(payload.capacity || 20),
            registrationType: payload.registrationType,
            defaultDurationMinutes: durationMinutes,
          });
          if (payload.sessionId) {
            await classesApi.updateClassSession(payload.sessionId, {
              capacity: Number(payload.capacity || 20),
              location,
              ...(resolvedRoomId ? { roomId: resolvedRoomId } : {}),
            });
            const scheduleChanged =
              !existingSession ||
              payload.dayOfWeek !== existingSession.dayOfWeek ||
              payload.startTime !== existingSession.startTime ||
              payload.endTime !== existingSession.endTime;
            if (scheduleChanged) {
              await classesApi.rescheduleSession(payload.sessionId, {
                startAt: existingSession?.raw?.startAt && payload.dayOfWeek === existingSession.dayOfWeek
                  ? dayjs(dayjs(existingSession.raw.startAt).format('YYYY-MM-DD') + 'T' + payload.startTime).toISOString() : startAt,
                endAt: existingSession?.raw?.startAt && payload.dayOfWeek === existingSession.dayOfWeek
                  ? dayjs(dayjs(existingSession.raw.startAt).format('YYYY-MM-DD') + 'T' + payload.endTime).toISOString() : endAt,
                reason: `Cập nhật lịch học bởi ${actorName || 'Quản lý'}`,
              });
            }
            if (payload.coachId && payload.coachId !== payload.raw?.coaches?.[0]?.coachId) {
              await classesApi.assignCoachToSession(payload.sessionId, payload.coachId);
            }
            if (payload.status === 'Closed' && existingSession?.status !== 'Closed') {
              await classesApi.cancelSession(
                payload.sessionId,
                `Tạm đóng bởi ${actorName || 'Quản lý'}`
              );
            }
          }
          await refreshClassesSlice();
          return { ok: true };
        } else {
          const createdClass = await classesApi.createClass({
            sportId: payload.sportId,
            className: payload.name?.trim(),
            defaultCapacity: Number(payload.capacity || 20),
            registrationType: payload.registrationType,
            defaultDurationMinutes: durationMinutes,
          });
          let completed = 0;
          try {
            await classesApi.publishClass(createdClass.classId);
            const BATCH_SIZE = 5;
            for (let i = 0; i < schedule.length; i += BATCH_SIZE) {
              const chunk = Array.from(
                { length: Math.min(BATCH_SIZE, schedule.length - i) },
                (_, offset) => i + offset
              );
              const results = await Promise.allSettled(
                chunk.map((idx) => {
                  const { startAt, endAt } = schedule.sessionAt(idx);
                  return classesApi.createClassSession({
                    classId: createdClass.classId,
                    startAt,
                    endAt,
                    capacity: Number(payload.capacity || 20),
                    location,
                    ...(resolvedRoomId ? { roomId: resolvedRoomId } : {}),
                    coachId: payload.coachId || null,
                  });
                })
              );
              for (let j = 0; j < results.length; j++) {
                if (results[j].status === 'fulfilled') {
                  completed++;
                } else {
                  const failedIdx = chunk[j];
                  refreshClassesSlice();
                  return {
                    ok: false,
                    classCreated: true,
                    message:
                      'Lớp đã được tạo. Đã xác nhận ' +
                      completed +
                      '/' +
                      schedule.length +
                      ' buổi. Dừng tại ' +
                      schedule.sessionAt(failedIdx).sessionDate +
                      '. ' +
                      (results[j].reason?.message || 'Vui lòng kiểm tra lại lịch trước khi tạo thêm.'),
                  };
                }
              }
            }
          } catch (err) {
            refreshClassesSlice();
            return {
              ok: false,
              classCreated: true,
              message: 'Lớp đã được tạo. Đã xác nhận ' + completed + '/' + schedule.length +
                ' buổi. Dừng tại ' + schedule.sessionAt(completed).sessionDate + '. ' +
                (err.message || 'Vui lòng kiểm tra lại lịch trước khi tạo thêm.'),
            };
          }
        }

        refreshClassesSlice();
        return { ok: true };
      } catch (err) {
        return { ok: false, message: err.message || 'Lưu lớp học thất bại.' };
      }
    }

    // Mock mode conflict check
    const daysA = String(payload.dayOfWeek || '')
      .replace(/Thứ\s*/gi, '')
      .split(',')
      .map((d) => d.trim())
      .filter(Boolean);

    const hasDayOverlap = (dayStr) => {
      const daysB = String(dayStr || '')
        .replace(/Thứ\s*/gi, '')
        .split(',')
        .map((d) => d.trim())
        .filter(Boolean);
      return daysA.some((d) => daysB.includes(d));
    };

    const hasTimeOverlap = (s1, e1, s2, e2) => s1 < e2 && s2 < e1;

    const conflict = state.classes.find((c) => {
      if (payload.id && c.id === payload.id) return false;
      if (c.sessionDate && c.sessionDate !== payload.sessionDate &&
          !schedule?.includesDate(c.sessionDate)) return false;
      if (!hasDayOverlap(c.dayOfWeek)) return false;
      if (!hasTimeOverlap(payload.startTime, payload.endTime, c.startTime, c.endTime)) return false;
      return c.roomId === payload.roomId || c.coachId === payload.coachId;
    });

    if (conflict) {
      const reason =
        conflict.roomId === payload.roomId
          ? `Phòng "${conflict.roomName}" đã có lớp "${conflict.name}"`
          : `HLV "${conflict.coachName}" đã phụ trách lớp "${conflict.name}"`;
      return {
        ok: false,
        message: `Trùng lịch! ${reason} vào ${conflict.dayOfWeek} (${conflict.startTime}–${conflict.endTime}).`,
      };
    }

    setState((prev) => {
      const sport = prev.sports.find((s) => s.id === payload.sportId);
      const room = prev.rooms.find((r) => r.id === payload.roomId);
      const coach = prev.users.find((u) => u.id === payload.coachId);
      const exists = payload.id && prev.classes.some((c) => c.id === payload.id);

      const firstId = Math.max(100, ...prev.classes.map((c) => c.id)) + 1;
      const enriched = {
        ...details,
        sportName: sport?.name || payload.sportName || '',
        roomName: room?.name || payload.roomName || '',
        coachName: coach?.fullName || payload.coachName || 'Chưa phân công',
      };

      const nextClasses = exists
        ? prev.classes.map((c) => {
            if (c.id === payload.id) return { ...c, ...enriched };
            return payload.classId && c.classId === payload.classId
              ? { ...c, registrationType: payload.registrationType } : c;
          })
        : [
            ...Array.from({ length: schedule.length }, (_, index) => {
              const item = schedule.sessionAt(index);
              return {
                ...enriched,
                ...item,
                raw: item,
                id: firstId + index,
                classId: firstId,
                enrolled: 0,
                status: payload.status || 'Open',
              };
            }),
            ...prev.classes,
          ];

      return {
        ...prev,
        classes: nextClasses,
        auditLogs: appendAudit(
          prev,
          actorName,
          exists ? `Cập nhật lớp học ${enriched.name}` : `Tạo lớp học mới ${enriched.name}`,
          'Schedule',
          `HLV: ${enriched.coachName} | Phòng: ${enriched.roomName} | ${enriched.dayOfWeek} (${enriched.startTime}–${enriched.endTime})`
        ),
      };
    });

    return { ok: true };
  };

  const deleteClass = async (classId, actorName) => {
    if (!ENV.USE_MOCK) {
      const target = state.classes.find((c) => c.id === classId);
      try {
        if (target?.sessionId) {
          await classesApi.cancelSession(target.sessionId, `Hủy bởi ${actorName}`);
        } else if (target?.classId || classId) {
          await classesApi.archiveClass(target?.classId || classId);
        }
        await refreshClassesSlice();
        return { ok: true };
      } catch (err) {
        notify.error(err.message || 'Hủy/lưu trữ lớp học thất bại.');
        return { ok: false, message: err.message };
      }
    }

    setState((prev) => {
      const target = prev.classes.find((c) => c.id === classId);
      return {
        ...prev,
        classes: prev.classes.filter((c) => c.id !== classId),
        bookings: prev.bookings.filter((b) => b.classId !== classId),
        auditLogs: appendAudit(prev, actorName, `Xóa lớp học ${target?.name || classId}`, 'Schedule', ''),
      };
    });
    return { ok: true };
  };

  // ===================== FLOW 2: MEMBER CLASS BOOKING =====================
  const bookCourse = async (classId, memberId) => {
    const atDesk = role === ROLES.RECEPTIONIST || role === ROLES.MANAGER;
    if (!classId || (atDesk && !memberId)) throw new Error('Vui lòng chọn lớp và hội viên cần đăng ký.');
    const course = state.classes.filter((c) => c.classId === classId);
    if (course.some((c) => !allowsCourse(c))) throw new Error('Lớp chỉ cho phép đăng ký từng buổi.');
    if (ENV.USE_MOCK) {
      const targetId = atDesk ? memberId : user.id;
      const booked = new Set(state.bookings.filter((b) => b.memberId === targetId && b.status === 'Confirmed')
        .map((b) => b.classId));
      const upcoming = course.filter((c) => c.status !== 'Closed' && (!c.startAt || dayjs(c.startAt).isAfter(dayjs())));
      const pending = upcoming.filter((c) => !booked.has(c.id));
      if (pending.some((c) => c.enrolled >= c.capacity || c.status === 'Full')) {
        throw new Error('Có buổi đã đủ chỗ. Không có buổi mới nào được đặt.');
      }
      const ids = new Set(pending.map((c) => c.id));
      const firstId = Math.max(Date.now(), ...state.bookings.map((b) => Number(b.id) || 0)) + 1;
      const newBookings = pending.map((c, i) => ({
        id: firstId + i, memberId: targetId, classId: c.id, courseId: classId, bookedAt: nowStr(), status: 'Confirmed',
      }));
      setState((prev) => ({
        ...prev,
        bookings: [...newBookings, ...prev.bookings],
        classes: prev.classes.map((c) => ids.has(c.id)
          ? { ...c, enrolled: c.enrolled + 1, status: c.enrolled + 1 >= c.capacity ? 'Full' : 'Open' } : c),
      }));
      return { createdCount: pending.length, alreadyBookedCount: upcoming.length - pending.length };
    }
    const result = atDesk
      ? await classesApi.bookCourseForMember(classId, memberId)
      : await classesApi.bookCourse(classId);
    refreshSlice('bookings');
    return result;
  };

  const bookClass = async (memberId, classId) => {
    const targetClass = state.classes.find((c) => c.id === classId || c.sessionId === classId);
    if (targetClass && !allowsSingle(targetClass)) {
      return { ok: false, message: 'Lớp này chỉ cho phép đăng ký cả khóa.' };
    }
    if (!ENV.USE_MOCK) {
      const isStaffCaller = role === ROLES.RECEPTIONIST || role === ROLES.MANAGER;
      const sessionId = targetClass?.sessionId || (isStaffCaller ? classId : null);
      const member = state.users.find((u) => u.id === memberId || u.memberId === memberId);
      const resolvedMemberId = member?.memberId || (isStaffCaller ? memberId : null);
      if (!sessionId || (isStaffCaller && !resolvedMemberId)) {
        return { ok: false, message: 'Không xác định được buổi học hoặc hội viên cần đặt lớp.' };
      }
      try {
        await classesApi.createBooking({
          sessionId,
          ...(isStaffCaller && resolvedMemberId ? { memberId: resolvedMemberId } : {}),
        });
        if (targetClass && !isStaffCaller) {
          setState((prev) => ({
            ...prev,
            bookings: [
              {
                id: `opt-${Date.now()}`,
                bookingId: `opt-${Date.now()}`,
                memberId: resolvedMemberId || memberId,
                classId: sessionId,
                courseId: targetClass.classId,
                sessionId,
                className: targetClass.name,
                sportName: targetClass.sportName,
                status: 'Confirmed',
              },
              ...prev.bookings,
            ],
            classes: prev.classes.map((c) =>
              c.id === targetClass.id || c.sessionId === sessionId
                ? {
                    ...c,
                    enrolled: c.enrolled + 1,
                    status: c.enrolled + 1 >= c.capacity ? 'Full' : c.status,
                  }
                : c
            ),
          }));
        }
        refreshSlice('bookings');
        return { ok: true, message: `Đăng ký lớp "${targetClass?.name || ''}" thành công!` };
      } catch (err) {
        if (isStaffCaller) refreshSlice('bookings');
        return { ok: false, message: err.message || 'Đăng ký lớp thất bại.' };
      }
    }

    const member = state.users.find((u) => u.id === memberId);
    if (!targetClass) return { ok: false, message: 'Không tìm thấy lớp học.' };

    if (role !== ROLES.RECEPTIONIST && member?.membershipExpiry && dayjs(member.membershipExpiry).isBefore(dayjs(), 'day')) {
      return { ok: false, message: 'Gói thành viên của bạn đã hết hạn. Vui lòng gia hạn trước khi đăng ký lớp!' };
    }

    const already = state.bookings.some(
      (b) => b.memberId === memberId && b.classId === classId && b.status === 'Confirmed'
    );
    if (already) return { ok: false, message: 'Bạn đã đăng ký lớp học này rồi.' };

    if (targetClass.enrolled >= targetClass.capacity || targetClass.status === 'Full') {
      return { ok: false, message: 'Lớp học này đã đủ học viên.' };
    }

    setState((prev) => {
      const nextEnrolled = targetClass.enrolled + 1;
      return {
        ...prev,
        bookings: [
          {
            id: Date.now(),
            memberId,
            classId,
            bookedAt: nowStr(),
            status: 'Confirmed',
          },
          ...prev.bookings,
        ],
        classes: prev.classes.map((c) =>
          c.id === classId
            ? { ...c, enrolled: nextEnrolled, status: nextEnrolled >= c.capacity ? 'Full' : 'Open' }
            : c
        ),
      };
    });

    return { ok: true, message: `Đăng ký lớp "${targetClass.name}" thành công!` };
  };

  const cancelBookingById = async ({ bookingId, memberId, sessionId }) => {
    if (!bookingId || !memberId || !sessionId) {
      return { ok: false, message: 'Không xác định được lượt đặt cần hủy.' };
    }
    if (cancellationsInFlight.current.has(bookingId)) {
      return { ok: false, message: 'Lượt đặt đang được xử lý.' };
    }

    if (!ENV.USE_MOCK) {
      cancellationsInFlight.current.add(bookingId);
      try {
        const matches = (booking) => booking?.bookingId === bookingId &&
          booking.memberId === memberId && booking.sessionId === sessionId;
        const booking = await classesApi.getBooking(bookingId);
        if (!matches(booking)) return { ok: false, message: 'Lượt đặt không khớp với lựa chọn cần hủy.' };
        if (booking.status !== 'Confirmed') {
          return { ok: false, message: booking.status === 'Cancelled'
            ? 'Lượt đặt đã được hủy.'
            : 'Lượt đặt không còn ở trạng thái xác nhận.' };
        }
        const result = await classesApi.cancelBooking(bookingId);
        if (!matches(result) || result.status !== 'Cancelled') {
          return { ok: false, message: 'Kết quả hủy không khớp với lượt đặt đã chọn.' };
        }
        setState((prev) => ({
          ...prev,
          bookings: prev.bookings.map((b) =>
            b.bookingId === bookingId || b.id === bookingId
              ? { ...b, status: 'Cancelled', cancelledAt: new Date().toISOString() }
              : b
          ),
          classes: prev.classes.map((c) =>
            c.sessionId === sessionId || c.id === sessionId
              ? {
                  ...c,
                  enrolled: Math.max(0, c.enrolled - 1),
                  status: c.status === 'Full' && c.enrolled - 1 < c.capacity ? 'Open' : c.status,
                }
              : c
          ),
        }));
        refreshSlice('bookings');
        return { ok: true, message: 'Đã hủy đăng ký lớp học.' };
      } catch (err) {
        return {
          ok: false,
          code: err.code || err.response?.data?.code || null,
          message: err.message || 'Hủy đăng ký lớp thất bại.',
        };
      } finally {
        cancellationsInFlight.current.delete(bookingId);
      }
    }

    const matches = (booking) => booking.id === bookingId && booking.memberId === memberId &&
      booking.classId === sessionId && booking.status === 'Confirmed';
    if (!state.bookings.some(matches)) return { ok: false, message: 'Không tìm thấy lượt đặt lớp.' };
    setState((prev) => {
      if (!prev.bookings.some(matches)) return prev;
      return {
        ...prev,
        bookings: prev.bookings.filter((booking) => !matches(booking)),
        classes: prev.classes.map((session) => {
          if (session.id !== sessionId) return session;
          const enrolled = Math.max(0, session.enrolled - 1);
          const status = session.status === 'Full' && enrolled < session.capacity ? 'Open' : session.status;
          return { ...session, enrolled, status };
        }),
      };
    });
    return { ok: true, message: 'Đã hủy đăng ký lớp học.' };
  };

  // FE1 callers pass their member and the session row ID.
  const cancelBooking = (memberId, sessionId) => {
    const matches = state.bookings.filter((booking) =>
      booking.memberId === memberId && booking.status === 'Confirmed' &&
      (ENV.USE_MOCK ? booking.classId : booking.sessionId) === sessionId,
    );
    if (matches.length !== 1) {
      return { ok: false, message: 'Không xác định được lượt đặt cần hủy.' };
    }
    return cancelBookingById({
      bookingId: ENV.USE_MOCK ? matches[0].id : matches[0].bookingId,
      memberId,
      sessionId,
    });
  };

  const cancelBookingFromSupport = async (bookingId, reason = 'Hủy lớp theo yêu cầu hỗ trợ của hội viên') => {
    if (!bookingId) {
      return { ok: false, message: 'Không xác định được mã lượt đặt lớp cần hủy.' };
    }
    if (!ENV.USE_MOCK) {
      try {
        await classesApi.cancelBooking(bookingId, reason);
        refreshSlice('bookings');
        return { ok: true, message: 'Đã hủy đăng ký lớp học thành công.' };
      } catch (err) {
        return { ok: false, message: err.message || 'Hủy đăng ký lớp thất bại.' };
      }
    }

    const target = state.bookings.find((b) => b.id === bookingId || b.bookingId === bookingId);
    if (!target) return { ok: false, message: 'Không tìm thấy lượt đặt lớp.' };
    return cancelBookingById({
      bookingId: target.id,
      memberId: target.memberId,
      sessionId: target.classId,
    });
  };

  // ===================== FLOW 3: PAYMENTS & INVOICES =====================
  const saveMembershipAtCounter = async ({ memberId, membershipId, planId, receivedAmount, key, upgradePrice }) => {
    let data;
    try {
      const payload = { planId, receivedAmount, upgradePrice };
      data = membershipId
        ? await plansApi.renewMembership(membershipId, payload, key)
        : await paymentsApi.purchaseMemberMembershipAtCounter(memberId, payload, key);
    } catch (error) {
      return { ok: false, message: error.message, status: error.status, code: error.code };
    }
    await refreshFromApi();
    return { ok: true, data };
  };

  const startOnlineMembershipPayment = async ({
    planId,
    membershipId = null,
    upgradePrice,
    isRenew = false,
    paymentMethod = 'BankTransfer',
  }) => {
    if (ENV.USE_MOCK) {
      return { ok: false, message: 'Chế độ Mock dùng createTransaction.' };
    }
    try {
      if (!planId) {
        return { ok: false, message: 'Vui lòng chọn gói thành viên trước khi thanh toán.' };
      }
      const payment =
        isRenew && membershipId
          ? await plansApi.renewMembershipOnline(membershipId, { planId, paymentMethod, upgradePrice })
          : await plansApi.purchaseMembership({ planId, paymentMethod });
      const transfer = mapPaymentDto(payment);
      recordTransfer(transfer);
      return { ok: true, ...transfer };
    } catch (err) {
      return {
        ok: false,
        status: err?.status,
        code: err?.code,
        message: err?.message || 'Khởi tạo thanh toán VietQR (SePay) thất bại.',
      };
    }
  };

  const createTransaction = async (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      try {
        if (!payload.packageId) {
          return {
            ok: false,
            message: 'Vui lòng chọn Gói thành viên từ danh mục (Backend tính giá trực tiếp từ gói).',
          };
        }
        const isStaffCaller = role === ROLES.MANAGER || role === ROLES.RECEPTIONIST;
        const method = payload.method === 'Tiền mặt' ? 'Cash'
          : payload.method === 'Quét mã VietQR' ? 'BankTransfer' : null;
        if (!method || (method === 'Cash' && !isStaffCaller)) {
          return { ok: false, message: 'Phương thức này chưa được hỗ trợ cho thao tác hiện tại.' };
        }
        if (isStaffCaller && !payload.memberId) {
          return { ok: false, message: 'Vui lòng chọn hội viên.' };
        }
        const confirmCash = method === 'Cash' && payload.status === 'Paid';
        if (confirmCash && (payload.amount == null || payload.amount === '')) {
          return { ok: false, message: 'Vui lòng nhập số tiền thực nhận.' };
        }
        const order = await paymentsApi.createOrder({
          ...(isStaffCaller ? { memberId: payload.memberId } : {}),
          orderType: 'Membership',
          planId: payload.packageId,
        });
        const payment = await paymentsApi.createPayment({ orderId: order.orderId, method });
        let finalPayment = payment;
        if (confirmCash && payment.method === 'Cash' && payment.status === 'Pending') {
          try {
            finalPayment = await paymentsApi.confirmCashPayment(payment.paymentId, {
              amount: payload.amount,
            });
          } catch (error) {
            await refreshFromApi();
            return {
              ok: false,
              paymentId: payment.paymentId,
              message: `Đã tạo giao dịch ${payment.paymentNumber || payment.paymentId}. Kiểm tra giao dịch này trước khi xác nhận lại: ${error.message}`,
            };
          }
        }
        await refreshFromApi();
        return { ok: true, ...mapPaymentDto(finalPayment) };
      } catch (err) {
        return { ok: false, message: err.message || 'Tạo hóa đơn thanh toán thất bại.' };
      }
    }

    const nextNum = String(state.transactions.length + 1).padStart(3, '0');
    const invoiceId = `INV-${dayjs().format('YYYYMM')}-${nextNum}`;
    const newTx = {
      id: invoiceId,
      memberId: payload.memberId,
      memberName: payload.memberName,
      itemName: payload.itemName,
      amount: Number(payload.amount),
      method: payload.method || 'Tiền mặt',
      status: payload.status || 'Paid',
      createdAt: nowStr(),
      cashier: actorName || 'Hệ thống',
      note: payload.note || '',
    };

    setState((prev) => ({
      ...prev,
      transactions: [newTx, ...prev.transactions],
      auditLogs: appendAudit(
        prev,
        actorName,
        `Tạo hóa đơn ${invoiceId}`,
        'Payment',
        `${newTx.memberName} — ${newTx.itemName} (${newTx.amount.toLocaleString('vi-VN')}đ)`
      ),
    }));

    return { ok: true, ...newTx };
  };

  const confirmTransactionPaid = async (txId, method, actorName, receivedAmount) => {
    if (!ENV.USE_MOCK) {
      const target = state.transactions.find((transaction) => transaction.paymentId === txId);
      if (target?.raw?.method !== 'Cash' || target.raw.status !== 'Pending') {
        return { ok: false, message: 'Chỉ xác nhận thu tiền mặt cho giao dịch đang chờ.' };
      }
      if (receivedAmount == null || receivedAmount === '') {
        return { ok: false, message: 'Vui lòng nhập số tiền thực nhận.' };
      }
      try {
        const payment = await paymentsApi.confirmCashPayment(target.paymentId, { amount: receivedAmount });
        await refreshFromApi();
        return payment?.status === 'Succeeded'
          ? { ok: true }
          : { ok: false, message: 'Máy chủ chưa xác nhận đã thu tiền.' };
      } catch (err) {
        await refreshFromApi();
        return { ok: false, message: err.message || 'Chưa xác nhận được kết quả thu tiền.' };
      }
    }

    setState((prev) => {
      const target = prev.transactions.find((t) => t.id === txId);
      if (!target || target.status === 'Paid') return prev;
      return {
        ...prev,
        transactions: prev.transactions.map((t) =>
          t.id === txId ? { ...t, status: 'Paid', method: method || t.method } : t
        ),
        auditLogs: appendAudit(
          prev,
          actorName,
          `Xác nhận thanh toán hóa đơn ${txId}`,
          'Payment',
          `Số tiền: ${target.amount.toLocaleString('vi-VN')}đ (${method || target.method})`
        ),
      };
    });
    return { ok: true };
  };

  // ===================== FLOW 4 & 5: COACH PORTAL =====================
  const saveWorkoutPlan = async (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      try {
        const startDate = dayjs().format('YYYY-MM-DD');
        const endDate = dayjs().add(Number(payload.durationWeeks || 4) * 7, 'day').format('YYYY-MM-DD');
        const catalog = await coachApi.getExercises().catch(() => []);
        const defaultExerciseId = catalog[0]?.exerciseId || catalog[0]?.activityId || null;
        const enteredExercises = (payload.exercises || []).filter((ex) => ex?.name?.trim());
        const missingExerciseCatalog = enteredExercises.length > 0 && !defaultExerciseId;

        const normalizedItems = defaultExerciseId
          ? enteredExercises.map((ex) => {
                const matched = catalog.find(
                  (c) => c.name?.toLowerCase() === ex.name?.trim().toLowerCase()
                );
                const parsedReps = Number.parseInt(String(ex.reps ?? ''), 10);
                return {
                  exerciseId: ex.exerciseId || matched?.exerciseId || matched?.activityId || defaultExerciseId,
                  name: ex.name.trim(),
                  sets: Math.max(0, Number(ex.sets) || 3),
                  reps: Number.isFinite(parsedReps) && parsedReps >= 0 ? parsedReps : 12,
                  note: ex.note || (Number.isNaN(parsedReps) && ex.reps ? String(ex.reps) : ''),
                };
              })
          : [];

        const baseDto = {
          name: payload.title?.trim(),
          goal: payload.goal?.trim() || '',
          startDate,
          endDate,
          active: true,
          visibleToMember: true,
          itemsJson: JSON.stringify(normalizedItems),
        };
        if (payload.id) {
          await coachApi.updateWorkoutPlan(payload.id, {
            ...baseDto,
            memberId: payload.targetId,
          });
        } else if (payload.scope === 'Class') {
          const enrolledMemberIds = [
            ...new Set(
              state.bookings
                .filter((b) => b.classId === payload.targetId && b.status === 'Confirmed')
                .map((b) => b.memberId)
                .filter(Boolean)
            ),
          ];
          if (enrolledMemberIds.length === 0) {
            return {
              ok: false,
              message:
                'Lớp học này chưa có học viên nào đăng ký. Vui lòng chọn phạm vi "Cá nhân học viên" hoặc đợi có học viên đăng ký lớp.',
            };
          }
          await Promise.all(
            enrolledMemberIds.map((memberId) =>
              coachApi.createWorkoutPlan({
                ...baseDto,
                memberId,
              })
            )
          );
        } else {
          await coachApi.createWorkoutPlan({
            ...baseDto,
            memberId: payload.targetId,
          });
        }
        refreshSlice('workoutPlans');
        return {
          ok: true,
          warning: missingExerciseCatalog
            ? 'Đã lưu kế hoạch tập, nhưng danh mục bài tập trên máy chủ đang trống (GET /exercises trả 0 bài) nên danh sách bài tập chi tiết chưa thể gắn mã bài tập. Vui lòng liên hệ Quản trị viên bổ sung danh mục bài tập.'
            : null,
        };
      } catch (err) {
        return { ok: false, message: err.message || 'Lưu kế hoạch tập luyện thất bại.' };
      }
    }

    setState((prev) => {
      const exists = payload.id && prev.workoutPlans.some((p) => p.id === payload.id);
      const nextPlans = exists
        ? prev.workoutPlans.map((p) => (p.id === payload.id ? { ...p, ...payload } : p))
        : [
            {
              ...payload,
              id: Math.max(0, ...prev.workoutPlans.map((p) => p.id)) + 1,
              createdAt: dayjs().format('YYYY-MM-DD'),
            },
            ...prev.workoutPlans,
          ];
      return {
        ...prev,
        workoutPlans: nextPlans,
        auditLogs: appendAudit(
          prev,
          actorName,
          exists ? `Cập nhật kế hoạch tập "${payload.title}"` : `Tạo kế hoạch tập "${payload.title}"`,
          'Training',
          payload.targetName
        ),
      };
    });
    return { ok: true };
  };

  const deleteWorkoutPlan = async (planId, actorName) => {
    if (!ENV.USE_MOCK) {
      try {
        await coachApi.archiveWorkoutPlan(planId);
        setState((prev) => ({
          ...prev,
          workoutPlans: prev.workoutPlans.filter((p) => p.id !== planId && p.planId !== planId),
        }));
        refreshSlice('workoutPlans');
        return { ok: true };
      } catch (err) {
        notify.error(err.message || 'Lưu trữ kế hoạch tập thất bại.');
        return { ok: false, message: err.message };
      }
    }

    setState((prev) => ({
      ...prev,
      workoutPlans: prev.workoutPlans.filter((p) => p.id !== planId),
      auditLogs: appendAudit(prev, actorName, `Xóa kế hoạch tập ${planId}`, 'Training', ''),
    }));
    return { ok: true };
  };

  const saveAttendanceSession = async (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      const targetSessionId = payload.sessionId || payload.classId;
      if (!targetSessionId) {
        return { ok: false, message: 'Không xác định được buổi học cần điểm danh.' };
      }
      const rows = payload.records || [];
      const newEntries = rows
        .filter((r) => r.bookingId && !r.attendanceId)
        .map((r) => ({
          bookingId: r.bookingId,
          status: r.status || 'Present',
          notes: r.note || null,
        }));
      const updatedRows = rows.filter(
        (r) =>
          r.attendanceId &&
          !r.isLocked &&
          (r.status !== r.originalStatus || (r.note || '') !== (r.originalNote || ''))
      );

      if (newEntries.length === 0 && updatedRows.length === 0) {
        const hasAnySaved = rows.some((r) => r.attendanceId);
        return {
          ok: false,
          message: hasAnySaved
            ? 'Chưa có thay đổi trạng thái hoặc ghi chú nào để cập nhật.'
            : 'Không tìm thấy mã lượt đặt hợp lệ (bookingId) để gửi điểm danh lên máy chủ.',
        };
      }

      try {
        if (newEntries.length > 0) {
          await coachApi.recordSessionAttendance(targetSessionId, newEntries);
        }
        if (updatedRows.length > 0) {
          await Promise.all(
            updatedRows.map((row) =>
              coachApi.updateAttendance(row.attendanceId, {
                status: row.status || 'Present',
                notes: row.note || null,
                reason: `Cập nhật điểm danh bởi ${actorName || 'Huấn luyện viên'}`,
              })
            )
          );
        }
        refreshFromApi({ silent: true });
        return { ok: true };
      } catch (err) {
        const msg =
          err?.code === 'CLASS_SESSION_CLOSED'
            ? 'Chưa tới giờ học, chỉ có thể điểm danh khi buổi học đã bắt đầu.'
            : err?.message || 'Lưu điểm danh thất bại.';
        return { ok: false, message: msg };
      }
    }

    const sessionId = `${payload.classId}_${payload.date}`;
    setState((prev) => {
      const exists = prev.attendanceRecords.some((a) => a.id === sessionId);
      const nextItem = { ...payload, id: sessionId };
      return {
        ...prev,
        attendanceRecords: exists
          ? prev.attendanceRecords.map((a) => (a.id === sessionId ? nextItem : a))
          : [nextItem, ...prev.attendanceRecords],
        auditLogs: appendAudit(prev, actorName, `Lưu điểm danh lớp ${payload.className}`, 'Training', ''),
      };
    });
    return { ok: true };
  };

  const saveTrainingResult = async (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      try {
        const matchedPlan = state.workoutPlans.find((p) => p.targetId === payload.memberId);
        if (!matchedPlan) {
          return {
            ok: false,
            message: 'Học viên cần có ít nhất 1 kế hoạch tập luyện trước khi ghi nhận kết quả lên máy chủ.',
          };
        }
        await coachApi.createWorkoutResult({
          workoutPlanId: matchedPlan.id,
          memberId: payload.memberId,
          performedAt: payload.date ? dayjs(payload.date).toISOString() : new Date().toISOString(),
          status:
            payload.progressStatus === 'Vượt mục tiêu' || Number(payload.completionRate) >= 85
              ? 'Complete'
              : 'Partial',
          actualDurationSeconds: Number(payload.durationMins || 60) * 60,
          rating: Number(payload.rating || 4),
          notes: `${payload.metrics ? `[${payload.metrics}] ` : ''}${payload.feedback || ''}`.trim(),
        });
        refreshSlice('workoutResults');
        return { ok: true };
      } catch (err) {
        return { ok: false, message: err.message || 'Lưu kết quả buổi tập thất bại.' };
      }
    }

    setState((prev) => {
      const exists = payload.id && prev.trainingResults.some((r) => r.id === payload.id);
      const nextResults = exists
        ? prev.trainingResults.map((r) => (r.id === payload.id ? { ...r, ...payload } : r))
        : [
            {
              ...payload,
              id: Math.max(0, ...prev.trainingResults.map((r) => r.id)) + 1,
            },
            ...prev.trainingResults,
          ];
      return {
        ...prev,
        trainingResults: nextResults,
        auditLogs: appendAudit(prev, actorName, `Ghi nhận kết quả cho ${payload.memberName}`, 'Training', ''),
      };
    });
    return { ok: true };
  };

  const sendCoachMessage = async (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      const recipientIds =
        payload.targetType === 'Class'
          ? [
              ...new Set(
                state.bookings
                  .filter((b) => b.classId === payload.targetId && b.status === 'Confirmed')
                  .map((b) => b.memberId)
                  .filter(Boolean)
              ),
            ]
          : payload.targetId
            ? [payload.targetId]
            : [];

      if (recipientIds.length === 0) {
        return {
          ok: false,
          message: 'Không tìm thấy học viên nào để gửi thông báo.',
        };
      }

      const fullMessage = payload.dueDate
        ? `${payload.content}\n(Hạn hoàn thành: ${dayjs(payload.dueDate).format('DD/MM/YYYY')})`
        : payload.content;

      const results = await Promise.all(
        recipientIds.map(async (memberId) => {
          const matchedPlan = state.workoutPlans.find((p) => p.targetId === memberId);
          try {
            await reportsApi.sendCoachNotification({
              memberId,
              ...(matchedPlan?.id ? { workoutPlanId: matchedPlan.id } : {}),
              title: payload.title?.trim() || 'Thông báo từ Huấn luyện viên',
              message: fullMessage,
            });
            return { ok: true };
          } catch (err) {
            return { ok: false, err: err?.message || 'Gửi thông báo tới học viên thất bại.' };
          }
        })
      );
      let sentCount = results.filter((r) => r.ok).length;
      let lastError = results.find((r) => !r.ok)?.err || '';

      if (sentCount === 0) {
        return {
          ok: false,
          message: lastError || 'Gửi thông báo thất bại.',
        };
      }

      const newMsg = {
        ...payload,
        id: Date.now(),
        createdAt: nowStr(),
      };
      setState((prev) => ({
        ...prev,
        coachMessages: [newMsg, ...prev.coachMessages],
      }));
      return {
        ok: true,
        sentCount,
        failedCount: recipientIds.length - sentCount,
        warning:
          sentCount < recipientIds.length
            ? `Đã gửi thành công tới ${sentCount}/${recipientIds.length} học viên (${lastError}).`
            : null,
      };
    }

    const newMsg = {
      ...payload,
      id: Date.now(),
      createdAt: nowStr(),
    };
    setState((prev) => ({
      ...prev,
      coachMessages: [newMsg, ...prev.coachMessages],
      auditLogs: appendAudit(prev, actorName, `Gửi thông báo cho ${payload.targetName}`, 'Training', payload.title),
    }));
    return { ok: true, sentCount: 1, failedCount: 0 };
  };

  const markNotificationRead = async (notificationId) => {
    if (!ENV.USE_MOCK) {
      try {
        await reportsApi.markNotificationRead(notificationId);
      } catch (error) {
        notify.error(error.message || 'Không thể đánh dấu đã đọc. Vui lòng thử lại.');
        return false;
      }
    }
    setState((prev) => ({
      ...prev,
      notifications: (prev.notifications || []).map((n) =>
        n.id === notificationId ? { ...n, read: true } : n
      ),
    }));
  };

  const markAllNotificationsRead = async () => {
    const visible = new Set(state.notifications.map(n => n.id));
    if (!ENV.USE_MOCK) {
      try {
        await reportsApi.markAllNotificationsRead();
      } catch (error) {
        notify.error(error.message || 'Không thể đánh dấu đã đọc. Vui lòng thử lại.');
        return false;
      }
    }
    setState((prev) => ({
      ...prev,
      notifications: (prev.notifications || []).map(n => visible.has(n.id) ? { ...n, read: true } : n),
    }));
  };

  // ===================== RECEPTIONIST & MEMBER: CHECK-IN & SUPPORT TICKETS (100% BE API + MOCK) =====================
  const recordCheckin = async (target, staffName) => {
    if (!ENV.USE_MOCK) {
      try {
        const bookingId = target?.bookingId;
        const bookingNumber = target?.bookingNumber?.trim();
        if (!bookingId && !bookingNumber) {
          return { ok: false, message: 'Vui lòng chọn lượt đặt lớp hoặc nhập mã booking.' };
        }

        const res = await frontDeskApi.checkIn({ bookingId, bookingNumber });
        await refreshSlice('checkins');
        return {
          ok: true,
          data: res,
          message: `Check-in thành công cho ${res?.memberName || 'hội viên'} (${res?.className || 'buổi học'})!`,
        };
      } catch (err) {
        return {
          ok: false,
          message: err.message || 'Check-in thất bại.',
        };
      }
    }

    const memberId = typeof target === 'object' ? target?.memberId : target;
    const member = state.users.find((u) => u.id === memberId);
    if (!member) return { ok: false, message: 'Không tìm thấy hội viên trong hệ thống.' };
    if (member.status === 'Locked') {
      return { ok: false, message: `Tài khoản "${member.fullName}" hiện đang bị khóa.` };
    }
    const isExpired =
      member.membershipExpiry && dayjs(member.membershipExpiry).isBefore(dayjs().startOf('day'), 'day');
    if (isExpired) {
      return {
        ok: false,
        expired: true,
        message: `Gói "${member.membershipPackage || 'thành viên'}" của ${member.fullName} đã hết hạn! Cần gia hạn trước khi vào tập.`,
      };
    }

    const newCheckin = {
      id: Date.now(),
      memberId: member.id,
      memberName: member.fullName,
      phone: member.phone || '—',
      membershipPackage: member.membershipPackage || 'Gói thành viên',
      checkedInAt: nowStr(),
      staffName: staffName || 'Lễ tân',
      status: 'Verified',
    };

    setState((prev) => ({
      ...prev,
      checkins: [newCheckin, ...(prev.checkins || [])],
      auditLogs: appendAudit(
        prev,
        staffName,
        `Xác nhận Check-in cho ${member.fullName}`,
        'Check-in',
        `Gói: ${member.membershipPackage || 'Thành viên'}`
      ),
    }));

    return { ok: true, data: newCheckin, message: `Check-in thành công cho ${member.fullName}!` };
  };

  const createSupportTicket = async (payload, staffName) => {
    const rawSubject = (payload.title || payload.subject || '').trim();
    const rawDesc = (payload.description || payload.detail || '').trim();

    if (!ENV.USE_MOCK) {
      try {
        const beCategory = mapFeSupportCategoryToBe(payload.category);
        let relatedType = payload.relatedType;
        let relatedId = payload.relatedId;
        // The API needs a real payment for the Payment category.
        // Attach the member's newest payment so the form does not fail with 400.
        if (beCategory === 'Payment' && !relatedId) {
          const targetMemberId = role !== ROLES.MEMBER ? payload.memberId : user?.memberId;
          // Never fall back to another member's transaction when the member is unknown.
          if (!targetMemberId) {
            return { ok: false, message: 'Chưa xác định được hội viên để liên kết giao dịch.' };
          }
          const latestPayment = (state.transactions || [])
            .filter((p) => p?.paymentId && p.memberId === targetMemberId)
            .sort(
              (a, b) =>
                new Date(b.createdAt || b.raw?.paidAt || 0) - new Date(a.createdAt || a.raw?.paidAt || 0)
            )[0];
          if (!latestPayment) {
            return { ok: false, message: 'Hội viên chưa có giao dịch nào để liên kết. Vui lòng chọn danh mục khác.' };
          }
          relatedType = 'Payment';
          relatedId = latestPayment.paymentId;
        }
        const created = await frontDeskApi.createSupportRequest({
          ...(role !== ROLES.MEMBER && payload.memberId ? { memberId: payload.memberId } : {}),
          category: beCategory,
          subject: rawSubject.length >= 5 ? rawSubject : `${rawSubject} - Yêu cầu hỗ trợ`,
          description: rawDesc.length >= 10 ? rawDesc : `${rawDesc || rawSubject} (Gửi từ cổng SportHub)`,
          ...(relatedType ? { relatedType } : {}),
          ...(relatedId ? { relatedId } : {}),
        });
        const mappedCreated = mapSupportRequestDto(created);
        setState((prev) => ({
          ...prev,
          supportTickets: [mappedCreated, ...prev.supportTickets],
        }));
        refreshSlice('support');
        return { ok: true, data: mappedCreated };
      } catch (err) {
        return { ok: false, message: err.message || 'Gửi yêu cầu hỗ trợ thất bại.' };
      }
    }

    const nextNum = 100 + (state.supportTickets?.length || 0) + 1;
    const newTicket = {
      ...payload,
      id: `TK-${nextNum}`,
      title: rawSubject,
      subject: rawSubject,
      description: rawDesc,
      detail: rawDesc,
      status: 'New',
      createdAt: nowStr(),
      handledBy: staffName || 'Lễ tân',
      replies: [],
      replyCount: 0,
    };

    setState((prev) => ({
      ...prev,
      supportTickets: [newTicket, ...(prev.supportTickets || [])],
      notifications: [
        {
          id: Date.now() + 1,
          title: rawSubject || 'Yêu cầu mới từ hội viên',
          content: `${payload.memberName || 'Hội viên'}: ${rawDesc || rawSubject}`,
          time: dayjs().format('DD/MM HH:mm'),
          read: false,
          type: 'support',
        },
        ...(prev.notifications || []),
      ],
      auditLogs: appendAudit(
        prev,
        staffName,
        `Tạo phiếu hỗ trợ ${newTicket.id}`,
        'Support',
        `${payload.memberName}: ${rawSubject}`
      ),
    }));

    return { ok: true, data: newTicket };
  };

  const updateSupportTicketStatus = async (ticketId, nextStatus, staffName) => {
    if (!ENV.USE_MOCK) {
      const target = (state.supportTickets || []).find(
        (t) => t.id === ticketId || t.supportRequestId === ticketId
      );
      const beId = target?.supportRequestId || ticketId;
      try {
        // BE yêu cầu Lễ tân phải tự nhận phiếu (assign) trước khi đổi trạng thái sang InProgress/Resolved
        if (
          role === ROLES.RECEPTIONIST &&
          user?.employeeId &&
          target?.assignedToUserId !== user?.userId
        ) {
          await frontDeskApi.assignSupportRequest(beId, user.employeeId);
        }
        const beStatus = mapFeSupportStatusToBe(nextStatus);
        // Nếu vừa assign tự chuyển sang InProgress mà mục tiêu cũng là InProgress -> không cần gọi thừa
        if (!(role === ROLES.RECEPTIONIST && target?.status === 'New' && beStatus === 'InProgress')) {
          await frontDeskApi.changeSupportRequestStatus(beId, beStatus);
        }
        refreshSlice('support');
        return { ok: true };
      } catch (err) {
        return { ok: false, message: err.message || 'Cập nhật trạng thái phiếu hỗ trợ thất bại.' };
      }
    }

    setState((prev) => {
      const target = (prev.supportTickets || []).find((t) => t.id === ticketId);
      if (!target) return prev;
      return {
        ...prev,
        supportTickets: (prev.supportTickets || []).map((t) =>
          t.id === ticketId ? { ...t, status: nextStatus, handledBy: staffName || t.handledBy } : t
        ),
        auditLogs: appendAudit(
          prev,
          staffName,
          `Cập nhật phiếu ${ticketId} -> ${nextStatus}`,
          'Support',
          target.title || target.subject
        ),
      };
    });
    return { ok: true };
  };

  const replySupportTicket = async (ticketId, body, actorName) => {
    const cleanBody = (body || '').trim();
    if (!cleanBody) return { ok: false, message: 'Vui lòng nhập nội dung phản hồi.' };

    if (!ENV.USE_MOCK) {
      const target = (state.supportTickets || []).find(
        (t) => t.id === ticketId || t.supportRequestId === ticketId
      );
      const beId = target?.supportRequestId || ticketId;
      try {
        if (
          role === ROLES.RECEPTIONIST &&
          user?.employeeId &&
          target?.assignedToUserId !== user?.userId
        ) {
          await frontDeskApi.assignSupportRequest(beId, user.employeeId);
        }
        const updated = await frontDeskApi.replySupportRequest(beId, cleanBody);
        const mappedUpdated = mapSupportRequestDto(updated);
        setState((prev) => ({
          ...prev,
          supportTickets: prev.supportTickets.map((t) =>
            t.id === mappedUpdated.id || t.supportRequestId === mappedUpdated.supportRequestId
              ? mappedUpdated
              : t
          ),
        }));
        refreshSlice('support');
        return { ok: true, data: mappedUpdated };
      } catch (err) {
        return { ok: false, message: err.message || 'Gửi phản hồi thất bại.' };
      }
    }

    const replyItem = {
      id: Date.now(),
      senderName: actorName || 'Lễ tân',
      senderKind: role === ROLES.MEMBER ? 'Member' : 'Staff',
      body: cleanBody,
      createdAt: nowStr(),
    };
    setState((prev) => ({
      ...prev,
      supportTickets: (prev.supportTickets || []).map((t) =>
        t.id === ticketId
          ? {
              ...t,
              replies: [...(t.replies || []), replyItem],
              replyCount: (t.replyCount || 0) + 1,
            }
          : t
      ),
    }));
    return { ok: true, data: replyItem };
  };

  const getSupportTicketDetail = async (ticketId) => {
    const target = (state.supportTickets || []).find(
      (t) => t.id === ticketId || t.supportRequestId === ticketId
    );
    if (!ENV.USE_MOCK) {
      try {
        const beId = target?.supportRequestId || ticketId;
        const dto = await frontDeskApi.getSupportRequestById(beId);
        return { ok: true, data: mapSupportRequestDto(dto) };
      } catch (err) {
        return { ok: false, message: err.message || 'Không tải được chi tiết phiếu hỗ trợ.' };
      }
    }
    return { ok: true, data: target || null };
  };

  const resetMockStore = () => {
    localStorage.removeItem(STORE_KEY);
    setState(getInitialState());
  };

  return (
    <DataContext.Provider
      value={{
        ...state,
        saveUser,
        toggleUserStatus,
        savePackage,
        togglePackageStatus,
        saveRolePermissions,
        resetRolePermissions,
        saveSport,
        deleteSport,
        saveRoom,
        toggleRoomStatus,
        deleteRoom,
        saveClass,
        deleteClass,
        bookClass,
        bookCourse,
        cancelBooking,
        cancelBookingById,
        cancelBookingFromSupport,
        createTransaction,
        confirmTransactionPaid,
        saveWorkoutPlan,
        deleteWorkoutPlan,
        saveAttendanceSession,
        saveTrainingResult,
        sendCoachMessage,
        markNotificationRead,
        markAllNotificationsRead,
        recordCheckin,
        createSupportTicket,
        updateSupportTicketStatus,
        replySupportTicket,
        getSupportTicketDetail,
        apiLoading,
        refreshFromApi,
        getMemberMembership,
        membershipSnapshot,
        saveMembershipAtCounter,
        startOnlineMembershipPayment,
        recordTransfer,
        syncRolePermissionsToApi,
        resetMockStore,
      }}
    >
      {children}
    </DataContext.Provider>
  );
}

export function useData() {
  const ctx = useContext(DataContext);
  if (!ctx) throw new Error('useData phải được dùng bên trong DataProvider');
  return ctx;
}
