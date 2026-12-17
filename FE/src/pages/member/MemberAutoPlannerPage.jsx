import { excludesGroupClasses } from '@/utils/membership';
import { plannerAllowance, purchasedClassLabel } from '@/utils/plan';
import { useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Alert,
  Button,
  Card,
  Checkbox,
  Empty,
  Progress,
  Slider,
  Spin,
  Switch,
  Tag,
} from 'antd';
import dayjs from 'dayjs';
import ReactMarkdown from 'react-markdown';
import {
  ArrowRight,
  Bot,
  CalendarCheck,
  CalendarDays,
  CheckCircle2,
  Clock,
  Flame,
  HeartPulse,
  MapPin,
  RefreshCw,
  Sparkles,
  UserCheck,
  Wand2,
  XCircle,
} from 'lucide-react';
import { allowsSingle } from '@/utils/registrationType';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { aiApi } from '@/api';
import { ENV } from '@/config/env';
import { notify } from '@/utils/notify';

const PLANNER_GOALS = [
  {
    value: 'fat_loss',
    label: 'Giảm mỡ & Đốt calo',
    desc: 'Ưu tiên HIIT, Boxing, Cardio, Bơi lội, Zumba',
    keywords: ['hiit', 'boxing', 'cardio', 'zumba', 'bơi', 'swim', 'cycling', 'spin', 'crossfit', 'kick'],
    defaultMet: 8.0,
  },
  {
    value: 'muscle_gain',
    label: 'Tăng cơ & Sức mạnh',
    desc: 'Ưu tiên Gym, CrossFit, Strength, Functional',
    keywords: ['gym', 'strength', 'crossfit', 'tạ', 'fitness', 'body', 'power', 'functional', 'boxing'],
    defaultMet: 6.5,
  },
  {
    value: 'maintain',
    label: 'Cân bằng & Thể lực toàn diện',
    desc: 'Kết hợp hài hòa Cardio, Sức mạnh và Giãn cơ',
    keywords: ['gym', 'yoga', 'pilates', 'bơi', 'swim', 'cardio', 'fitness', 'zumba'],
    defaultMet: 6.0,
  },
  {
    value: 'flexibility',
    label: 'Dẻo dai, Phục hồi & Xả stress',
    desc: 'Ưu tiên Yoga, Pilates, Stretching, Bơi thư giãn',
    keywords: ['yoga', 'pilates', 'stretch', 'bơi', 'swim', 'core', 'wellness', 'dance'],
    defaultMet: 4.0,
  },
];

const TIME_SLOTS = [
  { key: 'early', label: 'Sáng sớm', range: '05:30–09:00', min: '05:00', max: '09:00' },
  { key: 'mid_morning', label: 'Giữa sáng', range: '09:00–12:00', min: '09:00', max: '12:00' },
  { key: 'afternoon', label: 'Buổi chiều', range: '12:00–17:00', min: '12:00', max: '17:00' },
  { key: 'evening', label: 'Buổi tối', range: '17:00–22:00', min: '17:00', max: '23:59' },
];

const WEEK_DAYS = [
  { key: '2', label: 'T2' },
  { key: '3', label: 'T3' },
  { key: '4', label: 'T4' },
  { key: '5', label: 'T5' },
  { key: '6', label: 'T6' },
  { key: '7', label: 'T7' },
  { key: 'CN', label: 'CN' },
];

function extractDayKey(cls) {
  const raw = String(cls?.dayOfWeek || '').replace(/Thứ\s*/gi, '').trim();
  const first = raw.split(',')[0]?.trim();
  if (['2', '3', '4', '5', '6', '7', 'CN'].includes(first)) return first;
  if (cls?.raw?.startAt) {
    const d = dayjs(cls.raw.startAt).day();
    return d === 0 ? 'CN' : String(d + 1);
  }
  return '2';
}

function dayOrder(dayKey) {
  const map = { '2': 1, '3': 2, '4': 3, '5': 4, '6': 5, '7': 6, CN: 7 };
  return map[dayKey] || 1;
}

function getTimeMinutes(hhmm) {
  const [h, m] = String(hhmm || '08:00').split(':').map(Number);
  if (Number.isNaN(h) || Number.isNaN(m)) return 480;
  return h * 60 + m;
}

function calcDurationMins(cls) {
  const diff = getTimeMinutes(cls.endTime) - getTimeMinutes(cls.startTime);
  return diff > 0 ? diff : 60;
}

function estimateCalories(cls, weightKg = 65, fallbackMet = 6.0) {
  const text = `${cls.name || ''} ${cls.sportName || ''}`.toLowerCase();
  let met = fallbackMet;
  if (/hiit|boxing|crossfit|kick/.test(text)) met = 9.0;
  else if (/bơi|swim|cycling|spin|cardio|zumba/.test(text)) met = 7.5;
  else if (/gym|strength|power|functional|tạ/.test(text)) met = 6.2;
  else if (/yoga|pilates|stretch/.test(text)) met = 3.8;
  const hours = calcDurationMins(cls) / 60;
  return Math.round(met * weightKg * hours);
}

