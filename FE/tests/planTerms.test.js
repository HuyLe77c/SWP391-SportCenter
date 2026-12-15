import test from 'node:test';
import assert from 'node:assert/strict';
import { planTerms } from '../src/utils/plan.js';
import { excludesGroupClasses } from '../src/utils/membership.js';

test('zero is gym only for either calendar term', () => {
  for (const term of ['Month', 'Year']) {
    const dto = planTerms({ term, priority: 2, maxClassesPerWeek: 0 });
    assert.deepEqual(dto, { priority: 2, durationUnit: term, durationValue: 1,
      benefits: [{ type: 'GymAccess', isUnlimited: true }] });
    assert.equal(excludesGroupClasses(dto), true);
    assert.equal(excludesGroupClasses(planTerms({ term, maxClassesPerWeek: 99 })), false);
    assert.equal(excludesGroupClasses(planTerms({ term, maxClassesPerWeek: 5 })), false);
  }
});

test('changing tier alone keeps legacy term and quotas intact', () => {
  const existing = { term: 'Legacy', durationDays: 80, maxClassesPerWeek: 3,
    raw: { benefits: [{ type: 'GroupClass', value: 31 }] } };
  assert.deepEqual(planTerms({ ...existing, priority: 4 }, existing), { priority: 4 });
  assert.ok(excludesGroupClasses(planTerms({ ...existing, maxClassesPerWeek: 0 }, existing)));
});
