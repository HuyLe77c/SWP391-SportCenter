import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import * as plans from '../src/utils/plan.js';

test('saving a profile never submits a payment', () => {
  const source = readFileSync(new URL('../src/contexts/DataContext.jsx', import.meta.url), 'utf8');
  const save = source.slice(source.indexOf('const saveUser ='), source.indexOf('const toggleUserStatus ='));
  assert.ok(save.length > 100);
  assert.doesNotMatch(save, /purchaseMemberMembershipAtCounter|receivedAmount|saveMembershipAtCounter/);
});
test('weekly cap is explicit and not a synthetic term total', () => {
  const dto = plans.planTerms({term:'Month', priority:1, maxClassesPerWeek:1});
  const group = dto.benefits.find(b => b.type === 'GroupClass');
  assert.equal(group.weeklyLimit, 1);
  assert.equal(group.value, null);
});
test('calendar terms use the actual end of month', () => {
  for (const [date, unit, end] of [
    ['2026-01-31','Month','2026-02-28'], ['2026-02-28','Month','2026-03-28'],
    ['2024-02-29','Year','2025-02-28'], ['2026-04-30','Month','2026-05-30'],
    ['2026-12-31','Month','2027-01-31'], ['2026-12-15','Month','2027-01-15']
  ]) assert.equal(plans.addPlanTerm(date, {durationValue:1, durationUnit:unit}).format('YYYY-MM-DD'), end);
});

import { readAllPages } from '../src/utils/pagination.js';

for (const size of [0,1,49,50,51,99,100,101,112,129,200,201,1000]) {
  test('complete collection with ' + size + ' records', async () => {
    const items = Array.from({length:size}, (_,id) => ({id}));
    const result = await readAllPages(page => ({page, totalPages: Math.ceil(size/100),
      totalCount:size, items: items.slice((page-1)*100,page*100)}));
    assert.deepEqual(result, items);
    if (size) assert.equal(result.find(row => row.id === size-1).id, size-1);
  });
}
test('reject incomplete, duplicate or changing pages', async () => {
  for (const second of [null, {items:[]}, {items:[{id:1}]}, {totalCount:4}, {page:1}]) {
    await assert.rejects(readAllPages(page => {
      if (page === 2 && !second) throw Error('offline');
      return {page,totalPages:3,totalCount:3,items:[{id:page}],...(page===2?second:{})};
    }));
  }
});
test('cash must be entered and match the exact price', () => {
  for (const amount of [null,undefined,NaN,Infinity,0,-1,99,101,'100']) assert.equal(plans.validCash(amount,100),false);
  assert.ok(plans.validCash(0,0) && plans.validCash(100,100));
});
test('preserve legacy total and distinguish gym from weekly', () => {
  assert.equal(plans.planTerms({term:'Month',maxClassesPerWeek:null},{maxClassesPerWeek:null}).benefits,undefined);
  assert.equal(plans.classLabel(null,{totalClasses:8}),'8 buổi/kỳ');
  assert.equal(plans.planTerms({term:'Year',maxClassesPerWeek:0}).benefits[0].type,'GymAccess');
});

import { centreTime } from '../src/utils/centreTime.js';
test('audit and payment timestamps use the centre calendar day', () => {
  assert.equal(centreTime('2026-12-31T17:00:00Z'),'2027-01-01 00:00');
  assert.equal(centreTime('2026-12-31T16:59:00Z'),'2026-12-31 23:59');
});

test('renew at UTC month boundary then display in Viet Nam', () => {
  const end = plans.addPlanTerm('2026-01-31T18:00:00Z',{durationUnit:'Month',durationValue:1});
  assert.equal(end.format('YYYY-MM-DD HH:mm'),'2026-03-01 01:00');
  assert.equal(plans.classLabel(0,{raw:{benefits:[]}}),'Không có quyền đăng ký lớp');
});

test('finite weekly caps in API data remain finite and an absent benefit grants no class access', () => {
  assert.equal(plans.classLabel(99,{raw:{benefits:[{type:'GroupClass',weeklyLimit:99}]}}),'Tối đa 99 lớp/tuần');
  assert.equal(plans.classLabel(null,{}),'Không có quyền đăng ký lớp');
});
