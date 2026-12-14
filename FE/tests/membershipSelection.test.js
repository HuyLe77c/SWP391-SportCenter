import assert from 'node:assert/strict';
import test from 'node:test';
import { canUpgrade, matchesPlan, membershipBlockReason, summarizeMemberships } from '../src/utils/membership.js';

const pro = { membershipId: 'm1', planId: 'pro', planName: 'Pro', status: 'Active' };
const vip = { membershipId: 'm2', planId: 'vip', planName: 'VIP', status: 'Scheduled' };

test('an upcoming plan never overrides the active plan regardless of response order', () => {
  for (const rows of [[pro, vip], [vip, pro]]) {
    const summary = summarizeMemberships(rows);
    assert.equal(summary.selected, pro);
    assert.equal(summary.scheduled, vip);
    assert.ok(membershipBlockReason(summary));
    assert.equal(matchesPlan(summary.selected, { id: 'vip', name: 'Pro' }), false);
  }
});

test('only the activated replacement supplies current benefits', () => {
  const previous = { ...pro, status: 'Cancelled' };
  const replacement = { ...vip, status: 'Active' };
  const summary = summarizeMemberships([previous, replacement]);
  assert.equal(summary.selected, replacement);
  assert.equal(summary.scheduled, null);
  assert.equal(membershipBlockReason(summary), '');
});

test('pending, suspended and ambiguous memberships block another payment', () => {
  for (const rows of [[vip], [{ ...pro, status: 'Suspended' }], [pro, { ...vip, status: 'Active' }]]) {
    assert.ok(membershipBlockReason(summarizeMemberships(rows)));
  }
  assert.equal(summarizeMemberships([vip]).selected, null);
  assert.ok(membershipBlockReason(summarizeMemberships([], 'Error')));
  assert.ok(membershipBlockReason(summarizeMemberships([], 'Loading')));
});

test('past memberships never become the source of a new purchase', () => {
  const summary = summarizeMemberships([{ ...pro, status: 'Expired' }, { ...vip, status: 'Cancelled' }]);
  assert.equal(summary.selected, null);
  assert.equal(membershipBlockReason(summary), '');
});

test('upgrades compare total price and require a different plan', () => {
  const current = { ...pro, priceAtPurchase: 10000 };
  const higher = { id: 'vip', price: 20000, durationDays: 365 };
  assert.ok(canUpgrade(current, higher));
  assert.equal(canUpgrade(current, { ...higher, price: 10000 }), false);
  assert.equal(canUpgrade(current, { ...higher, price: 9000 }), false);
  assert.equal(canUpgrade(current, { ...higher, id: 'pro' }), false);
  assert.equal(canUpgrade({ ...current, status: 'Suspended' }, higher), false);
});
