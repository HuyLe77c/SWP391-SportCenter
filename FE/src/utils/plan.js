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

export function keepsContract(status) {
  return ['Active', 'Suspended', 'Scheduled'].includes(status);
}

export function membershipTime(value) {
  return value && dayjs(value).isValid()
    ? dayjs.utc(value).utcOffset(420).format('HH:mm DD/MM/YYYY') : '—';
}

// Viewing a contract, buying again and extending an active term have different anchors.
export function expiryPreview(plan, record, action = 'purchase', now = new Date()) {
  if (action === 'profile' && keepsContract(record?.membershipStatus)) {
    return membershipTime(record.membershipExpiry);
  }
  if (!plan) return 'Tự động tính khi chọn gói';
  const extend = action === 'renew' && record?.status === 'Active' &&
    record.planId === plan.id && Date.parse(record.endAt) > Number(now);
  return membershipTime(addPlanTerm(extend ? record.endAt : now, plan));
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
  if (cap >= 99 && plan?.raw?.benefits?.some(b => b.type.toLowerCase() === 'groupclass' && b.weeklyLimit === cap && !b.isUnlimited) && !total) {
    return 'Tối đa ' + cap + ' lớp/tuần';
  }
  if (total) return total + ', tối đa ' + cap + ' buổi/tuần';
  if (cap === 0) {
    if (plan?.raw?.benefits && !plan.raw.benefits.some(b => b.type.toLowerCase() === 'gymaccess')) {
      return 'Không có quyền đăng ký lớp';
    }
    return 'Chỉ tập gym, không đăng ký lớp';
  }
  return cap >= 99 ? 'Không giới hạn lớp' : `Tối đa ${cap} buổi/tuần`;
}

export function classRights(benefits) {
  const group = benefits?.find(b => b.type?.toLowerCase() === 'groupclass');
  const unlimited = Boolean(group?.isUnlimited);
  const total = unlimited ? null : group?.value ?? null;
  const weekly = unlimited ? null : group?.weeklyLimit ?? null;
  const permitted = unlimited || (total == null ? weekly > 0 : total > 0);
  return {
    maxClassesPerWeek: !permitted ? 0 : unlimited ? 99 : weekly,
    totalClasses: permitted ? total : null,
    unlimited,
  };
}

export function purchasedClassLabel(record, plan) {
  if (!Array.isArray(record?.benefits)) return classLabel(plan?.maxClassesPerWeek, plan);
  const rights = classRights(record.benefits);
  return classLabel(rights.maxClassesPerWeek, { ...rights, raw: record });
}

function weekOf(instant) {
  const local = dayjs.utc(instant).utcOffset(420);
  return local.subtract((local.day() + 6) % 7, 'day').format('YYYY-MM-DD');
}

// Match the server's Monday–Sunday rule, using the purchased membership only.
export function plannerAllowance(record, bookings) {
  const group = record?.benefits?.find(b => b.type?.toLowerCase() === 'groupclass');
  const used = bookings.filter(b => b.membershipId === record?.membershipId &&
    b.status === 'Confirmed' && b.sessionStatus !== 'Cancelled');
  const weeks = new Map();
  for (const { startAt } of used) {
    if (!startAt) continue;
    const key = weekOf(startAt);
    weeks.set(key, (weeks.get(key) ?? 0) + 1);
  }
  let count = used.length;
  return {
    allows(start) {
      if (!record || !Array.isArray(record.benefits)) return true;
      if (!group || record.status !== 'Active') return false;
      if (start && (Date.parse(start) < Date.parse(record.startAt) || Date.parse(start) >= Date.parse(record.endAt))) return false;
      if (group.isUnlimited) return true;
      if (group.value == null && !group.weeklyLimit) return false;
      if (group.value != null && count >= group.value) return false;
      return !group.weeklyLimit || Boolean(start && (weeks.get(weekOf(start)) ?? 0) < group.weeklyLimit);
    },
    reserve(start) {
      count++;
      if (start) {
        const key = weekOf(start);
        weeks.set(key, (weeks.get(key) ?? 0) + 1);
      }
    },
  };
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
    const previous = existing?.raw?.benefits?.find(b => b.type.toLowerCase() === 'groupclass');
    const total = !previous?.isUnlimited && previous?.value > 0 ? previous.value : null;
    const weeklyLimit = cap === 99 ? null : cap;
    const unlimited = weeklyLimit == null && total == null;
    benefits.push({
      ...previous,
      type: 'GroupClass',
      isUnlimited: unlimited,
      value: total,
      weeklyLimit,
      unit: total ? previous.unit : null,
      description: classLabel(unlimited ? 99 : weeklyLimit, { totalClasses: total }),
    });
  }
  return { ...fields, benefits };
}
