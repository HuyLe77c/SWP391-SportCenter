// Bookings point to sessions. A course may have multiple sessions with the same students.
export function buildResultRoster(sessions, bookings, students) {
  const bySession = new Map(sessions.map((s) => [s.sessionId ?? s.id, s]));
  const profiles = new Map(students.map((s) => [s.memberId ?? s.id, s]));
  const classes = new Map();
  const members = new Map();

  for (const booking of bookings) {
    if (booking.status !== 'Confirmed' || booking.memberId == null) continue;
    const session = bySession.get(booking.sessionId ?? booking.classId);
    if (!session || session.sessionStatus === 'Cancelled' || session.status === 'Cancelled') continue;

    const classId = session.classId ?? session.id;
    const memberId = booking.memberId;
    if (!classes.has(classId)) {
      classes.set(classId, { id: classId, name: session.name, code: session.code, members: new Set() });
    }
    classes.get(classId).members.add(memberId);
    if (!members.has(memberId)) {
      const fullName = profiles.get(memberId)?.fullName || booking.memberName || 'Học viên';
      members.set(memberId, { id: memberId, fullName });
    }
  }
  return { classes, members };
}

export function resultOptions(roster, memberId, classId) {
  const selectedClass = roster.classes.get(classId);
  const students = [...roster.members.values()].filter((s) =>
    classId == null || selectedClass?.members.has(s.id));
  const classes = [...roster.classes.values()].filter((c) =>
    memberId == null || c.members.has(memberId));
  return { students, classes };
}
