import dayjs from 'dayjs';
import { allowsCourse, allowsSingle } from './registrationType.js';

// Match the course endpoint across all pages, including sessions outside the date filter.
export function summarizeCourses(sessions, bookedIds, now = Date.now()) {
  const courses = new Map();
  for (const session of sessions) {
    const { classId } = session;
    const start = session.raw?.startAt ?? session.startAt;
    if (!classId || !allowsCourse(session) || (session.classStatus && session.classStatus !== 'Published') ||
        (session.sessionStatus ?? session.status) === 'Cancelled' ||
        (start ? !(dayjs(start).valueOf() > now) : session.isPast || session.status === 'Closed')) continue;
    const summary = courses.get(classId) ?? { pending: 0, booked: 0 };
    if (bookedIds.has(session.sessionId ?? session.id)) summary.booked++;
    else summary.pending++;
    courses.set(classId, summary);
  }
  return courses;
}

const normalize = (value) => String(value ?? '').toLowerCase().normalize('NFD')
  .replace(/\p{M}/gu, '').replaceAll('đ', 'd').trim();

export function filterFrontDeskSchedule(classes, bookings, filters, now = Date.now()) {
  const { keyword, sport, coach, dates, sort, availability, hideBooked } = filters;
  const from = dates?.[0]?.startOf('day').valueOf();
  const to = dates?.[1]?.endOf('day').valueOf();
  const query = normalize(keyword);
  const bySession = new Map(classes.map((c) => [c.sessionId ?? c.id, c]));
  const bookedIds = new Set(bookings.map((b) => b.sessionId));

  function select(rows, isBooking) {
    const matches = [];
    for (const row of rows) {
      const c = isBooking ? bySession.get(row.sessionId) : row;
      if (sport != null && c?.sportId !== sport) continue;
      if (coach != null && c?.coachId !== coach) continue;
      const name = row.className || c?.name || '';
      if (query && ![name, c?.code, c?.coachName, c?.sportName, row.sportName,
        c?.roomName, row.location, row.bookingNumber].some((text) => normalize(text).includes(query))) continue;
      const start = row.startAt || c?.raw?.startAt;
      // Mock classes have a time of day but no dated session.
      const time = start && !/^\d{2}:\d{2}$/.test(start) ? dayjs(start).valueOf() : NaN;
      if ((from != null || to != null) && !Number.isFinite(time)) continue;
      if (time < from || time > to) continue;
      if (!isBooking) {
        if (hideBooked && bookedIds.has(c.sessionId ?? c.id)) continue;
        const status = c.sessionStatus ?? c.status;
        const full = status === 'Full' || c.enrolled >= c.capacity;
        const upcoming = !(time <= now) && !['Cancelled', 'Completed', 'InProgress', 'Closed'].includes(status);
        if (availability === 'open' && !(upcoming && status === 'Open' && !full &&
          allowsSingle(c) && (!c.classStatus || c.classStatus === 'Published'))) continue;
        if (availability === 'full' && !(upcoming && full)) continue;
        if (availability === 'course' && allowsSingle(c)) continue;
        if (availability === 'allowsCourse' && !(upcoming && allowsCourse(c))) continue;
      }
      matches.push({ row, name, time, clock: c?.startTime ?? '' });
    }
    return matches.sort((a, b) => {
      if (sort === 'name') {
        const order = a.name.localeCompare(b.name, 'vi', { numeric: true });
        if (order) return order;
      }
      if (Number.isFinite(a.time) !== Number.isFinite(b.time)) return Number.isFinite(a.time) ? -1 : 1;
      const delta = a.time - b.time || a.clock.localeCompare(b.clock);
      if (sort === 'desc') return -delta;
      if (sort === 'upcoming') {
        const pastA = a.time <= now;
        const pastB = b.time <= now;
        if (pastA !== pastB) return pastA ? 1 : -1;
        if (pastA) return -delta;
      }
      return delta;
    }).map(({ row }) => row);
  }

  return { classes: select(classes, false), bookings: select(bookings, true), bookedIds };
}
