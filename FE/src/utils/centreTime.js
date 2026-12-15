const formatter = new Intl.DateTimeFormat('sv-SE', {
  timeZone: 'Asia/Ho_Chi_Minh', year: 'numeric', month: '2-digit', day: '2-digit',
  hour: '2-digit', minute: '2-digit', hourCycle: 'h23',
});

export function centreTime(value) {
  if (!value) return '';
  const instant = new Date(value);
  return Number.isFinite(instant.getTime()) ? formatter.format(instant) : '';
}
