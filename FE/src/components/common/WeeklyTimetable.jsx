import { useMemo } from 'react';
import { Clock, Moon, Sun } from 'lucide-react';

const DAYS_COLUMNS = [
  { key: '2', label: 'Thứ 2' },
  { key: '3', label: 'Thứ 3' },
  { key: '4', label: 'Thứ 4' },
  { key: '5', label: 'Thứ 5' },
  { key: '6', label: 'Thứ 6' },
  { key: '7', label: 'Thứ 7' },
  { key: 'CN', label: 'Chủ Nhật' },
];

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
 * Bảng Thời khóa biểu tuần chia 2 khung giờ: Buổi Sáng & Chiều/Tối.
 * Dùng chung cho Member (/member/schedule), Coach (/coach/schedule) và Manager (/manager/classes).
 */
export default function WeeklyTimetable({
  classes = [],
  sports = [],
  onClassClick,
  onCoachClick,
  showEnrolledCount = false,
}) {
  const matrix = useMemo(() => {
    const result = {};
    SESSIONS.forEach((s) => {
      result[s.key] = {};
      DAYS_COLUMNS.forEach((d) => {
        result[s.key][d.key] = [];
      });
    });

    const sorted = [...classes].sort((a, b) =>
      String(a.startTime || '').localeCompare(String(b.startTime || ''))
    );

    sorted.forEach((cls) => {
      const sessionKey = SESSIONS[0].match(cls.startTime) ? 'morning' : 'afternoon';
      parseDays(cls.dayOfWeek).forEach((dayKey) => {
        if (result[sessionKey][dayKey]) {
          result[sessionKey][dayKey].push(cls);
        }
      });
    });

    return result;
  }, [classes]);

  const countByDay = useMemo(() => {
    const counts = {};
    DAYS_COLUMNS.forEach((d) => {
      counts[d.key] =
        (matrix.morning[d.key]?.length || 0) + (matrix.afternoon[d.key]?.length || 0);
    });
    return counts;
  }, [matrix]);

  return (
    <div className="overflow-x-auto rounded-xl border border-[#E5E7EB] dark:border-[#242938]">
      <table className="w-full min-w-[920px] table-fixed border-collapse text-left">
        <thead>
          <tr className="border-b border-[#E5E7EB] bg-[#F9FAFB] dark:border-[#242938] dark:bg-[#161A24]">
            <th className="w-[128px] border-r border-[#E5E7EB] px-3 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#6B7280] dark:border-[#242938] dark:text-[#9CA3AF]">
              Ca tập
            </th>
            {DAYS_COLUMNS.map((day) => {
              const total = countByDay[day.key];
              return (
                <th
                  key={day.key}
                  className="border-r border-[#E5E7EB] px-2.5 py-3 last:border-r-0 dark:border-[#242938]"
                >
                  <div className="flex items-center justify-between gap-1">
                    <span className="text-[11.5px] font-bold uppercase tracking-wide text-[#374151] dark:text-[#E5E7EB]">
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
                {DAYS_COLUMNS.map((day) => {
                  const items = matrix[session.key][day.key] || [];
                  return (
                    <td
                      key={`${session.key}-${day.key}`}
                      className="h-[132px] border-r border-[#E5E7EB] bg-white/50 p-2 align-top last:border-r-0 dark:border-[#242938] dark:bg-[#11141B]"
                    >
                      {items.length === 0 ? (
                        <div className="flex h-full min-h-[96px] items-center justify-center">
                          <span className="text-xs text-[#D1D5DB] dark:text-[#32394C]">—</span>
                        </div>
                      ) : (
                        <div className="space-y-2">
                          {items.map((cls) => {
                            const sport = sports.find((s) => s.id === cls.sportId);
                            const isClickableCard = Boolean(onClassClick);
                            return (
                              <div
                                key={`${session.key}-${day.key}-${cls.id}`}
                                onClick={isClickableCard ? () => onClassClick(cls) : undefined}
                                role={isClickableCard ? 'button' : undefined}
                                tabIndex={isClickableCard ? 0 : undefined}
                                className={`rounded-lg border border-[#E5E7EB] border-l-[3.5px] bg-white p-2 shadow-[0_1px_2px_rgba(16,24,40,0.04)] transition dark:border-[#242938] dark:bg-[#161A24] ${
                                  isClickableCard
                                    ? 'cursor-pointer hover:border-[#9CA3AF] hover:shadow-sm dark:hover:border-[#4B5563]'
                                    : ''
                                }`}
                                style={{ borderLeftColor: sport?.color || '#0F766E' }}
                              >
                                <p className="text-[12px] font-bold leading-snug text-[#111827] dark:text-[#F3F4F6]">
                                  {cls.name}
                                </p>
                                <p className="tabular-nums mt-1 flex items-center gap-1 text-[11px] font-semibold text-[#0F766E] dark:text-[#2DD4BF]">
                                  <Clock className="h-3 w-3 shrink-0" />
                                  {cls.startTime}–{cls.endTime}
                                </p>
                                <p className="mt-0.5 truncate text-[11px] text-[#6B7280] dark:text-[#9CA3AF]">
                                  {cls.roomName}
                                </p>
                                {showEnrolledCount ? (
                                  <p className="tabular-nums mt-1 text-[11px] font-semibold text-[#0369A1] dark:text-[#38BDF8]">
                                    {cls.enrolled}/{cls.capacity} học viên →
                                  </p>
                                ) : onCoachClick ? (
                                  <button
                                    type="button"
                                    onClick={(e) => {
                                      e.stopPropagation();
                                      onCoachClick(cls.coachId);
                                    }}
                                    className="mt-1 block truncate text-[11px] font-medium text-[#0369A1] hover:underline dark:text-[#38BDF8]"
                                  >
                                    HLV: {cls.coachName}
                                  </button>
                                ) : (
                                  <p className="mt-1 truncate text-[11px] font-medium text-[#4B5563] dark:text-[#D1D5DB]">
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
  );
}
