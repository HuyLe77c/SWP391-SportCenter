import { createContext, useCallback, useContext, useEffect, useState } from 'react';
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
import { ENV } from '@/config/env';
import { useAuth, mapFeRoleToBackend } from '@/contexts/AuthContext';
import {
  classesApi,
  coachApi,
  paymentsApi,
  plansApi,
  reportsApi,
  usersApi,
} from '@/api';
import {
  mapAuditLogDto,
  mapEmployeeDto,
  mapMemberDto,
  mapNotificationDto,
  mapPaymentDto,
  mapPlanDto,
  mapSessionOrClassDto,
  mapSportDto,
  mapWorkoutPlanDto,
} from '@/api/mappers';
import { notify } from '@/utils/notify';

const STORE_KEY = 'sporthub_mock_store_v2';

const DEFAULT_ROLE_PERMISSIONS = {
  [ROLES.MANAGER]: {
    users: { view: true, create: true, edit: true, delete: true },
    packages: { view: true, create: true, edit: true, delete: true },
    classes: { view: true, create: true, edit: true, delete: true },
    payments: { view: true, create: true, edit: true, delete: false },
    reports: { view: true, create: false, edit: false, delete: false },
    roles: { view: true, create: true, edit: true, delete: false },
    audit: { view: true, create: false, edit: false, delete: false },
  },
  [ROLES.RECEPTIONIST]: {
    users: { view: true, create: true, edit: true, delete: false },
    packages: { view: true, create: false, edit: false, delete: false },
    classes: { view: true, create: false, edit: true, delete: false },
    payments: { view: true, create: true, edit: true, delete: false },
    reports: { view: false, create: false, edit: false, delete: false },
    roles: { view: false, create: false, edit: false, delete: false },
    audit: { view: false, create: false, edit: false, delete: false },
  },
  [ROLES.COACH]: {
    users: { view: true, create: false, edit: false, delete: false },
    packages: { view: false, create: false, edit: false, delete: false },
    classes: { view: true, create: false, edit: true, delete: false },
    payments: { view: false, create: false, edit: false, delete: false },
    reports: { view: false, create: false, edit: false, delete: false },
    roles: { view: false, create: false, edit: false, delete: false },
    audit: { view: false, create: false, edit: false, delete: false },
  },
  [ROLES.MEMBER]: {
    users: { view: false, create: false, edit: false, delete: false },
    packages: { view: true, create: false, edit: false, delete: false },
    classes: { view: true, create: true, edit: false, delete: true },
    payments: { view: true, create: true, edit: false, delete: false },
    reports: { view: false, create: false, edit: false, delete: false },
    roles: { view: false, create: false, edit: false, delete: false },
    audit: { view: false, create: false, edit: false, delete: false },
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
      { name: 'Burpees cơ bản', sets: 3, reps: '12 lần', note: 'Nghỉ 45 giây giữa hiệp' },
      { name: 'Plank giữ thẳng thân', sets: 3, reps: '60 giây', note: 'Không võng lưng dưới' },
    ],
  },
  {
    id: 2,
    coachId: 2,
    coachName: 'Trần Hoàng Long',
    title: 'Giáo án CrossFit Nền Tảng Cả Lớp',
    scope: 'Class',
    targetId: 101,
    targetName: 'CrossFit Đốt Mỡ Sáng',
    level: 'Cơ bản',
    durationWeeks: 6,
    goal: 'Xây dựng nền tảng thể lực toàn thân cho lớp sáng',
    createdAt: '2026-11-20',
    exercises: [
      { name: 'Air Squat khởi động', sets: 3, reps: '20 lần', note: 'Mở gối theo mũi chân' },
      { name: 'Push-up / Knee Push-up', sets: 4, reps: '12 lần', note: 'Hạ ngực có kiểm soát' },
      { name: 'Box Step-up / Box Jump', sets: 4, reps: '14 lần', note: 'Tiếp đất nhẹ nhàng' },
    ],
  },
];

