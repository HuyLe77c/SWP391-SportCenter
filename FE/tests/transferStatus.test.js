import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

const source = readFileSync(new URL('../src/components/payment/useTransferStatus.js', import.meta.url), 'utf8')
  .replace(/^import .*;\r?\n/gm, '').replace('export function', 'function');

function mount(responses) {
  let cleanup;
  let timer;
  let calls = 0;
  const modes = [];
  const updates = [];
  const records = [];
  const listeners = new Map();
  const surface = { addEventListener: (key, fn) => listeners.set(key, fn), removeEventListener: (key) => listeners.delete(key) };
  const context = vm.createContext({
    AbortController, ENV: { USE_MOCK: false },
    useRef: (current) => ({ current }), useState: () => ['', () => {}],
    useEffect: (effect) => { cleanup = effect(); },
    useData: () => ({ recordTransfer: (tx) => records.push(tx) }),
    mapPaymentDto: (dto) => ({ ...dto, status: dto.status === 'Succeeded' ? 'Paid' : dto.status }),
    paymentsApi: { getPaymentById: async (id, signal, waitForChange) => {
      modes.push(waitForChange);
      calls++;
      const response = responses.shift();
      if (response instanceof Error) throw response;
      return response;
    } },
    window: surface, document: { ...surface, hidden: false },
    setTimeout: (fn, delay) => { timer = { fn, delay }; return timer; },
    clearTimeout: () => { timer = undefined; },
  });
  vm.runInContext(`${source}\nuseTransferStatus('pay1', tx => updates.push(tx));`, Object.assign(context, { updates }));
  return { context, updates, records, listeners, modes, cleanup: () => cleanup(), get timer() { return timer; }, get calls() { return calls; } };
}
const flush = () => new Promise(setImmediate);
const pending = { paymentId: 'pay1', status: 'Pending' };

test('long polling reconnects immediately and stops after success', async () => {
  const hook = mount([pending, { ...pending, status: 'Succeeded' }]);
  await flush();
  assert.equal(hook.timer.delay, 0);
  await hook.timer.fn();
  assert.equal(hook.updates.at(-1).status, 'Paid');
  assert.equal(hook.records.length, 1);
  assert.equal(hook.timer, undefined);
  assert.deepEqual(hook.modes, [true, true]);
  hook.cleanup();
});

test('failed checks back off and recover to the fast interval', async () => {
  const hook = mount([new Error('offline'), pending]);
  await flush();
  assert.equal(hook.timer.delay, 2000);
  await hook.timer.fn();
  assert.equal(hook.timer.delay, 1000);
  assert.deepEqual(hook.modes, [true, false]);
  hook.cleanup();
});

test('returning to the page checks immediately and cleanup stops polling', async () => {
  const hook = mount([pending, pending]);
  await flush();
  await hook.listeners.get('focus')();
  assert.equal(hook.calls, 2);
  hook.cleanup();
  assert.equal(hook.timer, undefined);
  assert.equal(hook.listeners.size, 0);
});

test('focus events do not overlap an in-flight request or publish after cleanup', async () => {
  let resolve;
  const hook = mount([new Promise((done) => { resolve = done; })]);
  await hook.listeners.get('focus')();
  assert.equal(hook.calls, 1);
  hook.cleanup();
  resolve({ ...pending, status: 'Succeeded' });
  await flush();
  assert.equal(hook.records.length, 0);
  assert.equal(hook.updates.length, 0);
  assert.equal(hook.timer, undefined);
});

test('hidden pages pause checks and resume immediately on visibility change', async () => {
  const hook = mount([pending, pending]);
  await flush();
  hook.context.document.hidden = true;
  await hook.timer.fn();
  assert.equal(hook.calls, 1);
  hook.context.document.hidden = false;
  await hook.listeners.get('visibilitychange')();
  assert.equal(hook.calls, 2);
  hook.cleanup();
});
