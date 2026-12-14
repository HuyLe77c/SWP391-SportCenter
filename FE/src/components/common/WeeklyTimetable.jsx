import { useEffect, useMemo, useState } from 'react';
import dayjs from 'dayjs';
import { Avatar, Button, Descriptions, Modal, Progress, Spin, Tag } from 'antd';
import {
  Building2,
  CalendarDays,
  ChevronLeft,
  ChevronRight,
  Clock,
  Info,
  Mail,
  Moon,
  Phone,
  Sun,
  UserCheck,
  Users,
} from 'lucide-react';
import { useData } from '@/contexts/DataContext';
import { classesApi } from '@/api';
import { ENV } from '@/config/env';

const DAYS_COLUMNS = [
  { key: '2', label: 'Thứ 2', offset: 0 },
  { key: '3', label: 'Thứ 3', offset: 1 },
  { key: '4', label: 'Thứ 4', offset: 2 },
  { key: '5', label: 'Thứ 5', offset: 3 },
  { key: '6', label: 'Thứ 6', offset: 4 },
  { key: '7', label: 'Thứ 7', offset: 5 },
  { key: 'CN', label: 'Chủ Nhật', offset: 6 },
];

function getMondayOfWeek(baseDate = dayjs()) {
  const dow = baseDate.day(); // 0 = CN, 1 = Thứ 2, ..., 6 = Thứ 7
  const diffToMonday = dow === 0 ? -6 : 1 - dow;
  return baseDate.startOf('day').add(diffToMonday, 'day');
}

function calcDurationMinutes(startTime, endTime) {
  if (!startTime || !endTime) return null;
  const [sh, sm] = String(startTime).split(':').map(Number);
  const [eh, em] = String(endTime).split(':').map(Number);
  if ([sh, sm, eh, em].some((n) => Number.isNaN(n))) return null;
  const diff = eh * 60 + em - (sh * 60 + sm);
  return diff > 0 ? diff : null;
}

const SESSIONS = [
  {
    key: 'morning',
    label: 'Buổi Sáng',
    range: '05:30 – 12:00',
    icon: Sun,
    iconColor: 'text-amber-500',
    bgHint: 'bg-amber-50/40 dark:bg-amber-500/5',
    match: (startTime) => String(startTime || '00:00') < '12:00',
  },
  {
    key: 'afternoon',
    label: 'Chiều & Tối',
    range: '12:00 – 22:00',
    icon: Moon,
    iconColor: 'text-indigo-500 dark:text-sky-400',
    bgHint: 'bg-slate-50/60 dark:bg-[#0E1117]',
    match: (startTime) => String(startTime || '00:00') >= '12:00',
  },
];

const parseDays = (str) =>
  String(str || '')
    .replace(/Thứ\s*/gi, '')
    .split(',')
    .map((d) => d.trim())
    .filter(Boolean);

/**
 * Bảng Thời khóa biểu tuần chia 2 khung giờ: Buổi Sáng & Chiều/Tối,
 * kèm đầy đủ Ngày/Tháng/Năm (DD/MM/YYYY), điều hướng tuần và Modal Chi tiết buổi học khi bấm vào.
 * Dùng chung cho Member (/member/schedule), Coach (/coach/schedule) và Manager (/manager/classes).
 */