const INITIAL_ATTENDANCE = [
  {
    id: '101_2026-11-28',
    classId: 101,
    className: 'CrossFit Đốt Mỡ Sáng',
    coachId: 2,
    date: '2026-11-28',
    records: [
      { memberId: 3, memberName: 'Lê Thị Thu Hà', status: 'Present', note: 'Hoàn thành tốt bài HIIT' },
      { memberId: 7, memberName: 'Ngô Quang Huy', status: 'Present', note: 'Thể lực ổn định' },
    ],
  },
  {
    id: '103_2026-11-27',
    classId: 103,
    className: 'Boxing Cơ Bản & Tự Vệ',
    coachId: 2,
    date: '2026-11-27',
    records: [
      { memberId: 7, memberName: 'Ngô Quang Huy', status: 'Present', note: 'Đấm tổ hợp Jab-Cross tốt' },
      { memberId: 8, memberName: 'Bùi Thanh Tùng', status: 'Late', note: 'Đến muộn 10 phút' },
    ],
  },
];

const INITIAL_TRAINING_RESULTS = [
  {
    id: 1,
    coachId: 2,
    coachName: 'Trần Hoàng Long',
    memberId: 3,
    memberName: 'Lê Thị Thu Hà',
    classId: 101,
    className: 'CrossFit Đốt Mỡ Sáng',
    date: '2026-11-28',
    durationMins: 60,
    caloriesBurned: 480,
    completionRate: 95,
    metrics: 'Plank 65s (+10s), HIIT hoàn thành 4/4 hiệp',
    progressStatus: 'Vượt mục tiêu',
    rating: 5,
    feedback: 'Sức bền tim mạch cải thiện rõ rệt so với tuần trước, giữ nhịp thở rất tốt!',
  },
  {
    id: 2,
    coachId: 2,
    coachName: 'Trần Hoàng Long',
    memberId: 7,
    memberName: 'Ngô Quang Huy',
    classId: 103,
    className: 'Boxing Cơ Bản & Tự Vệ',
    date: '2026-11-27',
    durationMins: 75,
    caloriesBurned: 620,
    completionRate: 90,
    metrics: 'Bench Press 65kg x 8, Footwork 5 hiệp',
    progressStatus: 'Đúng tiến độ',
    rating: 4,
    feedback: 'Lực tay và phản xạ tốt, cần chú ý xoay hông sâu hơn khi tung cú Hook.',
  },
];

const INITIAL_COACH_MESSAGES = [
  {
    id: 1,
    coachId: 2,
    coachName: 'Trần Hoàng Long',
    targetType: 'Individual',
    targetId: 3,
    targetName: 'Lê Thị Thu Hà',
    category: 'Homework',
    title: 'Bài tập về nhà cuối tuần — Core & Giãn cơ',
    content: 'Thực hiện 3 hiệp Plank 45 giây + giãn cơ hông 10 phút trước khi ngủ vào Chủ Nhật.',
    dueDate: '2026-12-01',
    createdAt: '2026-11-29 19:00',
  },
];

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
});

const getInitialState = () => {
  const defaults = getDefaultSeed();
  try {
    const raw = localStorage.getItem(STORE_KEY);
    if (raw) {
      const parsed = JSON.parse(raw);
      if (parsed && Array.isArray(parsed.users) && Array.isArray(parsed.classes)) {
        // Luôn merge với defaultSeed để không bao giờ bị undefined khi bổ sung module mới
        return { ...defaults, ...parsed };
      }
    }
  } catch {
    // fallback to default seed
  }
  return defaults;
};

const DataContext = createContext(null);