function matchesTimeSlots(startTime, selectedSlots) {
  if (!selectedSlots || selectedSlots.length === 0) return true;
  const t = String(startTime || '08:00');
  return selectedSlots.some((key) => {
    const slot = TIME_SLOTS.find((s) => s.key === key);
    if (!slot) return false;
    return t >= slot.min && t < slot.max;
  });
}

function sessionsOverlap(a, b) {
  if (a.raw?.startAt && a.raw?.endAt && b.raw?.startAt && b.raw?.endAt) {
    const aStart = dayjs(a.raw.startAt).valueOf();
    const aEnd = dayjs(a.raw.endAt).valueOf();
    const bStart = dayjs(b.raw.startAt).valueOf();
    const bEnd = dayjs(b.raw.endAt).valueOf();
    return aStart < bEnd && bStart < aEnd;
  }
  const sameDate =
    a.sessionDate && b.sessionDate
      ? a.sessionDate === b.sessionDate
      : extractDayKey(a) === extractDayKey(b);
  if (!sameDate) return false;
  return getTimeMinutes(a.startTime) < getTimeMinutes(b.endTime) &&
    getTimeMinutes(b.startTime) < getTimeMinutes(a.endTime);
}

function sameCalendarDay(a, b) {
  if (a.sessionDate && b.sessionDate) return a.sessionDate === b.sessionDate;
  return extractDayKey(a) === extractDayKey(b);
}