export default function WeeklyTimetable({
  classes = [],
  sports = [],
  onClassClick,
  onCoachClick,
  bookedIds,
  showEnrolledCount = false,
  showStudentsInDetail = false,
  renderDetailActions,
}) {
  const dataCtx = useData();
  const rooms = dataCtx?.rooms || [];
  const users = dataCtx?.users || [];
  const bookings = dataCtx?.bookings || [];

  const [weekOffset, setWeekOffset] = useState(0);
  const [detailEntry, setDetailEntry] = useState(null);
  const [liveDetailStudents, setLiveDetailStudents] = useState(null);
  const [loadingDetailStudents, setLoadingDetailStudents] = useState(false);

  const todayStr = dayjs().format('DD/MM/YYYY');

  const weekStart = useMemo(
    () => getMondayOfWeek(dayjs()).add(weekOffset * 7, 'day'),
    [weekOffset]
  );
  const weekEnd = useMemo(() => weekStart.add(6, 'day'), [weekStart]);

  const columnsWithDates = useMemo(
    () =>
      DAYS_COLUMNS.map((col) => {
        const dateObj = weekStart.add(col.offset, 'day');
        const fullDate = dateObj.format('DD/MM/YYYY');
        return {
          ...col,
          dateObj,
          fullDate,
          isToday: fullDate === todayStr,
        };
      }),
    [weekStart, todayStr]
  );

  const matrix = useMemo(() => {
    const result = {};
    SESSIONS.forEach((s) => {
      result[s.key] = {};
      columnsWithDates.forEach((d) => {
        result[s.key][d.key] = [];
      });
    });

    const sorted = [...classes].sort((a, b) =>
      String(a.startTime || '').localeCompare(String(b.startTime || ''))
    );

    sorted.forEach((cls) => {
      const sessionKey = SESSIONS[0].match(cls.startTime) ? 'morning' : 'afternoon';

      if (cls.sessionDate) {
        const matchedCol = columnsWithDates.find((c) => c.fullDate === cls.sessionDate);
        if (matchedCol && result[sessionKey][matchedCol.key]) {
          result[sessionKey][matchedCol.key].push(cls);
        }
        return;
      }

      parseDays(cls.dayOfWeek).forEach((dayKey) => {
        if (result[sessionKey][dayKey]) {
          result[sessionKey][dayKey].push(cls);
        }
      });
    });

    return result;
  }, [classes, columnsWithDates]);

  const countByDay = useMemo(() => {
    const counts = {};
    columnsWithDates.forEach((d) => {
      counts[d.key] =
        (matrix.morning[d.key]?.length || 0) + (matrix.afternoon[d.key]?.length || 0);
    });
    return counts;
  }, [matrix, columnsWithDates]);

  const totalClassesThisWeek = useMemo(
    () => Object.values(countByDay).reduce((sum, n) => sum + n, 0),
    [countByDay]
  );

  // Tìm tuần gần nhất có buổi học khi tuần hiện tại đang trống
  const nearestSessionWeek = useMemo(() => {
    if (totalClassesThisWeek > 0 || classes.length === 0) return null;
    const dated = classes
      .map((c) => {
        const rawStart = c.raw?.startAt;
        if (rawStart) {
          const d = dayjs(rawStart);
          if (d.isValid()) return d;
        }
        if (c.sessionDate) {
          const parts = String(c.sessionDate).split('/');
          if (parts.length === 3) {
            const d = dayjs(`${parts[2]}-${parts[1]}-${parts[0]}`);
            if (d.isValid()) return d;
          }
        }
        return null;
      })
      .filter(Boolean);
    if (dated.length === 0) return null;
    const todayStart = dayjs().startOf('day');
    const upcoming = dated.filter((d) => !d.isBefore(todayStart)).sort((a, b) => a.valueOf() - b.valueOf());
    const targetDate = upcoming[0] || dated.sort((a, b) => b.valueOf() - a.valueOf())[0];
    const currentMonday = getMondayOfWeek(dayjs());
    const targetMonday = getMondayOfWeek(targetDate);
    const offset = Math.round(targetMonday.diff(currentMonday, 'day') / 7);
    if (offset === weekOffset) return null;
    return { offset, label: targetDate.format('DD/MM/YYYY') };
  }, [totalClassesThisWeek, classes, weekOffset]);

  const weekStatusLabel =
    weekOffset === 0
      ? 'Tuần hiện tại'
      : weekOffset > 0
        ? `+${weekOffset} tuần sau`
        : `${Math.abs(weekOffset)} tuần trước`;

  const handleCardClick = (cls, day, session) => {
    setDetailEntry({ cls, day, session });
    if (onClassClick) {
      onClassClick(cls, day, session);
    }
  };

  const closeDetail = () => {
    setDetailEntry(null);
    setLiveDetailStudents(null);
    setLoadingDetailStudents(false);
  };

  const activeCls = detailEntry?.cls || null;
  const activeDay = detailEntry?.day || null;
  const activeSession = detailEntry?.session || null;

  // Khi Manager/Coach mở chi tiết buổi học ở Live mode, nạp danh sách booking thật của buổi đó
  useEffect(() => {
    if (
      ENV.USE_MOCK ||
      !activeCls?.sessionId ||
      !(showEnrolledCount || showStudentsInDetail)
    ) {
      setLiveDetailStudents(null);
      setLoadingDetailStudents(false);
      return undefined;
    }
    let cancelled = false;
    setLoadingDetailStudents(true);
    classesApi
      .getSessionBookings(activeCls.sessionId)
      .then((rows) => {
        if (cancelled) return;
        const confirmed = (Array.isArray(rows) ? rows : []).filter((b) => b.status === 'Confirmed');
        setLiveDetailStudents(confirmed);
      })
      .catch(() => {
        if (!cancelled) setLiveDetailStudents(null);
      })
      .finally(() => {
        if (!cancelled) setLoadingDetailStudents(false);
      });
    return () => {
      cancelled = true;
    };
  }, [activeCls?.sessionId, showEnrolledCount, showStudentsInDetail]);

  const activeSport = useMemo(() => {
    if (!activeCls) return null;
    return (
      sports.find((s) => s.id === activeCls.sportId) ||
      sports.find((s) => s.name === activeCls.sportName) ||
      null
    );
  }, [activeCls, sports]);

  const activeRoom = useMemo(() => {
    if (!activeCls) return null;
    return (
      rooms.find((r) => r.id === activeCls.roomId) ||
      rooms.find((r) => r.name === activeCls.roomName) ||
      null
    );
  }, [activeCls, rooms]);

  const activeCoach = useMemo(() => {
    if (!activeCls) return null;
    return (
      users.find(
        (u) =>
          (activeCls.coachId &&
            (u.id === activeCls.coachId ||
              u.coachId === activeCls.coachId ||
              u.employeeId === activeCls.coachId)) ||
          (activeCls.coachName && u.fullName === activeCls.coachName)
      ) || null
    );
  }, [activeCls, users]);

  const enrolledStudents = useMemo(() => {
    if (!activeCls || !(showEnrolledCount || showStudentsInDetail)) return [];
    if (!ENV.USE_MOCK && Array.isArray(liveDetailStudents)) {
      return liveDetailStudents.map((b) => {
        const matched = users.find((u) => u.id === b.memberId || u.memberId === b.memberId);
        const name = matched?.fullName || b.memberName || 'Học viên';
        return {
          id: b.bookingId || b.memberId,
          fullName: name,
          phone: matched?.phone || b.memberPhone || '',
          membershipPackage: matched?.membershipPackage || '',
          avatar:
            matched?.avatar ||
            name
              .trim()
              .split(/\s+/)
              .slice(-2)
              .map((w) => w[0]?.toUpperCase() || '')
              .join(''),
        };
      });
    }
    const memberIds = bookings
      .filter((b) => b.classId === activeCls.id && b.status === 'Confirmed')
      .map((b) => b.memberId);
    return users.filter((u) => memberIds.includes(u.id));
  }, [activeCls, bookings, users, liveDetailStudents, showEnrolledCount, showStudentsInDetail]);

  const durationMins = activeCls
    ? calcDurationMinutes(activeCls.startTime, activeCls.endTime)
    : null;
  const capacityNum = Number(activeCls?.capacity || 0);
  const enrolledNum = Number(activeCls?.enrolled || 0);
  const remainingSeats = Math.max(0, capacityNum - enrolledNum);
  const occupancyPct = capacityNum > 0 ? Math.min(100, Math.round((enrolledNum / capacityNum) * 100)) : 0;
  const isFull = activeCls?.status === 'Full' || (capacityNum > 0 && enrolledNum >= capacityNum);
  const isClosed = activeCls?.status === 'Closed' || activeCls?.raw?.status === 'Cancelled';

  return (
    <div className="space-y-3">
      {/* Thanh hiển thị khoảng Ngày/Tháng/Năm của tuần & điều hướng tuần */}
      <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] px-3.5 py-2.5 dark:border-[#242938] dark:bg-[#161A24]">
        <div className="flex flex-wrap items-center gap-2">
          <CalendarDays className="h-4 w-4 text-[#0F766E] dark:text-[#2DD4BF]" />
          <span className="text-xs font-semibold text-[#374151] dark:text-[#D1D5DB]">
            Tuần từ{' '}
            <strong className="font-mono text-[#111827] dark:text-white">
              {weekStart.format('DD/MM/YYYY')}
            </strong>{' '}
            đến{' '}
            <strong className="font-mono text-[#111827] dark:text-white">
              {weekEnd.format('DD/MM/YYYY')}
            </strong>
          </span>
          <span
            className={`rounded-md px-2 py-0.5 text-[11px] font-semibold ${
              weekOffset === 0
                ? 'bg-[#CCFBF1] text-[#0F766E] dark:bg-[#0F766E]/30 dark:text-[#2DD4BF]'
                : 'bg-[#E5E7EB]/70 text-[#4B5563] dark:bg-[#242938] dark:text-[#9CA3AF]'
            }`}
          >
            {weekStatusLabel}
          </span>
        </div>

        <div className="flex items-center gap-1.5">
          <button
            type="button"
            onClick={() => setWeekOffset((w) => w - 1)}
            className="inline-flex items-center gap-1 rounded-lg border border-[#E5E7EB] bg-white px-2.5 py-1 text-xs font-semibold text-[#374151] transition hover:border-[#9CA3AF] hover:text-[#111827] dark:border-[#242938] dark:bg-[#11141B] dark:text-[#D1D5DB] dark:hover:border-[#4B5563]"
          >
            <ChevronLeft className="h-3.5 w-3.5" />
            Tuần trước
          </button>
          <button
            type="button"
            disabled={weekOffset === 0}
            onClick={() => setWeekOffset(0)}
            className="rounded-lg border border-[#E5E7EB] bg-white px-2.5 py-1 text-xs font-semibold text-[#0F766E] transition hover:border-[#0F766E] disabled:cursor-default disabled:opacity-50 dark:border-[#242938] dark:bg-[#11141B] dark:text-[#2DD4BF]"
          >
            Hôm nay ({todayStr})
          </button>
          <button
            type="button"
            onClick={() => setWeekOffset((w) => w + 1)}
            className="inline-flex items-center gap-1 rounded-lg border border-[#E5E7EB] bg-white px-2.5 py-1 text-xs font-semibold text-[#374151] transition hover:border-[#9CA3AF] hover:text-[#111827] dark:border-[#242938] dark:bg-[#11141B] dark:text-[#D1D5DB] dark:hover:border-[#4B5563]"
          >
            Tuần sau
            <ChevronRight className="h-3.5 w-3.5" />
          </button>
        </div>
      </div>

      {totalClassesThisWeek === 0 && nearestSessionWeek && (
        <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-amber-200 bg-amber-50/80 px-3.5 py-2.5 text-xs text-amber-800 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200">
          <span>
            Tuần này chưa có buổi học nào được xếp lịch. Có buổi học gần nhất vào ngày{' '}
            <strong>{nearestSessionWeek.label}</strong>.
          </span>
          <Button
            size="small"
            type="primary"
            onClick={() => setWeekOffset(nearestSessionWeek.offset)}
          >
            Chuyển đến tuần có lịch
          </Button>
        </div>
      )}

      <div className="overflow-x-auto rounded-xl border border-[#E5E7EB] dark:border-[#242938]">
        <table className="w-full min-w-[960px] table-fixed border-collapse text-left">
          <thead>
            <tr className="border-b border-[#E5E7EB] bg-[#F9FAFB] dark:border-[#242938] dark:bg-[#161A24]">
              <th className="w-[128px] border-r border-[#E5E7EB] px-3 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#6B7280] dark:border-[#242938] dark:text-[#9CA3AF]">
                Ca tập
              </th>
              {columnsWithDates.map((day) => {
                const total = countByDay[day.key];
                return (
                  <th
                    key={day.key}
                    className={`border-r border-[#E5E7EB] px-2.5 py-2.5 last:border-r-0 dark:border-[#242938] ${
                      day.isToday
                        ? 'bg-[#F0FDFA] dark:bg-[#0F766E]/15'
                        : ''
                    }`}
                  >
                    <div className="flex items-center justify-between gap-1">
                      <span
                        className={`text-[11.5px] font-bold uppercase tracking-wide ${
                          day.isToday
                            ? 'text-[#0F766E] dark:text-[#2DD4BF]'
                            : 'text-[#374151] dark:text-[#E5E7EB]'
                        }`}
                      >
                        {day.label}
                      </span>
                      <span
                        className={`rounded-md px-1.5 py-0.5 text-[10.5px] font-semibold tabular-nums ${
                          total > 0
                            ? 'bg-[#CCFBF1] text-[#0F766E] dark:bg-[#0F766E]/30 dark:text-[#2DD4BF]'
                            : 'bg-[#F3F4F6] text-[#9CA3AF] dark:bg-[#1E2330] dark:text-[#6B7280]'
                        }`}
                      >
                        {total}
                      </span>
                    </div>
                    <div className="mt-1 flex items-center justify-between gap-1">
                      <span
                        className={`font-mono text-[11px] font-medium tabular-nums ${
                          day.isToday
                            ? 'font-bold text-[#0F766E] dark:text-[#5EEAD4]'
                            : 'text-[#6B7280] dark:text-[#9CA3AF]'
                        }`}
                      >
                        {day.fullDate}
                      </span>
                      {day.isToday && (
                        <span className="rounded bg-[#0F766E] px-1.5 py-0.5 text-[9.5px] font-bold uppercase tracking-tight text-white dark:bg-[#14B8A6] dark:text-[#080B12]">
                          Hôm nay
                        </span>
                      )}
                    </div>
                  </th>
                );
              })}
            </tr>
          </thead>

          <tbody>
            {SESSIONS.map((session, sIdx) => {
              const SessionIcon = session.icon;
              return (
                <tr
                  key={session.key}
                  className={
                    sIdx === 0
                      ? 'border-b border-[#E5E7EB] dark:border-[#242938]'
                      : ''
                  }
                >
                  {/* Cột tiêu đề Ca Sáng / Chiều & Tối */}
                  <td
                    className={`border-r border-[#E5E7EB] px-3 py-4 align-top dark:border-[#242938] ${session.bgHint}`}
                  >
                    <div className="flex items-center gap-1.5">
                      <SessionIcon className={`h-4 w-4 shrink-0 ${session.iconColor}`} />
                      <span className="text-[12.5px] font-bold text-[#111827] dark:text-[#F3F4F6]">
                        {session.label}
                      </span>
                    </div>
                    <p className="mt-1 font-mono text-[11px] text-[#6B7280] dark:text-[#9CA3AF]">
                      {session.range}
                    </p>
                  </td>

                  {/* 7 ô tương ứng Thứ 2 -> Chủ Nhật */}
                  {columnsWithDates.map((day) => {
                    const items = matrix[session.key][day.key] || [];
                    return (
                      <td
                        key={`${session.key}-${day.key}`}
                        className={`h-[132px] border-r border-[#E5E7EB] p-2 align-top last:border-r-0 dark:border-[#242938] ${
                          day.isToday
                            ? 'bg-[#F0FDFA]/50 dark:bg-[#0F766E]/[0.06]'
                            : 'bg-white/50 dark:bg-[#11141B]'
                        }`}
                      >
                        {items.length === 0 ? (
                          <div className="flex h-full min-h-[96px] items-center justify-center">
                            <span className="text-xs text-[#D1D5DB] dark:text-[#32394C]">—</span>
                          </div>
                        ) : (
                          <div className="space-y-2">
                            {items.map((cls) => {
                              const sport = sports.find((s) => s.id === cls.sportId);
                              const displayDate = cls.sessionDate || day.fullDate;
                              return (
                                <div
                                  key={`${session.key}-${day.key}-${cls.id}`}
                                  onClick={() => handleCardClick(cls, day, session)}
                                  onKeyDown={(e) => {
                                    if (e.key === 'Enter' || e.key === ' ') {
                                      e.preventDefault();
                                      handleCardClick(cls, day, session);
                                    }
                                  }}
                                  role="button"
                                  tabIndex={0}
                                  title="Bấm để xem đầy đủ chi tiết buổi học"
                                  className="min-w-0 cursor-pointer overflow-hidden rounded-lg border border-[#E5E7EB] border-l-[3.5px] bg-white p-2 shadow-[0_1px_2px_rgba(16,24,40,0.04)] transition hover:border-[#0F766E] hover:shadow-sm dark:border-[#242938] dark:bg-[#161A24] dark:hover:border-[#2DD4BF]"
                                  style={{ borderLeftColor: sport?.color || '#0F766E' }}
                                >
                                  <p className="truncate text-[12px] font-bold leading-snug text-[#111827] dark:text-[#F3F4F6]" title={cls.name}>
                                    {cls.name}
                                  </p>
                                  <p className="mt-1 font-mono text-[10.5px] font-medium text-[#6B7280] dark:text-[#9CA3AF]">
                                    {displayDate}
                                  </p>
                                  <p className="tabular-nums mt-0.5 flex items-center gap-1 text-[11px] font-semibold text-[#0F766E] dark:text-[#2DD4BF]">
                                    <Clock className="h-3 w-3 shrink-0" />
                                    <span className="truncate">{cls.startTime}–{cls.endTime}</span>
                                  </p>
                                  <p className="mt-0.5 truncate text-[11px] text-[#6B7280] dark:text-[#9CA3AF]" title={cls.roomName}>
                                    {cls.roomName}
                                  </p>
                                  {bookedIds && (
                                    <p className="text-xs font-medium">
                                      {bookedIds.includes(cls.id) ? 'Đã đặt' : 'Chưa đặt'}
                                    </p>
                                  )}
                                  {showEnrolledCount ? (
                                    <p className="tabular-nums mt-1 truncate text-[11px] font-semibold text-[#0369A1] dark:text-[#38BDF8]">
                                      {cls.enrolled}/{cls.capacity} học viên →
                                    </p>
                                  ) : onCoachClick ? (
                                    <button
                                      type="button"
                                      title={`HLV: ${cls.coachName}`}
                                      onClick={(e) => {
                                        e.stopPropagation();
                                        onCoachClick(cls);
                                      }}
                                      className="mt-1 block w-full max-w-full truncate text-left text-[11px] font-medium text-[#0369A1] hover:underline dark:text-[#38BDF8]"
                                    >
                                      HLV: {cls.coachName}
                                    </button>
                                  ) : (
                                    <p
                                      title={`HLV: ${cls.coachName}`}
                                      className="mt-1 truncate text-[11px] font-medium text-[#4B5563] dark:text-[#D1D5DB]"
                                    >
                                      HLV: {cls.coachName}
                                    </p>
                                  )}
                                </div>
                              );
                            })}
                          </div>
                        )}
                      </td>
                    );
                  })}
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>

      {/* Modal Chi tiết đầy đủ của buổi học khi bấm vào ô trên Thời khóa biểu */}
      <Modal
        open={Boolean(detailEntry)}
        onCancel={closeDetail}
        width={600}
        title={
          <div className="flex items-center gap-2">
            <Info className="h-5 w-5 text-[#0F766E] dark:text-[#2DD4BF]" />
            <span className="font-bold">Chi tiết buổi học</span>
          </div>
        }
        footer={
          <div className="flex flex-wrap items-center justify-end gap-2">
            {activeCls && renderDetailActions ? renderDetailActions(activeCls, closeDetail) : null}
            <Button onClick={closeDetail}>Đóng</Button>
          </div>
        }
      >
        {activeCls && activeDay && (
          <div className="space-y-4 pt-2">
            {/* Banner thông tin tên lớp & bộ môn */}
            <div
              className="rounded-xl border border-slate-200 border-l-4 bg-emerald-50/40 p-4 dark:border-[#242938]"
              style={{ borderLeftColor: activeSport?.color || '#0F766E' }}
            >
              <div className="flex flex-wrap items-start justify-between gap-2">
                <div>
                  <h3 className="text-lg font-extrabold text-slate-900">{activeCls.name}</h3>
                  <p className="mt-0.5 text-xs text-slate-600">
                    Mã lớp:{' '}
                    <span className="font-mono font-semibold">
                      #{activeCls.code || (String(activeCls.id || '').length <= 12 ? activeCls.id : String(activeCls.id).slice(0, 8).toUpperCase())}
                    </span>
                  </p>
                </div>
                <div className="flex flex-wrap items-center gap-1.5">
                  <Tag color="cyan" className="m-0 font-semibold">
                    {activeCls.sportName || activeSport?.name || 'Bộ môn'}
                  </Tag>
                  <Tag
                    color={isClosed ? 'default' : isFull ? 'red' : 'green'}
                    className="m-0 font-semibold"
                  >
                    {isClosed ? 'Đã đóng / Hủy' : isFull ? 'Đã đầy chỗ' : 'Đang mở lớp'}
                  </Tag>
                </div>
              </div>
              {(activeCls.raw?.notes || activeCls.notes || activeCls.description) && (
                <p className="mt-2 rounded-lg bg-white/80 px-3 py-2 text-xs text-slate-600">
                  <strong>Ghi chú buổi tập:</strong>{' '}
                  {activeCls.raw?.notes || activeCls.notes || activeCls.description}
                </p>
              )}
            </div>

            {/* Bảng thông số chi tiết đầy đủ của buổi học */}
            <Descriptions bordered size="small" column={1}>
              <Descriptions.Item label="Ngày diễn ra buổi học">
                <div className="flex flex-wrap items-center gap-2">
                  <strong className="text-slate-900">
                    {activeDay.label}, ngày {activeCls.sessionDate || activeDay.fullDate}
                  </strong>
                  {activeDay.isToday && (
                    <Tag color="teal" className="m-0 text-[11px] font-semibold">
                      Hôm nay
                    </Tag>
                  )}
                </div>
              </Descriptions.Item>

              <Descriptions.Item label="Ca & Khung giờ tập">
                <span className="font-semibold text-[#0F766E] dark:text-[#2DD4BF]">
                  {activeSession?.label ? `${activeSession.label} · ` : ''}
                  {activeCls.startTime} – {activeCls.endTime}
                </span>
                {durationMins && (
                  <span className="ml-2 text-xs text-slate-500">({durationMins} phút)</span>
                )}
              </Descriptions.Item>

              <Descriptions.Item label="Lịch học định kỳ tuần">
                <span>{activeCls.dayOfWeek || activeDay.label}</span>
              </Descriptions.Item>

              <Descriptions.Item label="Phòng tập / Khu vực">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="inline-flex items-center gap-1.5 font-semibold text-slate-800">
                    <Building2 className="h-3.5 w-3.5 text-amber-500" />
                    {activeCls.roomName || 'Phòng tập chính'}
                  </span>
                  {activeRoom?.capacity && (
                    <span className="text-xs text-slate-500">
                      (Sức chứa tối đa: {activeRoom.capacity} người)
                    </span>
                  )}
                  {activeRoom?.status === 'Maintenance' && (
                    <Tag color="orange" className="m-0 text-[11px]">
                      Đang bảo trì
                    </Tag>
                  )}
                </div>
              </Descriptions.Item>

              <Descriptions.Item label="Huấn luyện viên phụ trách">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex items-center gap-2.5">
                    <Avatar size={32} style={{ backgroundColor: '#0F766E' }}>
                      {activeCoach?.avatar ||
                        (activeCls.coachName || 'HLV')
                          .trim()
                          .split(/\s+/)
                          .slice(-2)
                          .map((w) => w[0]?.toUpperCase() || '')
                          .join('')}
                    </Avatar>
                    <div>
                      <p className="text-sm font-bold text-slate-900">
                        {activeCls.coachName || 'Chưa phân công'}
                      </p>
                      {activeCoach?.specialty && (
                        <p className="text-xs text-slate-500">
                          Chuyên môn: {activeCoach.specialty}
                        </p>
                      )}
                      {(activeCoach?.phone || activeCoach?.email) && (
                        <div className="mt-0.5 flex flex-wrap items-center gap-3 text-[11px] text-slate-500">
                          {activeCoach?.phone && (
                            <span className="inline-flex items-center gap-1">
                              <Phone className="h-3 w-3" /> {activeCoach.phone}
                            </span>
                          )}
                          {activeCoach?.email && (
                            <span className="inline-flex items-center gap-1">
                              <Mail className="h-3 w-3" /> {activeCoach.email}
                            </span>
                          )}
                        </div>
                      )}
                    </div>
                  </div>
                  {onCoachClick && activeCls.coachName && activeCls.coachName !== 'Chưa phân công' && (
                    <Button
                      size="small"
                      icon={<UserCheck className="h-3.5 w-3.5" />}
                      onClick={() => {
                        closeDetail();
                        onCoachClick(activeCls);
                      }}
                    >
                      Hồ sơ HLV
                    </Button>
                  )}
                </div>
              </Descriptions.Item>

              <Descriptions.Item label="Sĩ số & Chỗ trống">
                <div className="space-y-1.5">
                  <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                    <span className="inline-flex items-center gap-1.5 font-semibold text-slate-800">
                      <Users className="h-3.5 w-3.5 text-sky-600" />
                      Đã đăng ký: {enrolledNum} / {capacityNum} học viên
                    </span>
                    <span
                      className={`font-semibold ${
                        remainingSeats === 0 ? 'text-red-600' : 'text-emerald-600'
                      }`}
                    >
                      {remainingSeats === 0
                        ? 'Hết chỗ trống'
                        : `Còn ${remainingSeats} chỗ trống`}
                    </span>
                  </div>
                  <Progress
                    percent={occupancyPct}
                    size="small"
                    strokeColor={isFull ? '#dc2626' : '#0f766e'}
                  />
                </div>
              </Descriptions.Item>
            </Descriptions>

            {/* Danh sách học viên đã ghi danh (hiển thị cho Coach & Manager) */}
            {(showEnrolledCount || showStudentsInDetail) && (
              <div className="rounded-xl border border-slate-200 bg-slate-50 p-3.5">
                <p className="mb-2 flex items-center gap-1.5 text-xs font-bold text-slate-800">
                  <Users className="h-3.5 w-3.5 text-[#0F766E]" />
                  Học viên ghi danh trong hệ thống ({enrolledStudents.length})
                </p>
                {loadingDetailStudents ? (
                  <div className="flex items-center gap-2 py-2 text-xs text-slate-500">
                    <Spin size="small" /> Đang tải danh sách học viên ghi danh...
                  </div>
                ) : enrolledStudents.length === 0 ? (
                  <p className="text-xs text-slate-500">
                    Chưa có hồ sơ học viên ghi danh trực tiếp trong danh sách hiện tại.
                  </p>
                ) : (
                  <div className="max-h-40 space-y-1.5 overflow-y-auto pr-1">
                    {enrolledStudents.map((st) => (
                      <div
                        key={st.id}
                        className="flex items-center justify-between rounded-lg border border-slate-200/80 bg-white px-3 py-1.5 text-xs"
                      >
                        <div className="flex items-center gap-2">
                          <Avatar size={24} style={{ backgroundColor: '#0284c7' }}>
                            {st.avatar}
                          </Avatar>
                          <div>
                            <span className="font-semibold text-slate-900">{st.fullName}</span>
                            {st.phone && (
                              <span className="ml-2 text-slate-500">{st.phone}</span>
                            )}
                          </div>
                        </div>
                        {st.membershipPackage && (
                          <Tag color="blue" className="m-0 text-[10.5px]">
                            {st.membershipPackage}
                          </Tag>
                        )}
                      </div>
                    ))}
                  </div>
                )}
              </div>
            )}
          </div>
        )}
      </Modal>
    </div>
  );
}