export function DataProvider({ children }) {
  const { user, isAuthenticated, role } = useAuth();
  const [state, setState] = useState(getInitialState);
  const [apiLoading, setApiLoading] = useState(false);

  useEffect(() => {
    if (!ENV.USE_MOCK) return;
    try {
      localStorage.setItem(STORE_KEY, JSON.stringify(state));
    } catch {
      // ignore storage quota errors
    }
  }, [state]);

  // Đồng bộ dữ liệu thật từ Backend .NET khi VITE_USE_MOCK=false
  const refreshFromApi = useCallback(async () => {
    if (ENV.USE_MOCK || !isAuthenticated) return;
    setApiLoading(true);
    try {
      const [
        plansRes,
        sportsRes,
        sessionsRes,
        classesRes,
        notificationsRes,
        membersRes,
        employeesRes,
        paymentsRes,
        auditRes,
        bookingsRes,
        workoutPlansRes,
      ] = await Promise.allSettled([
        plansApi.getPlans(),
        classesApi.getSports(),
        classesApi.getClassSessions(),
        classesApi.getClasses(),
        reportsApi.getNotifications(),
        role === ROLES.MANAGER || role === ROLES.RECEPTIONIST ? usersApi.getMembers() : Promise.resolve(null),
        role === ROLES.MANAGER || role === ROLES.RECEPTIONIST ? usersApi.getEmployees() : Promise.resolve(null),
        role !== ROLES.COACH ? paymentsApi.getPayments() : Promise.resolve(null),
        role === ROLES.MANAGER ? reportsApi.getAuditLogs() : Promise.resolve(null),
        role === ROLES.MEMBER ? classesApi.getMyBookings() : Promise.resolve(null),
        role === ROLES.COACH || role === ROLES.MEMBER ? coachApi.getWorkoutPlans() : Promise.resolve(null),
      ]);

      setState((prev) => {
        const next = { ...prev };

        if (plansRes.status === 'fulfilled' && Array.isArray(plansRes.value)) {
          next.packages = plansRes.value.map(mapPlanDto);
        }
        if (sportsRes.status === 'fulfilled' && Array.isArray(sportsRes.value)) {
          next.sports = sportsRes.value.map(mapSportDto);
        }
        if (sessionsRes.status === 'fulfilled' && Array.isArray(sessionsRes.value) && sessionsRes.value.length > 0) {
          next.classes = sessionsRes.value.map((s) => mapSessionOrClassDto(s));
        } else if (classesRes.status === 'fulfilled' && Array.isArray(classesRes.value)) {
          next.classes = classesRes.value.map((c) => mapSessionOrClassDto(null, c));
        }
        if (notificationsRes.status === 'fulfilled' && Array.isArray(notificationsRes.value)) {
          next.notifications = notificationsRes.value.map(mapNotificationDto);
        }

        const mappedMembers =
          membersRes.status === 'fulfilled' && Array.isArray(membersRes.value)
            ? membersRes.value.map(mapMemberDto)
            : null;
        const mappedEmployees =
          employeesRes.status === 'fulfilled' && Array.isArray(employeesRes.value)
            ? employeesRes.value.map(mapEmployeeDto)
            : null;
        if (mappedMembers || mappedEmployees) {
          next.users = [...(mappedEmployees || []), ...(mappedMembers || [])];
        }

        if (paymentsRes.status === 'fulfilled' && Array.isArray(paymentsRes.value)) {
          next.transactions = paymentsRes.value.map(mapPaymentDto);
        }
        if (auditRes.status === 'fulfilled' && Array.isArray(auditRes.value)) {
          next.auditLogs = auditRes.value.map(mapAuditLogDto);
        }
        if (bookingsRes.status === 'fulfilled' && Array.isArray(bookingsRes.value)) {
          next.bookings = bookingsRes.value.map((b) => ({
            id: b.bookingId,
            memberId: b.memberId,
            classId: b.sessionId || b.classId,
            bookedAt: b.bookedAt ? dayjs(b.bookedAt).format('YYYY-MM-DD HH:mm') : '',
            status: b.status === 'Confirmed' ? 'Confirmed' : b.status,
          }));
        }
        if (workoutPlansRes.status === 'fulfilled' && Array.isArray(workoutPlansRes.value)) {
          next.workoutPlans = workoutPlansRes.value.map(mapWorkoutPlanDto);
        }

        return next;
      });
    } finally {
      setApiLoading(false);
    }
  }, [isAuthenticated, role]);

  useEffect(() => {
    if (!ENV.USE_MOCK && isAuthenticated) {
      refreshFromApi();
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
  const saveUser = (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      const isMember = payload.role === ROLES.MEMBER;
      const apiCall = isMember
        ? payload.memberId
          ? usersApi.updateMember(payload.memberId, {
              fullName: payload.fullName,
              email: payload.email,
              phoneNumber: payload.phone,
              notes: payload.goal,
            })
          : usersApi.createMember({
              fullName: payload.fullName,
              email: payload.email,
              phoneNumber: payload.phone,
              notes: payload.goal,
            })
        : payload.employeeId
          ? usersApi.updateEmployee(payload.employeeId, {
              fullName: payload.fullName,
              email: payload.email,
              phoneNumber: payload.phone,
              position: payload.specialty || payload.role,
            })
          : usersApi.createEmployee({
              fullName: payload.fullName,
              email: payload.email,
              phoneNumber: payload.phone,
              position: payload.specialty || payload.role,
              hireDate: dayjs().format('YYYY-MM-DD'),
              role: mapFeRoleToBackend(payload.role),
            });

      apiCall
        .then(() => refreshFromApi())
        .catch((err) => notify.error(err.message || 'Lưu tài khoản thất bại.'));
      return;
    }

    setState((prev) => {
      const exists = payload.id && prev.users.some((u) => u.id === payload.id);
      const avatar = (payload.fullName || 'U')
        .trim()
        .split(/\s+/)
        .slice(-2)
        .map((w) => w[0]?.toUpperCase() || '')
        .join('');

      const nextUsers = exists
        ? prev.users.map((u) => (u.id === payload.id ? { ...u, ...payload, avatar } : u))
        : [
            {
              ...payload,
              id: Math.max(0, ...prev.users.map((u) => u.id)) + 1,
              status: payload.status || 'Active',
              avatar,
            },
            ...prev.users,
          ];

      return {
        ...prev,
        users: nextUsers,
        auditLogs: appendAudit(
          prev,
          actorName,
          exists ? `Cập nhật tài khoản ${payload.fullName}` : `Tạo tài khoản mới ${payload.fullName}`,
          'Users',
          `Vai trò: ${payload.role} | Email: ${payload.email}`
        ),
      };
    });
  };

  const toggleUserStatus = (userId, actorName) => {
    if (!ENV.USE_MOCK) {
      const target = state.users.find((u) => u.id === userId);
      if (target) {
        const isActive = target.status === 'Active';
        const call =
          target.role === ROLES.MEMBER
            ? isActive
              ? usersApi.blockMember(target.memberId || target.id)
              : usersApi.activateMember(target.memberId || target.id)
            : isActive
              ? usersApi.terminateEmployee(target.employeeId || target.id)
              : usersApi.activateEmployee(target.employeeId || target.id);
        call
          .then(() => refreshFromApi())
          .catch((err) => notify.error(err.message || 'Cập nhật trạng thái thất bại.'));
      }
      return;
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
  };

  // ===================== FLOW 1: PACKAGES =====================
  const savePackage = (payload, actorName) => {
    if (!ENV.USE_MOCK) {
      const dto = {
        code: payload.code || `PKG-${Date.now().toString().slice(-4)}`,
        name: payload.name,
        description: payload.description,
        price: Number(payload.price),
        durationValue: Number(payload.durationDays || 30),
        durationUnit: 'Days',
        isActive: payload.status !== 'Inactive',
      };
      const call = payload.id ? plansApi.updatePlan(payload.id, dto) : plansApi.createPlan(dto);
      call
        .then(() => refreshFromApi())
        .catch((err) => notify.error(err.message || 'Lưu gói thành viên thất bại.'));
      return;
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
          `Học phí: ${Number(payload.price).toLocaleString('vi-VN')}đ | ${payload.durationDays} ngày`
        ),
      };
    });
  };

  const togglePackageStatus = (packageId, actorName) => {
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
  };

  // ===================== FLOW 1: ROLES & PERMISSIONS =====================
  const saveRolePermissions = (nextPermissions, actorName) => {
    if (!ENV.USE_MOCK) {
      syncRolePermissionsToApi(nextPermissions);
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
  };

  const resetRolePermissions = (actorName) => {
    saveRolePermissions(DEFAULT_ROLE_PERMISSIONS, actorName);
  };

  // ===================== FLOW 2: SPORTS, ROOMS, CLASSES =====================
  const saveSport = (payload, actorName) => {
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
  };

  const deleteSport = (sportId, actorName) => {
    setState((prev) => {
      const target = prev.sports.find((s) => s.id === sportId);
      return {
        ...prev,
        sports: prev.sports.filter((s) => s.id !== sportId),
        auditLogs: appendAudit(prev, actorName, `Xóa bộ môn ${target?.name || sportId}`, 'Schedule', ''),
      };
    });
  };

  const saveRoom = (payload, actorName) => {
    setState((prev) => {
      const exists = payload.id && prev.rooms.some((r) => r.id === payload.id);
      const nextRooms = exists
        ? prev.rooms.map((r) => (r.id === payload.id ? { ...r, ...payload } : r))
        : [...prev.rooms, { ...payload, id: Math.max(0, ...prev.rooms.map((r) => r.id)) + 1 }];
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
  };

  const saveClass = (payload, actorName) => {
    // Kiểm tra trùng lịch phòng tập & trùng lịch HLV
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

      const enriched = {
        ...payload,
        sportName: sport?.name || payload.sportName || '',
        roomName: room?.name || payload.roomName || '',
        coachName: coach?.fullName || payload.coachName || 'Chưa phân công',
      };

      const nextClasses = exists
        ? prev.classes.map((c) => (c.id === payload.id ? { ...c, ...enriched } : c))
        : [
            {
              ...enriched,
              id: Math.max(100, ...prev.classes.map((c) => c.id)) + 1,
              enrolled: 0,
              status: payload.status || 'Open',
            },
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

  const deleteClass = (classId, actorName) => {
    setState((prev) => {
      const target = prev.classes.find((c) => c.id === classId);
      return {
        ...prev,
        classes: prev.classes.filter((c) => c.id !== classId),
        bookings: prev.bookings.filter((b) => b.classId !== classId),
        auditLogs: appendAudit(prev, actorName, `Xóa lớp học ${target?.name || classId}`, 'Schedule', ''),
      };
    });
  };

  // ===================== FLOW 2: MEMBER CLASS BOOKING =====================
  const bookClass = (memberId, classId) => {
    const member = state.users.find((u) => u.id === memberId);
    const targetClass = state.classes.find((c) => c.id === classId);
    if (!targetClass) return { ok: false, message: 'Không tìm thấy lớp học.' };

    // Check gói thành viên còn hạn
    if (member?.membershipExpiry && dayjs(member.membershipExpiry).isBefore(dayjs(), 'day')) {
      return { ok: false, message: 'Gói thành viên của bạn đã hết hạn. Vui lòng gia hạn trước khi đăng ký lớp!' };
    }

    // Check đã đăng ký chưa
    const already = state.bookings.some(
      (b) => b.memberId === memberId && b.classId === classId && b.status === 'Confirmed'
    );
    if (already) return { ok: false, message: 'Bạn đã đăng ký lớp học này rồi.' };

    // Check còn chỗ không
    if (targetClass.enrolled >= targetClass.capacity || targetClass.status === 'Full') {
      return { ok: false, message: 'Lớp học này đã đủ học viên.' };
    }

    // Check trùng lịch tập cá nhân
    const myClassIds = state.bookings
      .filter((b) => b.memberId === memberId && b.status === 'Confirmed')
      .map((b) => b.classId);

    const parseDays = (str) =>
      String(str || '')
        .replace(/Thứ\s*/gi, '')
        .split(',')
        .map((d) => d.trim())
        .filter(Boolean);

    const targetDays = parseDays(targetClass.dayOfWeek);
    const conflictingClass = state.classes.find((c) => {
      if (!myClassIds.includes(c.id)) return false;
      const overlapDay = parseDays(c.dayOfWeek).some((d) => targetDays.includes(d));
      const overlapTime = targetClass.startTime < c.endTime && c.startTime < targetClass.endTime;
      return overlapDay && overlapTime;
    });

    if (conflictingClass) {
      return {
        ok: false,
        message: `Trùng lịch với lớp "${conflictingClass.name}" (${conflictingClass.dayOfWeek}, ${conflictingClass.startTime}–${conflictingClass.endTime}).`,
      };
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
        notifications: [
          {
            id: Date.now(),
            title: 'Đăng ký lớp học thành công',
            content: `Bạn đã đăng ký lớp ${targetClass.name} (${targetClass.dayOfWeek}, ${targetClass.startTime}–${targetClass.endTime}).`,
            time: 'Vừa xong',
            read: false,
            type: 'schedule',
          },
          ...prev.notifications,
        ],
      };
    });

    return { ok: true, message: `Đăng ký lớp "${targetClass.name}" thành công!` };
  };

  const cancelBooking = (memberId, classId) => {
    const targetClass = state.classes.find((c) => c.id === classId);
    setState((prev) => ({
      ...prev,
      bookings: prev.bookings.filter((b) => !(b.memberId === memberId && b.classId === classId)),
      classes: prev.classes.map((c) => {
        if (c.id !== classId) return c;
        const nextEnrolled = Math.max(0, c.enrolled - 1);
        return { ...c, enrolled: nextEnrolled, status: nextEnrolled < c.capacity ? 'Open' : c.status };
      }),
      notifications: targetClass
        ? [
            {
              id: Date.now(),
              title: 'Đã hủy đăng ký lớp học',
              content: `Bạn đã hủy lịch lớp ${targetClass.name}.`,
              time: 'Vừa xong',
              read: false,
              type: 'schedule',
            },
            ...prev.notifications,
          ]
        : prev.notifications,
    }));
    return { ok: true, message: `Đã hủy đăng ký lớp "${targetClass?.name || ''}".` };
  };

  // ===================== FLOW 3: PAYMENTS & INVOICES =====================
  const createTransaction = (payload, actorName) => {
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

    setState((prev) => {
      // Nếu mua gói thành viên và đã Paid -> tự gia hạn gói cho member
      let nextUsers = prev.users;
      if (payload.packageId && newTx.status === 'Paid') {
        const pkg = prev.packages.find((p) => p.id === payload.packageId);
        if (pkg) {
          nextUsers = prev.users.map((u) => {
            if (u.id !== payload.memberId) return u;
            const baseDate =
              u.membershipExpiry && dayjs(u.membershipExpiry).isAfter(dayjs())
                ? dayjs(u.membershipExpiry)
                : dayjs();
            return {
              ...u,
              membershipPackage: pkg.name,
              membershipExpiry: baseDate.add(pkg.durationDays, 'day').format('YYYY-MM-DD'),
              status: 'Active',
            };
          });
        }
      }

      // Cộng doanh thu vào tháng gần nhất nếu Paid
      const nextSeries = prev.revenueSeries.map((item, idx) =>
        idx === prev.revenueSeries.length - 1 && newTx.status === 'Paid'
          ? { ...item, revenue: item.revenue + newTx.amount }
          : item
      );

      return {
        ...prev,
        users: nextUsers,
        transactions: [newTx, ...prev.transactions],
        revenueSeries: nextSeries,
        notifications:
          newTx.status === 'Paid'
            ? [
                {
                  id: Date.now() + 1,
                  title: `Thanh toán thành công (${invoiceId})`,
                  content: `${newTx.itemName} — ${newTx.amount.toLocaleString('vi-VN')}đ qua ${newTx.method}.`,
                  time: 'Vừa xong',
                  read: false,
                  type: 'membership',
                },
                ...prev.notifications,
              ]
            : prev.notifications,
        auditLogs: appendAudit(
          prev,
          actorName,
          `Tạo hóa đơn ${invoiceId}`,
          'Payment',
          `${newTx.memberName} — ${newTx.itemName} (${newTx.amount.toLocaleString('vi-VN')}đ)`
        ),
      };
    });

    return newTx;
  };

  const confirmTransactionPaid = (txId, method, actorName) => {
    if (!ENV.USE_MOCK) {
      const target = state.transactions.find((t) => t.id === txId || t.paymentId === txId);
      if (target?.paymentId) {
        paymentsApi
          .confirmCashPayment(target.paymentId, { notes: `Xác nhận bởi ${actorName}` })
          .then(() => refreshFromApi())
          .catch((err) => notify.error(err.message || 'Xác nhận thanh toán thất bại.'));
      }
      return;
    }

    setState((prev) => {
      const target = prev.transactions.find((t) => t.id === txId);
      if (!target || target.status === 'Paid') return prev;
      const nextSeries = prev.revenueSeries.map((item, idx) =>
        idx === prev.revenueSeries.length - 1 ? { ...item, revenue: item.revenue + target.amount } : item
      );
      return {
        ...prev,
        transactions: prev.transactions.map((t) =>
          t.id === txId ? { ...t, status: 'Paid', method: method || t.method } : t
        ),
        revenueSeries: nextSeries,
        auditLogs: appendAudit(
          prev,
          actorName,
          `Xác nhận thanh toán hóa đơn ${txId}`,
          'Payment',
          `Số tiền: ${target.amount.toLocaleString('vi-VN')}đ (${method || target.method})`
        ),
      };
    });
  };

  // ===================== FLOW 4 & 5: COACH PORTAL =====================
  const saveWorkoutPlan = (payload, actorName) => {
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
        notifications: [
          {
            id: Date.now() + 2,
            title: exists ? 'Kế hoạch tập luyện được cập nhật' : 'HLV vừa giao kế hoạch tập luyện mới',
            content: `${payload.title} (${payload.targetName}) — ${payload.exercises?.length || 0} bài tập.`,
            time: 'Vừa xong',
            read: false,
            type: 'coach',
          },
          ...prev.notifications,
        ],
        auditLogs: appendAudit(
          prev,
          actorName,
          exists ? `Cập nhật kế hoạch tập "${payload.title}"` : `Tạo kế hoạch tập "${payload.title}"`,
          'Training',
          `Áp dụng cho: ${payload.targetName} (${payload.scope === 'Class' ? 'Cả lớp' : 'Cá nhân'})`
        ),
      };
    });
  };

  const deleteWorkoutPlan = (planId, actorName) => {
    setState((prev) => {
      const target = prev.workoutPlans.find((p) => p.id === planId);
      return {
        ...prev,
        workoutPlans: prev.workoutPlans.filter((p) => p.id !== planId),
        auditLogs: appendAudit(prev, actorName, `Xóa kế hoạch tập "${target?.title || planId}"`, 'Training', ''),
      };
    });
  };

  const saveAttendanceSession = (payload, actorName) => {
    const sessionId = `${payload.classId}_${payload.date}`;
    setState((prev) => {
      const exists = prev.attendanceRecords.some((a) => a.id === sessionId);
      const nextItem = { ...payload, id: sessionId };
      const nextList = exists
        ? prev.attendanceRecords.map((a) => (a.id === sessionId ? nextItem : a))
        : [nextItem, ...prev.attendanceRecords];
      const presentCount = (payload.records || []).filter((r) => r.status === 'Present').length;
      return {
        ...prev,
        attendanceRecords: nextList,
        auditLogs: appendAudit(
          prev,
          actorName,
          `Lưu điểm danh lớp ${payload.className} (${payload.date})`,
          'Training',
          `Có mặt: ${presentCount}/${payload.records?.length || 0} học viên`
        ),
      };
    });
  };

  const saveTrainingResult = (payload, actorName) => {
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
        notifications: [
          {
            id: Date.now() + 3,
            title: `Nhận xét & Kết quả buổi tập từ HLV ${payload.coachName}`,
            content: `${payload.memberName} (${payload.className}): ${payload.feedback}`,
            time: 'Vừa xong',
            read: false,
            type: 'coach',
          },
          ...prev.notifications,
        ],
        auditLogs: appendAudit(
          prev,
          actorName,
          `Ghi nhận kết quả & đánh giá cho ${payload.memberName}`,
          'Training',
          `${payload.className} (${payload.date}) — ${payload.progressStatus} (${payload.rating}/5★)`
        ),
      };
    });
  };

  const sendCoachMessage = (payload, actorName) => {
    const newMsg = {
      ...payload,
      id: Date.now(),
      createdAt: nowStr(),
    };
    setState((prev) => ({
      ...prev,
      coachMessages: [newMsg, ...prev.coachMessages],
      notifications: [
        {
          id: Date.now() + 4,
          title:
            payload.category === 'Homework'
              ? `Bài tập về nhà mới: ${payload.title}`
              : `Thông báo từ HLV: ${payload.title}`,
          content: `${payload.content}${payload.dueDate ? ` (Hạn: ${payload.dueDate})` : ''}`,
          time: 'Vừa xong',
          read: false,
          type: 'coach',
        },
        ...prev.notifications,
      ],
      auditLogs: appendAudit(
        prev,
        actorName,
        `Gửi ${payload.category === 'Homework' ? 'bài tập về nhà' : 'thông báo'} cho ${payload.targetName}`,
        'Training',
        payload.title
      ),
    }));
  };

  const markNotificationRead = (notificationId) => {
    if (!ENV.USE_MOCK) {
      reportsApi.markNotificationRead(notificationId).catch(() => {});
    }
    setState((prev) => ({
      ...prev,
      notifications: (prev.notifications || []).map((n) =>
        n.id === notificationId ? { ...n, read: true } : n
      ),
    }));
  };

  const markAllNotificationsRead = () => {
    if (!ENV.USE_MOCK) {
      reportsApi.markAllNotificationsRead().catch(() => {});
    }
    setState((prev) => ({
      ...prev,
      notifications: (prev.notifications || []).map((n) => ({ ...n, read: true })),
    }));
  };

  const syncRolePermissionsToApi = async (nextPermissions) => {
    if (ENV.USE_MOCK) return;
    try {
      await Promise.all(
        Object.entries(nextPermissions).map(([feRole, perms]) =>
          reportsApi.updateRolePermissions(mapFeRoleToBackend(feRole), perms)
        )
      );
    } catch (err) {
      notify.error(err.message || 'Không thể lưu phân quyền lên máy chủ.');
    }
  };

  const resetMockStore = () => {
    localStorage.removeItem(STORE_KEY);
    setState(getInitialState());
  };

  return (
    <DataContext.Provider
      value={{
        ...getDefaultSeed(),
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
        saveClass,
        deleteClass,
        bookClass,
        cancelBooking,
        createTransaction,
        confirmTransactionPaid,
        saveWorkoutPlan,
        deleteWorkoutPlan,
        saveAttendanceSession,
        saveTrainingResult,
        sendCoachMessage,
        markNotificationRead,
        markAllNotificationsRead,
        apiLoading,
        refreshFromApi,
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
