import test from 'node:test';
import assert from 'node:assert/strict';
import { mergePayment, missingMembershipPayment } from '../src/utils/transfer.js';
import { membershipBlockReason, summarizeMemberships } from '../src/utils/membership.js';

const tx = { paymentId: 'pay1', memberId: 'member1', status: 'Paid',
  raw: { method: 'BankTransfer', paidAt: '2026-12-15T03:00:00Z' } };
const pending = { ...tx, status: 'Pending' };
const plan = { memberId: 'member1', paymentId: 'pay1', status: 'Active' };

test('first purchase: paid before a membership exists, including after reload', () => {
  const transfers = mergePayment([pending], tx);
  assert.equal(transfers.length, 1);
  const summary = summarizeMemberships([]);
  const unmatchedPayment = missingMembershipPayment(transfers, [], 'member1');
  assert.equal(unmatchedPayment, tx);
  assert.ok(membershipBlockReason({ ...summary, unmatchedPayment }));
  assert.equal(summary.selected, null);
  assert.equal(missingMembershipPayment(transfers, [plan], 'member1'), null);
  assert.equal(summarizeMemberships([plan]).selected, plan);
});

test('pending, cash and other members must not trigger transfer reconciliation', () => {
  assert.equal(missingMembershipPayment([pending], [], 'member1'), null);
  assert.equal(missingMembershipPayment([tx], [], 'member2'), null);
  assert.equal(missingMembershipPayment([{ ...tx, raw: { method: 'Cash' } }], [], 'member1'), null);
});

test('late pending responses cannot overwrite payment success', () => {
  assert.deepEqual(mergePayment([tx], pending), [tx]);
});

test('a renewal can be scheduled, and a historical payment cannot block a newer plan', () => {
  assert.equal(missingMembershipPayment([tx], [{ ...plan, status: 'Scheduled' }], 'member1'), null);
  assert.equal(missingMembershipPayment([tx], [{ ...plan, paymentId: 'later',
    createdAt: '2026-12-16T01:00:00Z' }], 'member1'), null);
});
