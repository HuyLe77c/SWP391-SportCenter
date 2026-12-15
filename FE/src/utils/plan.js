import dayjs from 'dayjs';
import utc from 'dayjs/plugin/utc.js';

dayjs.extend(utc);

export function validCash(value, price) {
  return Number.isFinite(value) && value >= 0 && value === price;
}

export function addPlanTerm(base, plan) {
  const unit = plan.durationUnit || (plan.term === 'Legacy' ? null : plan.term);
  // The API applies AddMonths/AddYears to the UTC activation instant.
  const dateOnly = typeof base === 'string' && /^\d{4}-\d{2}-\d{2}$/.test(base);
  const start = dateOnly ? dayjs(base) : dayjs.utc(base);
  const end = start.add(unit ? plan.durationValue ?? 1 : plan.durationDays, unit || 'day');
  return dateOnly ? end : end.utcOffset(420);
}

export const termOptions = [
  { value: 'Month', label: '1 tháng' },
  { value: 'Year', label: '1 năm' },
];

export function termLabel(plan) {
  const unit = { Month: 'tháng', Year: 'năm', Week: 'tuần', Day: 'ngày' }[plan.durationUnit];
  if (unit && plan.durationValue) return plan.durationValue + ' ' + unit;
  return termOptions.find((option) => option.value === plan.term)?.label ?? `${plan.durationDays} ngày`;
}

export function classLabel(cap, plan) {
  const total = plan?.totalClasses ? plan.totalClasses + ' buổi/kỳ' : '';
  if (cap == null) return total || 'Không có quyền đăng ký lớp';
  if (plan?.raw?.benefits?.some(b => b.type.toLowerCase() === 'groupclass' && b.weeklyLimit === cap && !b.isUnlimited) && !total) {
    return 'Tối đa ' + cap + ' lớp/tuần';
  }
  if (total) return total + ' · ' + cap + ' buổi/tuần';
  if (cap === 0) {
    if (plan?.raw?.benefits && !plan.raw.benefits.some(b => b.type.toLowerCase() === 'gymaccess')) {
      return 'Không có quyền đăng ký lớp';
    }
    return 'Chỉ tập gym, không đăng ký lớp';
  }
  return cap >= 99 ? 'Không giới hạn lớp' : `Tối đa ${cap} lớp/tuần`;
}

export function planTerms(payload, existing) {
  const term = payload.term;
  const cap = payload.maxClassesPerWeek == null ? null : Number(payload.maxClassesPerWeek);
  const fields = { priority: payload.priority };
  if (term !== 'Legacy') {
    fields.durationUnit = term;
    fields.durationValue = 1;
  }
  // A tier-only edit must preserve the exact purchased quota on legacy plans.
  if (existing && existing.maxClassesPerWeek === cap) return fields;
  if (cap == null) throw new Error('Thiếu hạn mức lớp học');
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
      value: null,
      weeklyLimit: unlimited ? null : cap,
      unit: null,
      description: classLabel(cap),
    });
  }
  return { ...fields, benefits };
}
