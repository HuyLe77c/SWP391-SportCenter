import test from 'node:test';
import assert from 'node:assert/strict';
import { buildResultRoster, resultOptions } from '../src/utils/resultRoster.js';

const sessions = [
  { sessionId: 's1', classId: 'a', name: 'Yoga' },
  { sessionId: 's2', classId: 'a', name: 'Yoga' },
  { sessionId: 's3', classId: 'b', name: 'Yoga' },
  { sessionId: 's4', classId: 'c', sessionStatus: 'Cancelled' },
];
const booking = (sessionId, memberId, status = 'Confirmed') => ({ sessionId, memberId, status });
const roster = buildResultRoster(sessions, [
  booking('s1', 1), booking('s2', 1), booking('s2', 2), booking('s3', 2),
  booking('s3', 1, 'Cancelled'), booking('s4', 3), booking('otherCoach', 4),
], [{ id: 1, fullName: 'An' }, { id: 2, fullName: 'Minh' }, { id: 5, fullName: 'Lan' }]);

test('student first: confirmed courses are unique across sessions and keyed by ID', () => {
  assert.deepEqual(resultOptions(roster, 1).classes.map(c => c.id), ['a']);
  assert.deepEqual(resultOptions(roster, 2).classes.map(c => c.id), ['a', 'b']);
});

test('class first: only its confirmed members appear, including other sessions', () => {
  assert.deepEqual(resultOptions(roster, null, 'a').students.map(s => s.id), [1, 2]);
  assert.deepEqual(resultOptions(roster, null, 'b').students.map(s => s.id), [2]);
  assert.equal(roster.classes.get('b').members.has(1), false);
});

test('clearing choices restores the eligible roster, excluding cancelled or unrelated bookings', () => {
  const { students, classes } = resultOptions(roster);
  assert.deepEqual(students.map(s => s.fullName), ['An', 'Minh']);
  assert.deepEqual(classes.map(c => c.id), ['a', 'b']);
  assert.deepEqual(resultOptions(roster, 3, 'missing'), { students: [], classes: [] });
});

test('supports single-session mock data and member names returned in bookings', () => {
  const single = buildResultRoster([{ id: 101, name: 'Boxing' }],
    [{ classId: 101, memberId: 7, memberName: 'An', status: 'Confirmed' }], []);
  assert.equal(resultOptions(single, 7, 101).students[0].fullName, 'An');
});
