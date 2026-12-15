export const termOptions = [
  { value: 'Month', label: '1 tháng' },
  { value: 'Year', label: '1 năm' },
];

export function termLabel(plan) {
  return termOptions.find((option) => option.value === plan.term)?.label ?? `${plan.durationDays} ngày`;
}

export function classLabel(cap) {
  if (cap === 0) return 'Chỉ tập gym, không đăng ký lớp';
  return cap >= 99 ? 'Không giới hạn lớp' : `Tối đa ${cap} lớp/tuần`;
}

export function planTerms(payload, existing) {
  const term = payload.term;
  const durationDays = term === 'Year' ? 365 : term === 'Month' ? 30 : existing.durationDays;
  const cap = Number(payload.maxClassesPerWeek);
  const fields = { priority: payload.priority };
  if (term !== 'Legacy') {
    fields.durationUnit = term;
    fields.durationValue = 1;
  }
  // A tier-only edit must preserve the exact purchased quota on legacy plans.
  if (existing && existing.term === term && existing.maxClassesPerWeek === cap) return fields;
  const benefits = (existing?.raw?.benefits ?? []).filter((b) => b.type.toLowerCase() !== 'groupclass');
  if (cap === 0) {
    if (!benefits.some((b) => b.type.toLowerCase() === 'gymaccess')) {
      benefits.push({ type: 'GymAccess', isUnlimited: true });
    }
  } else {
    const unlimited = cap >= 99;
    benefits.push({
      type: 'GroupClass',
      isUnlimited: unlimited,
      value: unlimited ? null : cap * Math.max(1, Math.round(durationDays / 7)),
      unit: unlimited ? null : 'sessions',
      description: classLabel(cap),
    });
  }
  return { ...fields, benefits };
}