export default function MemberAutoPlannerPage() {
  const { classes, packages, bookings, users, bookClass, getMemberMembership } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  // Tự động đọc mục tiêu & cân nặng từ trang Tính BMI / TDEE nếu hội viên đã lưu
  const savedBmiProfile = useMemo(() => {
    try {
      const key = `sporthub_bmi_profile_${user?.memberId || user?.id || 'guest'}`;
      const raw = localStorage.getItem(key);
      return raw ? JSON.parse(raw) : null;
    } catch {
      return null;
    }
  }, [user]);

  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const membership = getMemberMembership(currentMember);
  const gymOnly = excludesGroupClasses(membership.selected);
  const hasActivePackage = membership?.status === 'Active' || membership?.status === 'ExpiringSoon';
  const currentPkg = useMemo(() => {
    const rec = membership?.selected;
    if (!rec) return null;
    return (
      packages.find(
        (p) => p.id === rec.planId || p.name === rec.planName || p.name === rec.planNameAtPurchase
      ) || null
    );
  }, [membership, packages]);

  const [goal, setGoal] = useState(savedBmiProfile?.goal || 'fat_loss');
  const [sessionsPerWeek, setSessionsPerWeek] = useState(3);
  const [selectedSlots, setSelectedSlots] = useState(TIME_SLOTS.map((s) => s.key));
  const [selectedDays, setSelectedDays] = useState(WEEK_DAYS.map((d) => d.key));
  const [onePerDay, setOnePerDay] = useState(true);
  const [variationSeed, setVariationSeed] = useState(0);
  const [deselectedIds, setDeselectedIds] = useState(() => new Set());
  const [bookingInProgress, setBookingInProgress] = useState(false);
  const [bookingProgress, setBookingProgress] = useState({ current: 0, total: 0 });
  const [bookingSummary, setBookingSummary] = useState(null); // Array<{ cls, ok, message }>
  const [aiAdvice, setAiAdvice] = useState(null); // { answer, live, generatedAt }
  const [aiLoading, setAiLoading] = useState(false);

  const userWeightKg = Number(savedBmiProfile?.weightKg) || 65;
  const goalMeta = useMemo(
    () => PLANNER_GOALS.find((g) => g.value === goal) || PLANNER_GOALS[0],
    [goal]
  );

  // Các lớp hội viên đã đặt sẵn (để tránh trùng lịch)
  const existingBookedClasses = useMemo(() => {
    const uid = currentMember?.id;
    const mid = currentMember?.memberId;
    const bookedIds = new Set(
      (bookings || [])
        .filter(
          (b) =>
            ((uid && b.memberId === uid) || (mid && b.memberId === mid)) &&
            b.status === 'Confirmed' &&
            b.sessionStatus !== 'Cancelled'
        )
        .map((b) => b.classId)
    );
    return (classes || []).filter((c) => bookedIds.has(c.id));
  }, [bookings, classes, currentMember]);

  const bookedIdSet = useMemo(
    () => new Set(existingBookedClasses.map((c) => c.id)),
    [existingBookedClasses]
  );

  // Thuật toán xếp lịch thông minh trên dữ liệu lớp thật đang mở
  const planResult = useMemo(() => {
    const allOpen = (classes || []).filter(
      (c) => allowsSingle(c) && c.status === 'Open' && c.enrolled < c.capacity && !c.isPast && !bookedIdSet.has(c.id)
    );

    const eligible = allOpen.filter((cls) => {
      const dayKey = extractDayKey(cls);
      if (selectedDays.length > 0 && !selectedDays.includes(dayKey)) return false;
      if (!matchesTimeSlots(cls.startTime, selectedSlots)) return false;
      if (existingBookedClasses.some((booked) => sessionsOverlap(cls, booked))) return false;
      return true;
    });

    // Chấm điểm từng lớp ứng viên
    const scored = eligible.map((cls, idx) => {
      const text = `${cls.name || ''} ${cls.sportName || ''}`.toLowerCase();
      const matchedGoal = goalMeta.keywords.some((kw) => text.includes(kw));
      const freeRatio = cls.capacity > 0 ? (cls.capacity - cls.enrolled) / cls.capacity : 0;
      const kcal = estimateCalories(cls, userWeightKg, goalMeta.defaultMet);
      const durationMins = calcDurationMins(cls);
      const dayKey = extractDayKey(cls);

      let baseScore = 50;
      const reasons = [];
      if (matchedGoal) {
        baseScore += 35;
        reasons.push(`Khớp mục tiêu "${goalMeta.label}"`);
      } else {
        reasons.push('Bổ trợ thể lực toàn thân');
      }
      if (freeRatio >= 0.3) {
        baseScore += 10;
        reasons.push(`Còn ${cls.capacity - cls.enrolled} chỗ thoải mái`);
      }
      // Xoay nhẹ thứ tự giữa các ứng viên tương đương khi bấm "Đổi phương án khác"
      const jitter = variationSeed === 0 ? 0 : (((idx * 17 + variationSeed * 13) % 19) - 9);

      return {
        cls,
        dayKey,
        dayNum: dayOrder(dayKey),
        kcal,
        durationMins,
        matchedGoal,
        reasons,
        baseScore: baseScore + jitter,
      };
    });

    scored.sort((a, b) => b.baseScore - a.baseScore);

    // Chọn tham lam có tối ưu giãn cách ngày tập (tránh xếp dồn liên tiếp nếu còn lựa chọn khác) & đa dạng bộ môn
    const allowance = plannerAllowance(membership.selected, bookings);
    const picked = [];
    const pool = [...scored];

    while (picked.length < sessionsPerWeek && pool.length > 0) {
      let bestIdx = 0;
      let bestDynamicScore = -Infinity;

      for (let i = 0; i < pool.length; i += 1) {
        const cand = pool[i];
        if (!allowance.allows(cand.cls.raw?.startAt)) continue;
        // Chặn trùng giờ với các buổi đã chọn trong combo
        if (picked.some((p) => sessionsOverlap(cand.cls, p.cls))) continue;
        // Nếu bật "Mỗi ngày tối đa 1 buổi", chặn trùng ngày
        if (onePerDay && picked.some((p) => sameCalendarDay(cand.cls, p.cls))) continue;

        let dyn = cand.baseScore;
        // Thưởng điểm nếu cách các buổi đã chọn ít nhất 2 ngày (giãn cách phục hồi)
        const minGap = picked.reduce(
          (min, p) => Math.min(min, Math.abs(cand.dayNum - p.dayNum)),
          7
        );
        if (picked.length > 0) {
          if (minGap >= 2) dyn += 14;
          else if (minGap === 1) dyn -= 4;
        }
        // Thưởng nhẹ cho sự đa dạng bộ môn
        if (picked.length > 0 && !picked.some((p) => p.cls.sportId === cand.cls.sportId)) {
          dyn += 8;
        }

        if (dyn > bestDynamicScore) {
          bestDynamicScore = dyn;
          bestIdx = i;
        }
      }

      if (bestDynamicScore === -Infinity) break;
      allowance.reserve(pool[bestIdx].cls.raw?.startAt);
      picked.push(pool[bestIdx]);
      pool.splice(bestIdx, 1);
    }

    // Sắp xếp lại theo thứ tự ngày/giờ trong tuần để người dùng dễ đọc
    picked.sort((a, b) => {
      if (a.cls.raw?.startAt && b.cls.raw?.startAt) {
        return dayjs(a.cls.raw.startAt).valueOf() - dayjs(b.cls.raw.startAt).valueOf();
      }
      if (a.dayNum !== b.dayNum) return a.dayNum - b.dayNum;
      return getTimeMinutes(a.cls.startTime) - getTimeMinutes(b.cls.startTime);
    });

    return {
      picked,
      totalEligible: eligible.length,
      totalOpen: allOpen.length,
    };
  }, [
    classes,
    bookedIdSet,
    membership.selected,
    bookings,
    existingBookedClasses,
    selectedDays,
    selectedSlots,
    goalMeta,
    userWeightKg,
    variationSeed,
    sessionsPerWeek,
    onePerDay,
  ]);

  const selectedItems = useMemo(
    () => planResult.picked.filter((item) => !deselectedIds.has(item.cls.id)),
    [planResult.picked, deselectedIds]
  );

  const summaryStats = useMemo(() => {
    const totalKcal = selectedItems.reduce((s, it) => s + it.kcal, 0);
    const totalMins = selectedItems.reduce((s, it) => s + it.durationMins, 0);
    const uniqueSports = new Set(selectedItems.map((it) => it.cls.sportName).filter(Boolean)).size;
    return { totalKcal, totalMins, uniqueSports };
  }, [selectedItems]);

  const toggleSlot = (key) => {
    setSelectedSlots((prev) => {
      if (prev.includes(key)) {
        return prev.length > 1 ? prev.filter((k) => k !== key) : prev;
      }
      return [...prev, key];
    });
    setBookingSummary(null);
  };

  const toggleDay = (key) => {
    setSelectedDays((prev) => {
      if (prev.includes(key)) {
        return prev.length > 1 ? prev.filter((k) => k !== key) : prev;
      }
      return [...prev, key];
    });
    setBookingSummary(null);
  };

  const togglePickItem = (classId) => {
    setDeselectedIds((prev) => {
      const next = new Set(prev);
      if (next.has(classId)) next.delete(classId);
      else next.add(classId);
      return next;
    });
  };

  const handleShuffle = () => {
    setVariationSeed((s) => s + 1);
    setDeselectedIds(new Set());
    setBookingSummary(null);
    setAiAdvice(null);
    notify.info('AI đã tối ưu lại phương án thời khóa biểu mới cho bạn!');
  };

  // Gọi thật API BE POST /api/v1/ai/assistant (Groq LLM) để phân tích combo lịch tập đang chọn
  const handleAskAiReview = async () => {
    if (!hasActivePackage) {
      notify.warning('Tài khoản chưa mua gói thành viên nên chưa thể dùng AI tư vấn lịch & bài tập.');
      setAiAdvice({
        answer:
          '🔒 Tài khoản của bạn hiện **chưa mua gói thành viên** (hoặc gói đã hết hạn), nên chưa thể sử dụng AI để tư vấn bài tập & lịch tập.\n\n💡 **Nhắc nhở:** Vui lòng vào mục **Gói thành viên** để mua gói và mở khóa tính năng này nhé!',
        live: false,
        generatedAt: dayjs().format('HH:mm'),
      });
      return;
    }
    if (selectedItems.length === 0) {
      notify.warning('Cần có ít nhất 1 buổi tập được chọn để AI phân tích.');
      return;
    }
    setAiLoading(true);
    const listText = selectedItems
      .map(
        (it, idx) =>
          `${idx + 1}) ${it.cls.name} (${it.cls.sportName || 'Thể thao'}) ${it.cls.dayOfWeek}${it.cls.sessionDate ? ` ${it.cls.sessionDate}` : ''} ${it.cls.startTime}-${it.cls.endTime}`
      )
      .join('; ');
    const prompt = `Quyền đã mua: ${purchasedClassLabel(membership.selected, currentPkg)}. Tôi định đăng ký ${selectedItems.length} buổi cho mục tiêu "${goalMeta.label}"${
      savedBmiProfile?.weightKg ? ` (cân nặng ${savedBmiProfile.weightKg}kg)` : ''
    }: ${listText}. Tổng ~${summaryStats.totalMins} phút, ~${summaryStats.totalKcal} kcal. Hãy đánh giá ngắn gọn tính hợp lý của lịch này, gợi ý khởi động/hồi phục giữa các buổi và dinh dưỡng trước-sau tập bằng tiếng Việt.`;

    if (!ENV.USE_MOCK) {
      try {
        const res = await aiApi.askAssistant(prompt);
        const answer = res?.answer || res?.data?.answer;
        if (answer) {
          setAiAdvice({
            answer,
            live: true,
            generatedAt: dayjs().format('HH:mm'),
          });
          setAiLoading(false);
          return;
        }
      } catch (err) {
        if (err?.status === 429) {
          notify.warning('Hệ thống AI đang giới hạn tần suất (429). Vui lòng thử lại sau vài giây.');
        }
        // Fallback mượt nếu AI BE tạm tắt (503) hoặc lỗi kết nối
      }
    }

    const fallbackMd = `### Đánh giá nhanh combo ${selectedItems.length} buổi (${goalMeta.label})
- **Cường độ & phân bổ:** Tổng **${summaryStats.totalMins} phút** (~**${summaryStats.totalKcal} kcal**) trải đều trên **${summaryStats.uniqueSports} bộ môn**, phù hợp mục tiêu **${goalMeta.label}**.
- **Khởi động & hồi phục:** Dành 8–10 phút khởi động khớp trước giờ tập và giãn cơ tĩnh sau buổi tập để hạn chế căng cơ.
- **Dinh dưỡng quanh buổi tập:** Ăn nhẹ tinh bột hấp thu chậm (chuối/yến mạch) trước tập 45–60 phút và bổ sung 25–30g protein trong vòng 1 giờ sau buổi tập.`;
    setAiAdvice({
      answer: fallbackMd,
      live: false,
      generatedAt: dayjs().format('HH:mm'),
    });
    setAiLoading(false);
  };

  const handleBookAll = async () => {
    if (!hasActivePackage) {
      notify.error('Bạn cần có gói thành viên đang hoạt động để đặt lịch. Vui lòng chọn gói trước!');
      return;
    }
    if (selectedItems.length === 0) {
      notify.warning('Vui lòng chọn ít nhất 1 buổi học trong lịch gợi ý.');
      return;
    }

    setBookingInProgress(true);
    setBookingSummary(null);
    setBookingProgress({ current: 0, total: selectedItems.length });

    const outcomes = [];
    try {
      for (let i = 0; i < selectedItems.length; i += 1) {
        const item = selectedItems[i];
        setBookingProgress({ current: i + 1, total: selectedItems.length });
        const res = await bookClass(currentMember.id, item.cls.id);
        outcomes.push({
          cls: item.cls,
          ok: Boolean(res?.ok),
          message: res?.message || (res?.ok ? 'Đặt lớp thành công' : 'Không thể đặt lớp này'),
        });
      }
      setBookingSummary(outcomes);
      const okCount = outcomes.filter((o) => o.ok).length;
      if (okCount === outcomes.length) {
        notify.success(`Tuyệt vời! Đã đặt thành công trọn bộ ${okCount}/${outcomes.length} buổi tập!`);
      } else if (okCount > 0) {
        notify.warning(`Đã đặt thành công ${okCount}/${outcomes.length} buổi tập. Xem chi tiết bên dưới.`);
      } else {
        notify.error('Không đặt được buổi tập nào trong danh sách. Xem chi tiết lỗi bên dưới.');
      }
    } finally {
      setBookingInProgress(false);
    }
  };

  return (
    <div>
      <PageHeader
        title="AI Auto-Planner — Tự động xếp lịch tập tuần"
        subtitle="AI tự chọn bộ lớp tối ưu không trùng giờ từ lịch mở thật và hỗ trợ đặt trọn bộ 1 chạm"
        extra={
          <>
            <Button
              size="middle"
              icon={<HeartPulse className="h-4 w-4 text-rose-500" />}
              onClick={() => navigate('/member/health-calculator')}
            >
              Tính BMI / TDEE
            </Button>
            <Button
              size="middle"
              type="primary"
              ghost
              icon={<CalendarDays className="h-4 w-4" />}
              onClick={() => navigate('/member/schedule')}
            >
              Xem lịch đã đặt ({existingBookedClasses.length})
            </Button>
          </>
        }
      />

      {!hasActivePackage && (
        <Alert
          type="warning"
          showIcon
          className="mb-5 rounded-2xl"
          message="Bạn chưa có gói thành viên đang hoạt động"
          description="Bạn vẫn có thể dùng AI xếp thử thời khóa biểu tuần ngay bây giờ, sau đó kích hoạt gói tập để bấm đặt lịch 1 chạm."
          action={
            <Button size="small" type="primary" onClick={() => navigate('/member/packages')}>
              Xem gói thành viên
            </Button>
          }
        />
      )}

      <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
        {/* CỘT TRÁI: CẤU HÌNH YÊU CẦU CHO AI */}
        <Card
          className="rounded-2xl border-slate-200/80 shadow-sm lg:col-span-4"
          title={
            <span className="flex items-center gap-2 font-bold text-slate-900 dark:text-white">
              <Wand2 className="h-5 w-5 text-indigo-600" />
              Thiết lập tiêu chí xếp lịch
            </span>
          }
        >
          <div className="space-y-5">
            {savedBmiProfile && (
              <div className="rounded-xl border border-emerald-200 bg-emerald-50/70 px-3 py-2 text-xs text-emerald-800 dark:border-emerald-500/30 dark:bg-emerald-500/10 dark:text-emerald-200">
                <Sparkles className="mr-1 inline h-3.5 w-3.5" />
                Đã đồng bộ thể trạng từ BMI ({savedBmiProfile.weightKg} kg · mục tiêu tự động gợi ý).
              </div>
            )}

            {/* Mục tiêu */}
            <div>
              <label className="mb-2 block text-xs font-bold text-slate-700 dark:text-slate-200">
                1. Mục tiêu tập luyện
              </label>
              <div className="space-y-2">
                {PLANNER_GOALS.map((g) => {
                  const active = goal === g.value;
                  return (
                    <button
                      key={g.value}
                      type="button"
                      onClick={() => {
                        setGoal(g.value);
                        setDeselectedIds(new Set());
                        setBookingSummary(null);
                      }}
                      className={`w-full rounded-xl border-2 px-3.5 py-2.5 text-left transition ${
                        active
                          ? 'border-indigo-600 bg-indigo-50/80 dark:border-indigo-400 dark:bg-indigo-500/15'
                          : 'border-slate-200 bg-white hover:border-slate-300 dark:border-[#242938] dark:bg-[#141822]'
                      }`}
                    >
                      <div className="flex items-center justify-between gap-2">
                        <span className="text-xs font-bold text-slate-900 dark:text-white">
                          {g.label}
                        </span>
                        {active && <CheckCircle2 className="h-4 w-4 text-indigo-600 dark:text-indigo-400" />}
                      </div>
                      <p className="mt-0.5 text-[11px] text-slate-500 dark:text-slate-400">{g.desc}</p>
                    </button>
                  );
                })}
              </div>
            </div>

            {/* Số buổi/tuần */}
            <div>
              <div className="flex items-center justify-between text-xs">
                <span className="font-bold text-slate-700 dark:text-slate-200">
                  2. Số buổi muốn đặt thêm
                </span>
                <Tag color="indigo" className="m-0 font-bold">
                  {sessionsPerWeek} buổi
                </Tag>
              </div>
              <Slider
                min={1}
                max={6}
                marks={{ 1: '1', 2: '2', 3: '3', 4: '4', 5: '5', 6: '6' }}
                value={sessionsPerWeek}
                onChange={(v) => {
                  setSessionsPerWeek(v);
                  setDeselectedIds(new Set());
                  setBookingSummary(null);
                }}
              />
              {membership.selected && (
                <p className="mt-1 text-[11px] text-slate-500">
                  Gói hiện tại ({membership.selected.planNameAtPurchase || membership.selected.planName || currentPkg?.name}):{' '}
                  <strong>
                    {purchasedClassLabel(membership.selected, currentPkg)}
                  </strong>
                </p>
              )}
            </div>

            {/* Khung giờ rảnh */}
            <div>
              <label className="mb-2 block text-xs font-bold text-slate-700 dark:text-slate-200">
                3. Khung giờ bạn có thể tập
              </label>
              <div className="grid grid-cols-2 gap-2">
                {TIME_SLOTS.map((slot) => {
                  const active = selectedSlots.includes(slot.key);
                  return (
                    <button
                      key={slot.key}
                      type="button"
                      onClick={() => toggleSlot(slot.key)}
                      className={`rounded-xl border px-3 py-2 text-left text-xs transition ${
                        active
                          ? 'border-emerald-500 bg-emerald-50 font-bold text-emerald-800 dark:border-emerald-400 dark:bg-emerald-500/15 dark:text-emerald-200'
                          : 'border-slate-200 bg-white text-slate-500 hover:border-slate-300 dark:border-[#242938] dark:bg-[#141822]'
                      }`}
                    >
                      <div>{slot.label}</div>
                      <div className="font-mono text-[10.5px] opacity-80">{slot.range}</div>
                    </button>
                  );
                })}
              </div>
            </div>

            {/* Ngày trong tuần */}
            <div>
              <label className="mb-2 block text-xs font-bold text-slate-700 dark:text-slate-200">
                4. Ngày rảnh trong tuần
              </label>
              <div className="flex flex-wrap gap-1.5">
                {WEEK_DAYS.map((d) => {
                  const active = selectedDays.includes(d.key);
                  return (
                    <button
                      key={d.key}
                      type="button"
                      onClick={() => toggleDay(d.key)}
                      className={`h-9 w-10 rounded-lg border text-xs font-bold transition ${
                        active
                          ? 'border-indigo-600 bg-indigo-600 text-white'
                          : 'border-slate-200 bg-white text-slate-600 hover:border-slate-300 dark:border-[#242938] dark:bg-[#141822] dark:text-slate-300'
                      }`}
                    >
                      {d.label}
                    </button>
                  );
                })}
              </div>
            </div>

            {/* Tùy chọn giãn cách */}
            <div className="flex items-center justify-between rounded-xl border border-slate-200 bg-slate-50 px-3.5 py-2.5 dark:border-[#242938] dark:bg-[#141822]">
              <div>
                <p className="text-xs font-bold text-slate-800 dark:text-white">
                  Mỗi ngày tối đa 1 buổi
                </p>
                <p className="text-[11px] text-slate-500">Ưu tiên giãn cách ngày để cơ thể phục hồi</p>
              </div>
              <Switch
                checked={onePerDay}
                onChange={(checked) => {
                  setOnePerDay(checked);
                  setDeselectedIds(new Set());
                }}
              />
            </div>
          </div>
        </Card>

        {/* CỘT PHẢI: KẾT QUẢ LỊCH GỢI Ý & ĐẶT 1 CHẠM */}
        <div className="space-y-5 lg:col-span-8">
          {/* Banner tóm tắt lịch AI */}
          <div className="rounded-3xl bg-gradient-to-r from-slate-900 via-indigo-950 to-emerald-950 p-6 text-white shadow-md">
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div>
                <span className="inline-flex items-center gap-1.5 rounded-full bg-emerald-400/20 px-3 py-1 text-xs font-bold text-emerald-300">
                  <Sparkles className="h-3.5 w-3.5" /> Lịch tập AI đề xuất từ {planResult.totalOpen} lớp đang mở
                </span>
                <h2 className="mt-2 text-xl font-black text-white sm:text-2xl">
                  Combo {selectedItems.length} buổi · {goalMeta.label}
                </h2>
                <p className="mt-1 text-xs text-indigo-200">
                  Đã tự động lọc bỏ các lớp hết chỗ và kiểm tra không trùng giờ với {existingBookedClasses.length} lớp bạn đã đặt sẵn.
                </p>
              </div>

              <div className="flex flex-wrap items-center gap-2">
                <button
                  type="button"
                  onClick={handleAskAiReview}
                  disabled={selectedItems.length === 0 || bookingInProgress || aiLoading}
                  className="inline-flex cursor-pointer items-center gap-1.5 rounded-full bg-emerald-400 px-4 py-2 text-xs font-extrabold text-slate-950 shadow-sm transition hover:bg-emerald-300 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  <Bot className="h-4 w-4 shrink-0" />
                  <span>{aiLoading ? 'Đang phân tích...' : 'AI phân tích lịch này'}</span>
                </button>
                <button
                  type="button"
                  onClick={handleShuffle}
                  disabled={planResult.totalEligible <= 1 || bookingInProgress}
                  className="inline-flex cursor-pointer items-center gap-1.5 rounded-full border border-white/35 bg-white/15 px-4 py-2 text-xs font-bold text-white backdrop-blur-sm transition hover:bg-white/25 disabled:cursor-not-allowed disabled:opacity-50"
                >
                  <RefreshCw className="h-4 w-4 shrink-0" />
                  <span>Đổi phương án khác</span>
                </button>
              </div>
            </div>

            <div className="mt-5 grid grid-cols-3 gap-3">
              <div className="rounded-2xl bg-white/10 p-3">
                <p className="text-[11px] text-indigo-200">Tổng thời lượng</p>
                <p className="mt-0.5 text-lg font-black">{summaryStats.totalMins} phút</p>
              </div>
              <div className="rounded-2xl bg-white/10 p-3">
                <p className="text-[11px] text-amber-200">Calo đốt dự kiến</p>
                <p className="mt-0.5 flex items-center gap-1 text-lg font-black text-amber-300">
                  <Flame className="h-4 w-4" /> ~{summaryStats.totalKcal.toLocaleString('vi-VN')} kcal
                </p>
              </div>
              <div className="rounded-2xl bg-white/10 p-3">
                <p className="text-[11px] text-emerald-200">Độ đa dạng bộ môn</p>
                <p className="mt-0.5 text-lg font-black text-emerald-300">
                  {summaryStats.uniqueSports} bộ môn
                </p>
              </div>
            </div>
          </div>

          {/* Kết quả phân tích chuyên sâu từ SportHub AI (Live BE /api/v1/ai/assistant) */}
          {(aiLoading || aiAdvice) && (
            <Card
              className="rounded-2xl border-emerald-300/80 bg-emerald-50/30 shadow-sm dark:border-emerald-500/30 dark:bg-emerald-500/5"
              title={
                <div className="flex flex-wrap items-center gap-2">
                  <Bot className="h-5 w-5 text-emerald-600" />
                  <span className="font-bold text-slate-900 dark:text-white">
                    Phân tích & Tư vấn từ Trợ lý AI SportHub
                  </span>
                  {aiAdvice && (
                    <Tag color={aiAdvice.live ? 'green' : 'blue'} className="m-0 text-[11px] font-semibold">
                      {aiAdvice.live ? 'Live AI · BE API' : 'Chế độ gợi ý nhanh'} · {aiAdvice.generatedAt}
                    </Tag>
                  )}
                </div>
              }
            >
              {aiLoading ? (
                <div className="flex items-center gap-3 py-4 text-xs font-medium text-slate-600 dark:text-slate-300">
                  <Spin size="small" />
                  <span>SportHub AI đang phân tích combo {selectedItems.length} buổi tập và dữ liệu hội viên của bạn...</span>
                </div>
              ) : (
                <div className="prose prose-sm max-w-none text-xs leading-relaxed text-slate-700 dark:prose-invert dark:text-slate-200">
                  <ReactMarkdown>{aiAdvice.answer}</ReactMarkdown>
                </div>
              )}
            </Card>
          )}

          {/* Tiến trình đặt lịch 1 chạm */}
          {bookingInProgress && (
            <Card className="rounded-2xl border-indigo-200 bg-indigo-50/50">
              <div className="flex items-center justify-between text-xs font-bold text-indigo-800">
                <span>Đang tự động giữ chỗ các buổi tập lên hệ thống...</span>
                <span>
                  {bookingProgress.current}/{bookingProgress.total}
                </span>
              </div>
              <Progress
                className="mt-2"
                percent={
                  bookingProgress.total > 0
                    ? Math.round((bookingProgress.current / bookingProgress.total) * 100)
                    : 0
                }
                status="active"
              />
            </Card>
          )}

          {/* Kết quả sau khi đặt trọn bộ 1 chạm */}
          {bookingSummary && (
            <Card
              className="rounded-2xl border-emerald-300/80 shadow-sm"
              title={
                <span className="flex items-center gap-2 font-bold text-slate-900 dark:text-white">
                  <CalendarCheck className="h-5 w-5 text-emerald-600" />
                  Kết quả đặt lịch 1 chạm ({bookingSummary.filter((o) => o.ok).length}/{bookingSummary.length} thành công)
                </span>
              }
              extra={
                <Button type="primary" size="small" onClick={() => navigate('/member/schedule')}>
                  Mở Lịch tập & Thẻ QR <ArrowRight className="ml-1 inline h-3.5 w-3.5" />
                </Button>
              }
            >
              <div className="space-y-2">
                {bookingSummary.map((row) => (
                  <div
                    key={row.cls.id}
                    className={`flex items-center justify-between gap-3 rounded-xl border px-3.5 py-2.5 text-xs ${
                      row.ok
                        ? 'border-emerald-200 bg-emerald-50/60 text-emerald-900 dark:border-emerald-500/30 dark:bg-emerald-500/10 dark:text-emerald-200'
                        : 'border-rose-200 bg-rose-50/60 text-rose-900 dark:border-rose-500/30 dark:bg-rose-500/10 dark:text-rose-200'
                    }`}
                  >
                    <div className="flex items-center gap-2">
                      {row.ok ? (
                        <CheckCircle2 className="h-4 w-4 shrink-0 text-emerald-600" />
                      ) : (
                        <XCircle className="h-4 w-4 shrink-0 text-rose-600" />
                      )}
                      <div>
                        <p className="font-bold">
                          {row.cls.name} ({row.cls.dayOfWeek} · {row.cls.startTime}–{row.cls.endTime})
                        </p>
                        <p className="opacity-85">{row.message}</p>
                      </div>
                    </div>
                    <Tag color={row.ok ? 'green' : 'red'} className="m-0 font-bold">
                      {row.ok ? 'Đã giữ chỗ' : 'Thất bại'}
                    </Tag>
                  </div>
                ))}
              </div>
            </Card>
          )}

          {/* Danh sách buổi tập AI chọn */}
          <Card
            className="rounded-2xl border-slate-200/80 shadow-sm"
            title={
              <span className="font-bold text-slate-900 dark:text-white">
                Lịch trình đề xuất ({planResult.picked.length} buổi phù hợp)
              </span>
            }
            extra={
              <Button
                type="primary"
                size="large"
                loading={bookingInProgress}
                disabled={selectedItems.length === 0 || gymOnly || !hasActivePackage}
                icon={<CalendarCheck className="h-4 w-4" />}
                onClick={handleBookAll}
              >
                {gymOnly ? 'Gói không bao gồm lớp' : hasActivePackage
                  ? `Đăng ký trọn bộ ${selectedItems.length} buổi (1 chạm)`
                  : 'Cần gói tập để đăng ký'}
              </Button>
            }
          >
            {planResult.picked.length === 0 ? (
              <Empty
                description={
                  planResult.totalOpen === 0
                    ? 'Hiện chưa có buổi học sắp diễn ra nào còn chỗ (hoặc bạn đã đặt hết các lớp đang mở).'
                    : 'Không tìm thấy lớp nào khớp khung giờ/ngày bạn chọn. Hãy mở rộng thêm khung giờ hoặc ngày rảnh bên trái!'
                }
              >
                <Button onClick={() => navigate('/member/classes')}>Xem toàn bộ danh sách lớp</Button>
              </Empty>
            ) : (
              <div className="space-y-3">
                {planResult.picked.map((item, idx) => {
                  const checked = !deselectedIds.has(item.cls.id);
                  return (
                    <div
                      key={item.cls.id}
                      className={`flex flex-col justify-between gap-3 rounded-2xl border-2 p-4 transition sm:flex-row sm:items-center ${
                        checked
                          ? 'border-indigo-200 bg-indigo-50/30 dark:border-indigo-500/35 dark:bg-indigo-500/10'
                          : 'border-slate-200 bg-slate-50/50 opacity-60 dark:border-[#242938] dark:bg-[#141822]'
                      }`}
                    >
                      <div className="flex items-start gap-3">
                        <Checkbox
                          checked={checked}
                          onChange={() => togglePickItem(item.cls.id)}
                          className="mt-1"
                        />
                        <div className="space-y-1">
                          <div className="flex flex-wrap items-center gap-1.5">
                            <Tag color="indigo" className="m-0 font-bold">
                              Buổi #{idx + 1}
                            </Tag>
                            <Tag color="cyan" className="m-0 font-semibold">
                              {item.cls.sportName || 'Bộ môn'}
                            </Tag>
                            {item.matchedGoal && (
                              <Tag color="green" className="m-0 text-[11px] font-semibold">
                                Khớp mục tiêu
                              </Tag>
                            )}
                            <Tag color="orange" className="m-0 text-[11px]">
                              ~{item.kcal} kcal
                            </Tag>
                          </div>

                          <h4 className="text-base font-extrabold text-slate-900 dark:text-white">
                            {item.cls.name}
                          </h4>

                          <div className="flex flex-wrap items-center gap-3 text-xs text-slate-600 dark:text-slate-300">
                            <span className="inline-flex items-center gap-1 font-semibold">
                              <CalendarDays className="h-3.5 w-3.5 text-emerald-500" />
                              {item.cls.dayOfWeek}
                              {item.cls.sessionDate ? ` · ${item.cls.sessionDate}` : ''}
                            </span>
                            <span className="inline-flex items-center gap-1">
                              <Clock className="h-3.5 w-3.5 text-sky-500" />
                              {item.cls.startTime} – {item.cls.endTime} ({item.durationMins}p)
                            </span>
                            <span className="inline-flex items-center gap-1">
                              <MapPin className="h-3.5 w-3.5 text-amber-500" />
                              {item.cls.roomName}
                            </span>
                            <span className="inline-flex items-center gap-1">
                              <UserCheck className="h-3.5 w-3.5 text-indigo-500" />
                              HLV: <strong>{item.cls.coachName}</strong>
                            </span>
                          </div>

                          <p className="text-[11px] text-slate-500 dark:text-slate-400">
                            Lý do AI chọn: {item.reasons.join(' · ')}
                          </p>
                        </div>
                      </div>

                      <div className="shrink-0 text-right">
                        <Tag color="blue" className="m-0 font-semibold">
                          Còn {item.cls.capacity - item.cls.enrolled}/{item.cls.capacity} chỗ
                        </Tag>
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </Card>
        </div>
      </div>
    </div>
  );
}
