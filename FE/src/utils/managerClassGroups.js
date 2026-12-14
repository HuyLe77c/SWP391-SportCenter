const weekdays = ['Thứ 2', 'Thứ 3', 'Thứ 4', 'Thứ 5', 'Thứ 6', 'Thứ 7', 'CN'];

export const isCancelled = (row) =>
  row.sessionStatus === 'Cancelled' || row.raw?.status === 'Cancelled';

function startOf(row) {
  return row.raw?.startAt || row.startAt ||
    (row.sessionDate ? row.sessionDate.split('/').reverse().join('-') + 'T' + row.startTime : '');
}

function summarize(values, plural) {
  const unique = new Set(values.filter(Boolean));
  return unique.size > 1 ? unique.size + ' ' + plural : [...unique][0] || '—';
}

export function groupManagerClasses(classes, now = Date.now()) {
  const groups = new Map();
  for (const row of classes) {
    const id = row.classId ?? row.id;
    if (!groups.has(id)) groups.set(id, []);
    groups.get(id).push(row);
  }

  return Array.from(groups, ([id, sessions]) => {
    sessions.sort((a, b) => Date.parse(startOf(a)) - Date.parse(startOf(b)));
    const active = sessions.filter((s) => !isCancelled(s));
    const visible = active.length ? active : sessions;
    const first = visible[0];
    const last = visible.at(-1);
    const next = active.find((s) => startOf(s) ? Date.parse(startOf(s)) >= now : !s.isPast);
    const days = new Set(visible.map((s) => s.dayOfWeek));
    const ordered = weekdays.filter((d) => days.has(d));
    const sortTs = Math.max(
      ...sessions.map((s) => Date.parse(s.raw?.createdAt || startOf(s)) || 0),
      0
    );
    return {
      id, sessions, next, sortTs,
      name: first.name, sportId: first.sportId, sportName: first.sportName,
      registrationType: first.registrationType,
      coachName: summarize(visible.map((s) => s.coachName), 'HLV'),
      roomName: summarize(visible.map((s) => s.roomName), 'phòng tập'),
      days: ordered.length === days.size ? ordered.join(', ') : [...days].join(', '),
      time: summarize(visible.map((s) => s.startTime + ' – ' + s.endTime), 'khung giờ'),
      dates: [...new Set([first.sessionDate, last.sessionDate])].filter(Boolean).join(' – '),
      cancelled: sessions.length - active.length,
    };
  }).sort((a, b) => b.sortTs - a.sortTs);
}

export function matchesManagerClass(group, sport, keyword) {
  if (sport !== 'ALL' && group.sportId !== sport) return false;
  const q = keyword.trim().toLowerCase();
  return !q || group.sessions.some((s) =>
    [s.name, s.coachName, s.roomName].some((value) => value?.toLowerCase().includes(q)));
}
