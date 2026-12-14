import test from 'node:test';
import assert from 'node:assert/strict';
import { buildSchedule } from '../src/utils/classSchedule.js';

test('midweek start includes each selected day twice across the new year', () => {
  const plan = buildSchedule('2026-12-30', 2, ['CN', '2', '4'], '06:00', '07:30');
  assert.equal(plan.length, 6);
  const dates = Array.from({ length: plan.length }, (_, i) => plan.sessionAt(i).sessionDate);
  assert.deepEqual(dates, [
    '30/12/2026', '03/01/2027', '04/01/2027',
    '06/01/2027', '10/01/2027', '11/01/2027',
  ]);
  assert.equal(plan.sessionAt(0).startAt, '2026-12-29T23:00:00.000Z');
  assert.equal(plan.sessionAt(0).endAt, '2026-12-30T00:30:00.000Z');
  assert.equal(plan.sessionAt(1).dayOfWeek, 'CN');
  assert.ok(dates.every((date) => plan.includesDate(date)));
  for (const date of ['28/12/2026', '31/12/2026', '13/01/2027']) {
    assert.equal(plan.includesDate(date), false);
  }
});

test('one week and long schedules end on the last selected day', () => {
  for (const weeks of [1, 4, 40]) {
    const plan = buildSchedule('2026-12-14', weeks, ['2', '4', '6', '6'], '18:00', '19:00');
    assert.equal(plan.length, 3 * weeks);
    const last = plan.sessionAt(plan.length - 1);
    assert.equal(last.dayOfWeek, 'Thứ 6');
    assert.equal(Date.parse(last.startAt) - Date.parse(plan.sessionAt(0).startAt),
      ((weeks - 1) * 7 + 4) * 86400000);
  }
});

test('invalid duration, empty days and reversed times cannot create sessions', () => {
  for (const weeks of [0, -1, 1.5, null, 1e10]) {
    assert.equal(buildSchedule('2026-12-14', weeks, ['2'], '18:00', '19:00'), null);
  }
  assert.equal(buildSchedule('2026-12-14', 1, [], '18:00', '19:00'), null);
  assert.equal(buildSchedule('2026-12-14', 1, ['2'], '19:00', '18:00'), null);
});
