import test from 'node:test';
import assert from 'node:assert/strict';
import dayjs from 'dayjs';
import { filterFrontDeskSchedule } from '../src/utils/frontDeskSchedule.js';

const now = new Date('2026-12-15T10:00').getTime();
const session = (id, startAt, extra = {}) => ({
  sessionId: id, raw: { startAt }, name: 'Boxing', sportId: 1, coachId: 'A',
  coachName: 'Đỗ Anh', sessionStatus: 'Open', capacity: 8, enrolled: 2, ...extra,
});
const sessions = [
  session(1, '2026-12-14T12:00'),
  session(2, '2026-12-16T23:59', { name: 'Yoga', sportId: 2, coachId: 'B', coachName: 'Lan', enrolled: 8 }),
  session(3, '2026-12-15T11:00'),
  session(4, '2026-12-17T08:00', { registrationType: 'FullCourse' }),
  session(5, '2026-12-18T09:00', { sessionStatus: 'Cancelled' }),
];
const bookings = sessions.slice(0, 3).map((s) => ({
  sessionId: s.sessionId, bookingNumber: 'BK-' + s.sessionId, startAt: s.raw.startAt,
}));
const filter = (filters) => filterFrontDeskSchedule(sessions, bookings, filters, now);
const ids = (rows) => rows.map(r => r.sessionId);

test('both lists sort upcoming first without mutating source data', () => {
  const result = filter({ sort: 'upcoming' });
  assert.deepEqual(ids(result.bookings), [3, 2, 1]);
  assert.deepEqual(ids(filter({ sort: 'desc' }).classes), [5, 4, 2, 3, 1]);
  assert.deepEqual(ids(filter({ sort: 'name' }).bookings), [1, 3, 2]);
  assert.deepEqual(ids(bookings), [1, 2, 3]);
});

test('coach, sport, accent insensitive search and date range apply to both panels', () => {
  const dates = [dayjs('2026-12-15'), dayjs('2026-12-16')];
  const result = filter({ dates, keyword: 'do anh', coach: 'A', sport: 1 });
  assert.deepEqual(ids(result.classes), [3]);
  assert.deepEqual(ids(result.bookings), [3]);
  assert.deepEqual(ids(filter({ dates }).classes), [3, 2]);
  assert.deepEqual(ids(filter({ keyword: 'BK-2' }).bookings), [2]);
});

test('availability and hiding booked sessions leave cancellations accessible', () => {
  assert.deepEqual(ids(filter({ availability: 'open' }).classes), [3]);
  assert.deepEqual(ids(filter({ availability: 'course' }).classes), [4]);
  assert.deepEqual(ids(filter({ availability: 'full' }).classes), [2]);
  const result = filter({ hideBooked: true });
  assert.deepEqual(ids(result.classes), [4, 5]);
  assert.equal(result.bookings.length, 3);
  assert.equal(filter({ keyword: 'BK-2' }).bookedIds.size, 3);
});
