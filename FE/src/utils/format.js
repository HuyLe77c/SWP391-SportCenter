import dayjs from 'dayjs';

export const formatVND = (amount) =>
  new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' }).format(Number(amount || 0));

export const formatMembershipTime = (value) =>
  value ? dayjs(value).format('HH:mm DD/MM/YYYY') : '—';

export const formatDate = (dateStr) => {
  if (!dateStr) return '—';
  return dayjs(dateStr).isValid() ? dayjs(dateStr).format('DD/MM/YYYY') : dateStr;
};

function csvCell(value) {
  let text = String(value ?? '');
  // Preserve numeric amounts while keeping spreadsheet formulas in text fields inert.
  if (typeof value === 'string' && /^\s*[=+@-]/.test(text)) text = "'" + text;
  return /[",\r\n]/.test(text) ? '"' + text.replaceAll('"', '""') + '"' : text;
}

export function buildCsv(headers, rows) {
  return '\uFEFF' + [headers, ...rows].map((row) => row.map(csvCell).join(',')).join('\r\n') + '\r\n';
}

export const exportToCsv = (filename, headers, rows) => {
  const blob = new Blob([buildCsv(headers, rows)], { type: 'text/csv;charset=utf-8;' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.setAttribute('download', filename);
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  URL.revokeObjectURL(url);
};
