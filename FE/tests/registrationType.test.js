import assert from 'node:assert/strict';
import test from 'node:test';
import { allowsCourse, allowsSingle, registrationOptions } from '../src/utils/registrationType.js';

test('manager choices match member booking options', () => {
  const options = registrationOptions.map(({ value: registrationType }) => [
    registrationType, allowsSingle({ registrationType }), allowsCourse({ registrationType }),
  ]);
  assert.deepEqual(options, [
    ['SingleSession', true, false],
    ['FullCourse', false, true],
    ['Both', true, true],
  ]);
});

test('legacy classes allow either booking method', () => {
  assert.ok(allowsSingle({}));
  assert.ok(allowsCourse({}));
});
