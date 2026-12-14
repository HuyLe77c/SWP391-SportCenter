import test from 'node:test';
import assert from 'node:assert/strict';
import { buildSchedule } from '../src/utils/classSchedule.js';
import { groupManagerClasses, matchesManagerClass } from '../src/utils/managerClassGroups.js';

const plan = buildSchedule('2026-12-21', 10, ['2', '4', '6'], '18:00', '19:00');
const rows = Array.from({ length: plan.length }, (_, i) => ({
  id: i + 1, classId: 'course', name: 'Muay Thai', coachName: 'Tuấn', roomName: 'Phòng C',
  sportId: 'boxing', startTime: '18:00', endTime: '19:00', ...plan.sessionAt(i),
}));
const now = Date.parse('2026-12-20T00:00:00Z');

test('30 sessions over 10 weeks make one chronological group without changing the source', () => {
  const source = [...rows].reverse();
  const groups = groupManagerClasses(source, now);
  assert.equal(groups.length, 1);
  assert.deepEqual(groups[0].sessions, rows);
  assert.equal(source[0].id, 30);
  assert.equal(groups[0].days, 'Thứ 2, Thứ 4, Thứ 6');
  assert.equal(groups[0].dates, '21/12/2026 – 26/02/2027');
  assert.equal(groups[0].next.id, 1);
});

test('same name, different IDs and legacy rows stay separate', () => {
  const other = { ...rows[0], classId: 'other', id: 31 };
  const legacy = { ...rows[0], classId: null, id: 32 };
  assert.equal(groupManagerClasses([...rows, other, legacy], now).length, 3);
});

test('search covers every session, cancelled and past sessions are skipped for next', () => {
  const source = [...rows];
  source[1] = { ...source[1], sessionStatus: 'Cancelled' };
  source[3] = { ...source[3], coachName: 'Lan', roomName: 'Studio 2' };
  const [group] = groupManagerClasses(source, Date.parse('2026-12-22T00:00:00Z'));
  assert.equal(group.next.id, 3);
  assert.equal(group.cancelled, 1);
  assert.equal(group.sessions.length, 30);
  assert.ok(matchesManagerClass(group, 'ALL', 'lan'));
  assert.ok(matchesManagerClass(group, 'boxing', 'studio'));
  assert.equal(matchesManagerClass(group, 'yoga', ''), false);
  assert.equal(groupManagerClasses([source[1]], now)[0].next, undefined);
});
