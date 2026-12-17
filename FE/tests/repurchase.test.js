import { test } from 'node:test';
import assert from 'node:assert/strict';
import { expiryPreview, keepsContract, planTerms, purchasedClassLabel, plannerAllowance } from '../src/utils/plan.js';

const month = { id: 'A', durationUnit: 'Month', durationValue: 1 };
const year = { id: 'B', durationUnit: 'Year', durationValue: 1 };
const now = new Date('2026-12-17T00:42:00Z');
const old = { membershipExpiry: '2026-11-17T00:42:00Z', membershipPlanId: 'A' };
const preview = (status, plan) => expiryPreview(plan, { ...old, membershipStatus: status }, 'profile', now);

for (const status of ['None', 'Expired', 'Cancelled']) {
  test(status + ' profile uses a fresh term for A, B, A and clears the preview', () => {
    assert.equal(keepsContract(status), false);
    const record = status === 'None' ? null : { ...old, membershipStatus: status };
    const dates = [month, year, month, null].map(p => expiryPreview(p, record, 'profile', now));
    assert.deepEqual(dates, ['07:42 17/01/2027','07:42 17/12/2027','07:42 17/01/2027','Tự động tính khi chọn gói']);
  });
}
for (const status of ['Active','Suspended','Scheduled']) {
  test(status + ' profile preserves the stored instant even if plan is unavailable', () => {
    assert.equal(keepsContract(status), true);
    assert.equal(preview(status, month), '07:42 17/11/2026');
    assert.equal(preview(status, null), '07:42 17/11/2026');
  });
}
test('renewal starts at the later applicable end, upgrade and repurchase start now', () => {
  const current = { planId: 'A', status: 'Active', endAt: '2027-01-31T01:00:00Z' };
  assert.equal(expiryPreview(month, current, 'renew', now), '08:00 28/02/2027');
  assert.equal(expiryPreview(year, current, 'upgrade', now), '07:42 17/12/2027');
  assert.equal(expiryPreview(month, { ...current, endAt: old.membershipExpiry }, 'renew', now), '07:42 17/01/2027');
  assert.equal(expiryPreview(month, { ...current, status:'Expired' }, 'renew', now), '07:42 17/01/2027');
});
for (const [date, plan, end] of [
  ['2024-02-29T01:00Z',year,'08:00 28/02/2025'],
  ['2026-01-31T16:59Z',month,'23:59 28/02/2026'],
  ['2026-01-31T17:00Z',month,'00:00 01/03/2026'],
  ['2026-12-31T17:00Z',month,'00:00 01/02/2027'],
]) test('preview in Vietnam at ' + date, () => {
  assert.equal(expiryPreview(plan, null, 'purchase', new Date(date)), end);
});

const group = fields => ({ type: 'GroupClass', ...fields });
for (const [benefits, label] of [
  [[group({value:4})], '4 buổi/kỳ'],
  [[group({weeklyLimit:1})], 'Tối đa 1 buổi/tuần'],
  [[group({value:10,weeklyLimit:2})], '10 buổi/kỳ, tối đa 2 buổi/tuần'],
  [[group({isUnlimited:true})], 'Không giới hạn lớp'],
  [[{type:'GymAccess',isUnlimited:true}], 'Chỉ tập gym, không đăng ký lớp'],
  [[], 'Không có quyền đăng ký lớp'],
]) test('purchased rights override changed catalogue: ' + label, () => {
  assert.equal(purchasedClassLabel({benefits},{maxClassesPerWeek:99}), label);
});
test('price, priority, name, duration and weekly edits preserve legacy totals and other benefits', () => {
  const original = group({value:10,unit:'sessions'});
  const pt = {type:'PersonalTraining',value:3};
  const existing = {maxClassesPerWeek:null,raw:{benefits:[original,pt]}};
  const edit = {term:'Year',name:'New',priority:3,price:95000,maxClassesPerWeek:null};
  assert.equal(planTerms(edit, existing).benefits, undefined);
  for (const cap of [2,99]) {
    const result = planTerms({...edit,maxClassesPerWeek:cap},existing);
    assert.deepEqual(result.benefits[0],pt);
    assert.equal(result.benefits[1].value,10);
    assert.equal(result.benefits[1].weeklyLimit,cap===99?null:cap);
    assert.equal(result.benefits[1].isUnlimited,false);
    assert.equal(original.weeklyLimit,undefined);
  }
});
test('planner accounts for existing and suggested sessions across Monday ICT and year end', () => {
  const record = {membershipId:'m',status:'Active',benefits:[group({value:2,weeklyLimit:1})]};
  const booking = {membershipId:'m',status:'Confirmed',startAt:'2026-12-31T12:00Z'};
  const limit = plannerAllowance(record,[booking,{...booking,status:'Cancelled'},{...booking,membershipId:'old'}]);
  assert.equal(limit.allows('2027-01-03T16:59Z'),false);
  assert.equal(limit.allows('2027-01-03T17:00Z'),true);
  limit.reserve('2027-01-03T17:00Z');
  assert.equal(limit.allows('2027-01-12T01:00Z'),false);
});
