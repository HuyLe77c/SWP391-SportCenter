import dayjs from 'dayjs';

export function buildSchedule(startDate, weeks, days, startTime, endTime) {
  if (!startDate || !Number.isInteger(weeks) || weeks < 1 || !days?.length ||
      !startTime || !endTime || startTime >= endTime) return null;

  const first = dayjs(startDate).startOf('day');
  const end = first.add(weeks * 7, 'day');
  if (!first.isValid() || !end.isValid() || end.year() > 9999) return null;

  // Calculate just one week for the preview, even when the course spans many weeks.
  const pattern = [];
  for (let offset = 0; offset < 7; offset++) {
    const date = first.add(offset, 'day');
    const day = date.day() === 0 ? 'CN' : String(date.day() + 1);
    if (days.includes(day)) pattern.push({ date, day });
  }
  if (!pattern.length) return null;

  return {
    length: weeks * pattern.length,
    includesDate(sessionDate) {
      const date = dayjs(sessionDate.split('/').reverse().join('-'));
      return !date.isBefore(first) && date.isBefore(end) &&
        pattern.some((item) => item.date.day() === date.day());
    },
    sessionAt(index) {
      const item = pattern[index % pattern.length];
      const date = item.date.add(Math.floor(index / pattern.length), 'week');
      const isoDate = date.format('YYYY-MM-DD');
      return {
        dayOfWeek: item.day === 'CN' ? item.day : 'Thứ ' + item.day,
        sessionDate: date.format('DD/MM/YYYY'),
        startAt: new Date(isoDate + 'T' + startTime + ':00+07:00').toISOString(),
        endAt: new Date(isoDate + 'T' + endTime + ':00+07:00').toISOString(),
      };
    },
  };
}
