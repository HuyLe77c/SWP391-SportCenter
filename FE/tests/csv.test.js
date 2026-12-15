import assert from 'node:assert/strict';
import test from 'node:test';
import { buildCsv } from '../src/utils/format.js';

test('CSV keeps Vietnamese, full dates, zero amounts and quoted details', () => {
  const csv = buildCsv(['Ngày', 'Hội viên', 'Nội dung', 'VND'], [
    ['2026-12-15', 'Đỗ An', 'Gói "VIP", năm', 0],
    ['2027-01-01', null, 'Hai\ndòng', 1250000],
  ]);
  assert.equal(csv, '\uFEFFNgày,Hội viên,Nội dung,VND\r\n' +
    '2026-12-15,Đỗ An,"Gói ""VIP"", năm",0\r\n' +
    '2027-01-01,,"Hai\ndòng",1250000\r\n');
});

test('CSV keeps user text literal and numeric values numeric', () => {
  assert.equal(buildCsv(['Mô tả', 'Số tiền'], [[' =1+1', -10]]),
    "\uFEFFMô tả,Số tiền\r\n' =1+1,-10\r\n");
});
