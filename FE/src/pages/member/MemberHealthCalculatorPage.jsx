import { excludesGroupClasses } from '@/utils/membership';
import { plannerAllowance, classLabel, termLabel } from '@/utils/plan';
import { useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Alert,
  Button,
  Card,
  Empty,
  InputNumber,
  Progress,
  Radio,
  Select,
  Slider,
  Spin,
  Tag,
} from 'antd';
import dayjs from 'dayjs';
import ReactMarkdown from 'react-markdown';
import {
  Activity,
  ArrowRight,
  Bot,
  CalendarDays,
  CheckCircle2,
  Clock,
  Droplets,
  Flame,
  HeartPulse,
  Scale,
  Sparkles,
  Target,
  UserCheck,
  Utensils,
  Wand2,
} from 'lucide-react';
import { allowsSingle } from '@/utils/registrationType';
import PageHeader from '@/components/common/PageHeader';
import OnlineCheckoutModal from '@/components/payment/OnlineCheckoutModal';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { aiApi } from '@/api';
import { ENV } from '@/config/env';
import { formatVND } from '@/utils/format';
import { notify } from '@/utils/notify';

const ACTIVITY_LEVELS = [
  { value: 1.2, label: 'Ít vận động', desc: 'Ngồi văn phòng, hầu như chưa tập thể thao' },
  { value: 1.375, label: 'Vận động nhẹ (1–3 buổi/tuần)', desc: 'Đi bộ hoặc tập nhẹ 1–3 ngày/tuần' },
  { value: 1.55, label: 'Vận động vừa (3–5 buổi/tuần)', desc: 'Tập gym / lớp nhóm đều 3–5 ngày/tuần' },
  { value: 1.725, label: 'Vận động cao (6–7 buổi/tuần)', desc: 'Tập cường độ cao gần như mỗi ngày' },
  { value: 1.9, label: 'Vận động viên', desc: 'Tập luyện 2 buổi/ngày hoặc lao động thể lực nặng' },
];

const FITNESS_GOALS = [
  {
    value: 'fat_loss',
    label: 'Giảm mỡ & Siết dáng',
    calorieDelta: -400,
    sessionsPerWeek: 4,
    macroSplit: { protein: 0.35, carb: 0.35, fat: 0.3 },
    sportKeywords: ['hiit', 'boxing', 'cardio', 'zumba', 'bơi', 'swim', 'cycling', 'spin', 'crossfit', 'kick'],
    tip: 'Ưu tiên thâm hụt ~350–500 kcal/ngày, kết hợp 3–4 buổi Cardio/HIIT hoặc Boxing và giữ lượng đạm cao để bảo vệ cơ.',
  },
  {
    value: 'muscle_gain',
    label: 'Tăng cơ nạc & Sức mạnh',
    calorieDelta: 300,
    sessionsPerWeek: 5,
    macroSplit: { protein: 0.3, carb: 0.45, fat: 0.25 },
    sportKeywords: ['gym', 'strength', 'crossfit', 'tạ', 'fitness', 'body', 'power', 'functional', 'boxing'],
    tip: 'Dư nhẹ +250–350 kcal/ngày, nạp 1.8–2.2g protein/kg thể trọng và tập kháng lực 4–5 buổi/tuần.',
  },
  {
    value: 'maintain',
    label: 'Duy trì vóc dáng & Thể lực',
    calorieDelta: 0,
    sessionsPerWeek: 3,
    macroSplit: { protein: 0.28, carb: 0.44, fat: 0.28 },
    sportKeywords: ['gym', 'yoga', 'pilates', 'bơi', 'swim', 'cardio', 'fitness', 'zumba'],
    tip: 'Giữ mức năng lượng cân bằng bằng TDEE, duy trì 3 buổi/tuần kết hợp sức mạnh và tim mạch.',
  },
  {
    value: 'flexibility',
    label: 'Dẻo dai, Phục hồi & Xả stress',
    calorieDelta: -100,
    sessionsPerWeek: 3,
    macroSplit: { protein: 0.25, carb: 0.45, fat: 0.3 },
    sportKeywords: ['yoga', 'pilates', 'stretch', 'bơi', 'swim', 'core', 'wellness', 'dance'],
    tip: 'Tập trung các lớp Yoga, Pilates, Bơi thư giãn 2–3 buổi/tuần giúp giải tỏa căng thẳng và bảo vệ cột sống.',
  },
];

// Phân loại BMI theo chuẩn WHO khu vực Châu Á - Thái Bình Dương (IDI & WPRO)
function classifyBmiAsia(bmi) {
  if (bmi < 18.5) {
    return {
      label: 'Thiếu cân',
      color: 'blue',
      accentHex: '#0284C7',
      advice: 'Nên ưu tiên tăng cơ lành mạnh kèm chế độ ăn giàu đạm và tinh bột tốt.',
    };
  }
  if (bmi < 23) {
    return {
      label: 'Bình thường (Lý tưởng)',
      color: 'green',
      accentHex: '#059669',
      advice: 'Chỉ số cơ thể rất cân đối! Duy trì thói quen tập đều 3–4 buổi/tuần để săn chắc hơn.',
    };
  }
  if (bmi < 25) {
    return {
      label: 'Thừa cân nhẹ (Tiền béo phì)',
      color: 'gold',
      accentHex: '#D97706',
      advice: 'Nên giảm nhẹ 300–400 kcal/ngày và thêm 3–4 buổi Cardio/HIIT mỗi tuần.',
    };
  }
  if (bmi < 30) {
    return {
      label: 'Béo phì độ I',
      color: 'orange',
      accentHex: '#EA580C',
      advice: 'Ưu tiên lộ trình đốt mỡ an toàn, tăng vận động nhẹ → vừa (Bơi, Đi bộ nhanh, Boxing cơ bản).',
    };
  }
  return {
    label: 'Béo phì độ II',
    color: 'red',
    accentHex: '#DC2626',
    advice: 'Nên kết hợp bài tập ít áp lực khớp (Bơi lội, Yoga, Đạp xe) cùng hướng dẫn từ HLV cá nhân.',
  };
}

const DEFAULT_INPUT = {
  gender: 'male',
  age: 23,
  heightCm: 170,
  weightKg: 66,
  targetWeightKg: 63,
  activityFactor: 1.55,
  goal: 'fat_loss',
};

export default function MemberHealthCalculatorPage() {
  const { packages, classes, bookings, users, bookClass, getMemberMembership } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const storageKey = `sporthub_bmi_profile_${user?.memberId || user?.id || 'guest'}`;

  const [profile, setProfile] = useState(() => {
    try {
      const saved = localStorage.getItem(storageKey);
      if (saved) return { ...DEFAULT_INPUT, ...JSON.parse(saved) };
    } catch {
      // ignore storage errors
    }
    return DEFAULT_INPUT;
  });

  const [checkoutOpen, setCheckoutOpen] = useState(false);
  const [checkoutPkgId, setCheckoutPkgId] = useState(null);
  const [bookingClassId, setBookingClassId] = useState(null);
  const [aiNutritionAdvice, setAiNutritionAdvice] = useState(null);
  const [aiNutritionLoading, setAiNutritionLoading] = useState(false);

  useEffect(() => {
    try {
      localStorage.setItem(storageKey, JSON.stringify(profile));
    } catch {
      // ignore storage errors
    }
  }, [profile, storageKey]);

  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const membership = getMemberMembership(currentMember);
  const gymOnly = excludesGroupClasses(membership.selected);
  const hasActivePackage = membership?.status === 'Active' || membership?.status === 'ExpiringSoon';

  const myBookedClassIds = useMemo(
    () =>
      new Set(
        (bookings || [])
          .filter(
            (b) =>
              (b.memberId === currentMember?.id || b.memberId === currentMember?.memberId) &&
              b.status === 'Confirmed'
          )
          .map((b) => b.classId)
      ),
    [bookings, currentMember]
  );

  const goalMeta = useMemo(
    () => FITNESS_GOALS.find((g) => g.value === profile.goal) || FITNESS_GOALS[0],
    [profile.goal]
  );

  // Tính toán BMI, BMR (Mifflin-St Jeor), TDEE, Calo mục tiêu, Macro & Nước uống
  const metrics = useMemo(() => {
    const hCm = Math.max(120, Math.min(230, Number(profile.heightCm) || 170));
    const wKg = Math.max(30, Math.min(220, Number(profile.weightKg) || 65));
    const age = Math.max(14, Math.min(85, Number(profile.age) || 23));
    const hM = hCm / 100;

    const bmi = Number((wKg / (hM * hM)).toFixed(1));
    const bmiInfo = classifyBmiAsia(bmi);
    const idealMinKg = Number((18.5 * hM * hM).toFixed(1));
    const idealMaxKg = Number((22.9 * hM * hM).toFixed(1));

    // Mifflin-St Jeor Equation
    const bmrRaw =
      profile.gender === 'male'
        ? 10 * wKg + 6.25 * hCm - 5 * age + 5
        : 10 * wKg + 6.25 * hCm - 5 * age - 161;
    const bmr = Math.max(1000, Math.round(bmrRaw));
    const tdee = Math.round(bmr * (Number(profile.activityFactor) || 1.55));
    const minSafeCalories = profile.gender === 'male' ? 1500 : 1200;
    const targetCalories = Math.max(minSafeCalories, tdee + goalMeta.calorieDelta);

    const proteinG = Math.round((targetCalories * goalMeta.macroSplit.protein) / 4);
    const carbG = Math.round((targetCalories * goalMeta.macroSplit.carb) / 4);
    const fatG = Math.round((targetCalories * goalMeta.macroSplit.fat) / 9);
    const waterLiters = Number((wKg * 0.035 + 0.4).toFixed(1));

    const targetKg = Number(profile.targetWeightKg);
    const diffKg = Number.isFinite(targetKg) && targetKg > 0 ? Number((targetKg - wKg).toFixed(1)) : 0;
    const estWeeks =
      Math.abs(diffKg) >= 0.5
        ? Math.max(1, Math.round(Math.abs(diffKg) / (diffKg < 0 ? 0.5 : 0.35)))
        : 0;

    // Quy đổi vị trí kim BMI trên thang 15 -> 35 (0% -> 100%)
    const bmiPointerPct = Math.max(2, Math.min(98, ((bmi - 15) / 20) * 100));

    return {
      bmi,
      bmiInfo,
      idealMinKg,
      idealMaxKg,
      bmr,
      tdee,
      targetCalories,
      proteinG,
      carbG,
      fatG,
      waterLiters,
      diffKg,
      estWeeks,
      bmiPointerPct,
    };
  }, [profile, goalMeta]);

  // Chấm điểm & gợi ý Gói thành viên thật từ danh mục active
  const recommendedPackages = useMemo(() => {
    const activePkgs = (packages || []).filter((p) => p.status === 'Active');
    if (activePkgs.length === 0) return [];
    const targetSessions = goalMeta.sessionsPerWeek;

    return activePkgs
      .map((pkg) => {
        const weeklyCap = Number(pkg.maxClassesPerWeek || 0);
        let score = 50;
        const reasons = [];

        if (pkg.totalClasses) {
          reasons.push(classLabel(pkg.maxClassesPerWeek, pkg));
          if (pkg.totalClasses >= targetSessions && (pkg.maxClassesPerWeek == null || weeklyCap >= targetSessions)) score += 10;
        } else if (pkg.unlimited ?? (weeklyCap >= 99)) {
          score += targetSessions >= 4 ? 35 : 20;
          reasons.push('Không giới hạn số buổi/tuần');
        } else if (weeklyCap >= targetSessions) {
          score += 30;
          reasons.push(`Đáp ứng đủ ${targetSessions} buổi/tuần cho mục tiêu`);
        } else if (weeklyCap > 0) {
          score += 10;
          reasons.push(`Phù hợp tập làm quen ${weeklyCap} buổi/tuần`);
        }

        if (metrics.estWeeks >= 8 && Number(pkg.durationDays || 30) >= 90) {
          score += 18;
          reasons.push(`Thời hạn ${termLabel(pkg)} đủ theo trọn lộ trình ~${metrics.estWeeks} tuần`);
        } else if (Number(pkg.durationDays || 30) >= 30) {
          score += 10;
          reasons.push(`Chu kỳ ${termLabel(pkg)} linh hoạt`);
        }

        const pricePerDay = Math.round(Number(pkg.price || 0) / Math.max(1, Number(pkg.durationDays || 30)));
        return { ...pkg, matchScore: Math.min(99, score), reasons, pricePerDay };
      })
      .sort((a, b) => b.matchScore - a.matchScore || a.pricePerDay - b.pricePerDay)
      .slice(0, 3);
  }, [packages, goalMeta.sessionsPerWeek, metrics.estWeeks]);

  // Gợi ý lớp học đang mở (còn chỗ, chưa đăng ký) khớp mục tiêu từ dữ liệu thật
  const recommendedClasses = useMemo(() => {
    const allowance = plannerAllowance(membership.selected, bookings);
    const openList = (classes || []).filter(
      (c) => allowance.allows(c.raw?.startAt) && allowsSingle(c) && c.status === 'Open' && c.enrolled < c.capacity && !c.isPast
    );
    const keywords = goalMeta.sportKeywords;

    return openList
      .map((cls) => {
        const haystack = `${cls.name || ''} ${cls.sportName || ''}`.toLowerCase();
        const hitCount = keywords.reduce((sum, kw) => (haystack.includes(kw) ? sum + 1 : sum), 0);
        const alreadyBooked = myBookedClassIds.has(cls.id);
        return {
          ...cls,
          relevance: hitCount > 0 ? 2 : 1,
          matchedGoal: hitCount > 0,
          alreadyBooked,
        };
      })
      .sort((a, b) => {
        if (a.alreadyBooked !== b.alreadyBooked) return a.alreadyBooked ? 1 : -1;
        if (b.relevance !== a.relevance) return b.relevance - a.relevance;
        return (b.capacity - b.enrolled) - (a.capacity - a.enrolled);
      })
      .slice(0, 4);
  }, [classes, goalMeta.sportKeywords, myBookedClassIds, membership.selected, bookings]);

  const handleQuickBook = async (cls) => {
    if (!hasActivePackage) {
      notify.warning('Bạn cần có gói thành viên đang hoạt động để đăng ký lớp. Hãy chọn gói đề xuất phía trên!');
      return;
    }
    setBookingClassId(cls.id);
    try {
      const res = await bookClass(currentMember.id, cls.id);
      if (res?.ok) {
        notify.success(res.message || `Đã đăng ký lớp "${cls.name}" thành công!`);
      } else {
        notify.error(res?.message || 'Đăng ký lớp thất bại.');
      }
    } finally {
      setBookingClassId(null);
    }
  };

  const handleAskAiNutrition = async () => {
    if (!hasActivePackage) {
      notify.warning('Tài khoản chưa mua gói thành viên nên chưa thể dùng AI tư vấn thực đơn & bài tập.');
      setAiNutritionAdvice({
        answer:
          '🔒 Tài khoản của bạn hiện **chưa mua gói thành viên** (hoặc gói đã hết hạn), nên chưa thể sử dụng AI để tư vấn thực đơn & bài tập.\n\n💡 **Nhắc nhở:** Vui lòng vào mục **Gói thành viên** để mua gói và mở khóa tính năng này nhé!',
        live: false,
        generatedAt: dayjs().format('HH:mm'),
      });
      return;
    }
    setAiNutritionLoading(true);
    const genderLabel = profile.gender === 'male' ? 'Nam' : 'Nữ';
    const topPkg = recommendedPackages[0]?.name || 'chưa chọn';
    const prompt = `Chỉ số của tôi: ${genderLabel}, ${profile.age} tuổi, cao ${profile.heightCm}cm, nặng ${profile.weightKg}kg, BMI=${metrics.bmi} (${metrics.bmiInfo.label}), BMR=${metrics.bmr}, TDEE=${metrics.tdee} kcal. Mục tiêu "${goalMeta.label}" với ${metrics.targetCalories} kcal/ngày (${metrics.proteinG}g đạm, ${metrics.carbG}g tinh bột, ${metrics.fatG}g béo). Hãy gợi ý ngắn gọn 1 thực đơn mẫu kiểu Việt Nam trong ngày (Sáng/Trưa/Trước tập/Tối) và lời khuyên kết hợp gói "${topPkg}" tại SportHub.`;

    if (!ENV.USE_MOCK) {
      try {
        const res = await aiApi.askAssistant(prompt);
        const answer = res?.answer || res?.data?.answer;
        if (answer) {
          setAiNutritionAdvice({
            answer,
            live: true,
            generatedAt: dayjs().format('HH:mm'),
          });
          setAiNutritionLoading(false);
          return;
        }
      } catch (err) {
        if (err?.status === 429) {
          notify.warning('Hệ thống AI đang giới hạn tần suất (429). Vui lòng thử lại sau vài giây.');
        }
      }
    }

    const fallbackMd = `### Gợi ý thực đơn mẫu (~${metrics.targetCalories} kcal · ${metrics.proteinG}g Protein)
- **Bữa sáng:** 2 trứng ốp la + 2 lát bánh mì nguyên cám + 1 ly sữa không đường hoặc yến mạch.
- **Bữa trưa:** 150g ức gà/cá hồi áp chảo + 1 chén cơm gạo lứt + rau xanh luộc.
- **Trước tập 45 phút:** 1 quả chuối chín + 1 nắm hạnh nhân hoặc sữa chua Hy Lạp.
- **Bữa tối:** 150g thịt bò nạc/tôm/đậu hũ + khoai lang vừa + salad trộn dầu ô liu.
- **Nước uống:** Chia đều **${metrics.waterLiters} lít/ngày** và duy trì ~${goalMeta.sessionsPerWeek} buổi tập/tuần.`;
    setAiNutritionAdvice({
      answer: fallbackMd,
      live: false,
      generatedAt: dayjs().format('HH:mm'),
    });
    setAiNutritionLoading(false);
  };

  const updateField = (key, val) => setProfile((prev) => ({ ...prev, [key]: val }));

  return (
    <div>
      <PageHeader
        title="Tính chỉ số BMI / TDEE / Calo & Gợi ý tập luyện"
        subtitle="Phân tích thể trạng chuẩn khoa học và tự động đề xuất gói tập, lớp học, thực đơn từ SportHub AI"
        extra={
          <>
            <Button
              icon={<Wand2 className="h-4 w-4 text-indigo-600" />}
              onClick={() => navigate('/member/auto-planner')}
            >
              AI Xếp lịch tuần
            </Button>
            <Button
              type="primary"
              icon={<Sparkles className="h-4 w-4" />}
              onClick={() => navigate('/member/ai-assistant')}
            >
              Hỏi thêm Trợ lý AI
            </Button>
          </>
        }
      />

      <div className="mb-6 grid grid-cols-1 gap-5 lg:grid-cols-12">
        {/* CỘT TRÁI: NHẬP CHỈ SỐ CƠ THỂ */}
        <Card
          className="rounded-2xl border-slate-200/80 shadow-sm lg:col-span-5"
          title={
            <span className="flex items-center gap-2 font-bold text-slate-900 dark:text-white">
              <HeartPulse className="h-5 w-5 text-rose-500" />
              Thông số cơ thể & Mục tiêu
            </span>
          }
        >
          <div className="space-y-4">
            <div>
              <label className="mb-1.5 block text-xs font-bold text-slate-700 dark:text-slate-200">
                Giới tính
              </label>
              <Radio.Group
                value={profile.gender}
                onChange={(e) => updateField('gender', e.target.value)}
                optionType="button"
                buttonStyle="solid"
                className="w-full"
              >
                <Radio.Button value="male" className="w-1/2 text-center font-semibold">
                  Nam
                </Radio.Button>
                <Radio.Button value="female" className="w-1/2 text-center font-semibold">
                  Nữ
                </Radio.Button>
              </Radio.Group>
            </div>

            <div className="grid grid-cols-3 gap-3">
              <div>
                <label className="mb-1 block text-xs font-bold text-slate-700 dark:text-slate-200">
                  Tuổi
                </label>
                <InputNumber
                  min={14}
                  max={85}
                  value={profile.age}
                  onChange={(v) => updateField('age', v ?? 23)}
                  className="w-full"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-bold text-slate-700 dark:text-slate-200">
                  Chiều cao (cm)
                </label>
                <InputNumber
                  min={120}
                  max={230}
                  value={profile.heightCm}
                  onChange={(v) => updateField('heightCm', v ?? 170)}
                  className="w-full"
                />
              </div>
              <div>
                <label className="mb-1 block text-xs font-bold text-slate-700 dark:text-slate-200">
                  Cân nặng (kg)
                </label>
                <InputNumber
                  min={30}
                  max={220}
                  step={0.5}
                  value={profile.weightKg}
                  onChange={(v) => updateField('weightKg', v ?? 65)}
                  className="w-full"
                />
              </div>
            </div>

            <div>
              <div className="flex items-center justify-between text-xs">
                <span className="font-bold text-slate-700 dark:text-slate-200">
                  Điều chỉnh nhanh cân nặng hiện tại
                </span>
                <span className="font-mono font-bold text-indigo-600 dark:text-indigo-400">
                  {profile.weightKg} kg
                </span>
              </div>
              <Slider
                min={35}
                max={140}
                step={0.5}
                value={Number(profile.weightKg) || 65}
                onChange={(v) => updateField('weightKg', v)}
              />
            </div>

            <div>
              <label className="mb-1.5 block text-xs font-bold text-slate-700 dark:text-slate-200">
                Mức độ vận động hiện tại
              </label>
              <Select
                value={profile.activityFactor}
                onChange={(v) => updateField('activityFactor', v)}
                className="w-full"
                options={ACTIVITY_LEVELS.map((lv) => ({
                  value: lv.value,
                  label: lv.label,
                }))}
              />
              <p className="mt-1 text-[11px] text-slate-500">
                {ACTIVITY_LEVELS.find((l) => l.value === profile.activityFactor)?.desc}
              </p>
            </div>

            <div>
              <label className="mb-1.5 block text-xs font-bold text-slate-700 dark:text-slate-200">
                Mục tiêu tập luyện chính
              </label>
              <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
                {FITNESS_GOALS.map((g) => {
                  const active = profile.goal === g.value;
                  return (
                    <button
                      key={g.value}
                      type="button"
                      onClick={() => updateField('goal', g.value)}
                      className={`rounded-xl border-2 px-3 py-2.5 text-left text-xs font-bold transition ${
                        active
                          ? 'border-indigo-600 bg-indigo-50 text-indigo-700 dark:border-indigo-400 dark:bg-indigo-500/15 dark:text-indigo-200'
                          : 'border-slate-200 bg-white text-slate-700 hover:border-slate-300 dark:border-[#242938] dark:bg-[#141822] dark:text-slate-300'
                      }`}
                    >
                      <div className="flex items-center justify-between gap-1">
                        <span>{g.label}</span>
                        {active && <CheckCircle2 className="h-3.5 w-3.5 shrink-0 text-indigo-600 dark:text-indigo-400" />}
                      </div>
                      <span className="mt-0.5 block text-[11px] font-medium text-slate-500 dark:text-slate-400">
                        {g.calorieDelta === 0
                          ? 'Giữ nguyên TDEE'
                          : g.calorieDelta > 0
                            ? `+${g.calorieDelta} kcal/ngày`
                            : `${g.calorieDelta} kcal/ngày`}
                        {' · '}~{g.sessionsPerWeek} buổi/tuần
                      </span>
                    </button>
                  );
                })}
              </div>
            </div>

            <div>
              <label className="mb-1 block text-xs font-bold text-slate-700 dark:text-slate-200">
                Cân nặng mục tiêu (kg — tùy chọn để ước tính thời gian)
              </label>
              <InputNumber
                min={35}
                max={160}
                step={0.5}
                value={profile.targetWeightKg}
                onChange={(v) => updateField('targetWeightKg', v)}
                className="w-full"
                placeholder={`Gợi ý lý tưởng: ${metrics.idealMinKg} – ${metrics.idealMaxKg} kg`}
              />
            </div>
          </div>
        </Card>

        {/* CỘT PHẢI: KẾT QUẢ PHÂN TÍCH BMI / TDEE / MACRO */}
        <div className="space-y-5 lg:col-span-7">
          {/* Hero KPI Card */}
          <div className="rounded-3xl bg-gradient-to-br from-slate-900 via-indigo-950 to-slate-900 p-6 text-white shadow-md">
            <div className="flex flex-wrap items-start justify-between gap-3">
              <div>
                <p className="text-xs font-bold uppercase tracking-wider text-indigo-300">
                  Kết quả phân tích thể trạng
                </p>
                <div className="mt-1.5 flex items-baseline gap-3">
                  <span className="text-4xl font-black tracking-tight">{metrics.bmi}</span>
                  <Tag color={metrics.bmiInfo.color} className="m-0 font-bold text-xs px-2.5 py-0.5">
                    BMI · {metrics.bmiInfo.label}
                  </Tag>
                </div>
                <p className="mt-1.5 text-xs text-slate-300">{metrics.bmiInfo.advice}</p>
              </div>
              <div className="rounded-2xl bg-white/10 px-4 py-2.5 text-right backdrop-blur-sm">
                <p className="text-[11px] text-indigo-200">Cân nặng lý tưởng (BMI 18.5–22.9)</p>
                <p className="mt-0.5 text-base font-extrabold text-emerald-300">
                  {metrics.idealMinKg} – {metrics.idealMaxKg} kg
                </p>
              </div>
            </div>

            {/* Thang màu BMI Châu Á */}
            <div className="mt-5">
              <div className="relative h-3 w-full overflow-hidden rounded-full bg-white/15">
                <div className="flex h-full w-full">
                  <div className="h-full w-[17.5%] bg-sky-400" title="Thiếu cân <18.5" />
                  <div className="h-full w-[22.5%] bg-emerald-400" title="Bình thường 18.5–22.9" />
                  <div className="h-full w-[10%] bg-amber-400" title="Thừa cân 23–24.9" />
                  <div className="h-full w-[25%] bg-orange-500" title="Béo phì độ I 25–29.9" />
                  <div className="h-full w-[25%] bg-rose-600" title="Béo phì độ II ≥30" />
                </div>
                <div
                  className="absolute top-1/2 h-5 w-1.5 -translate-x-1/2 -translate-y-1/2 rounded-full bg-white shadow-[0_0_8px_rgba(255,255,255,0.95)]"
                  style={{ left: `${metrics.bmiPointerPct}%` }}
                />
              </div>
              <div className="mt-1.5 flex justify-between text-[10.5px] font-medium text-slate-300">
                <span>15</span>
                <span>18.5</span>
                <span>23</span>
                <span>25</span>
                <span>30</span>
                <span>35+</span>
              </div>
            </div>

            {/* 4 ô năng lượng */}
            <div className="mt-5 grid grid-cols-2 gap-3 sm:grid-cols-4">
              <div className="rounded-2xl bg-white/10 p-3">
                <div className="flex items-center gap-1.5 text-[11px] text-indigo-200">
                  <Activity className="h-3.5 w-3.5" /> BMR cơ bản
                </div>
                <p className="mt-1 text-lg font-extrabold">{metrics.bmr.toLocaleString('vi-VN')}</p>
                <p className="text-[10.5px] text-slate-300">kcal / ngày</p>
              </div>
              <div className="rounded-2xl bg-white/10 p-3">
                <div className="flex items-center gap-1.5 text-[11px] text-amber-200">
                  <Flame className="h-3.5 w-3.5" /> TDEE duy trì
                </div>
                <p className="mt-1 text-lg font-extrabold">{metrics.tdee.toLocaleString('vi-VN')}</p>
                <p className="text-[10.5px] text-slate-300">kcal / ngày</p>
              </div>
              <div className="rounded-2xl border border-emerald-400/40 bg-emerald-500/20 p-3">
                <div className="flex items-center gap-1.5 text-[11px] text-emerald-200">
                  <Target className="h-3.5 w-3.5" /> Calo mục tiêu
                </div>
                <p className="mt-1 text-lg font-extrabold text-emerald-300">
                  {metrics.targetCalories.toLocaleString('vi-VN')}
                </p>
                <p className="text-[10.5px] text-emerald-100">kcal / ngày</p>
              </div>
              <div className="rounded-2xl bg-white/10 p-3">
                <div className="flex items-center gap-1.5 text-[11px] text-sky-200">
                  <Droplets className="h-3.5 w-3.5" /> Nước uống
                </div>
                <p className="mt-1 text-lg font-extrabold text-sky-300">{metrics.waterLiters} L</p>
                <p className="text-[10.5px] text-slate-300">khuyến nghị / ngày</p>
              </div>
            </div>
          </div>

          {/* Macro Breakdown + Lộ trình ước tính */}
          <Card
            className="rounded-2xl border-slate-200/80 shadow-sm"
            title={
              <span className="flex items-center gap-2 font-bold text-slate-900 dark:text-white">
                <Utensils className="h-4 w-4 text-emerald-600" />
                Khuyến nghị dinh dưỡng (Macro hàng ngày) & Lộ trình
              </span>
            }
          >
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
              <div className="rounded-xl border border-emerald-200/80 bg-emerald-50/60 p-3.5 dark:border-emerald-500/25 dark:bg-emerald-500/10">
                <p className="text-xs font-bold text-emerald-700 dark:text-emerald-300">
                  Protein (Chất đạm · {Math.round(goalMeta.macroSplit.protein * 100)}%)
                </p>
                <p className="mt-1 text-2xl font-black text-slate-900 dark:text-white">
                  {metrics.proteinG}g
                </p>
                <Progress
                  percent={Math.round(goalMeta.macroSplit.protein * 100)}
                  showInfo={false}
                  size="small"
                  strokeColor="#10B981"
                />
                <p className="mt-1 text-[11px] text-slate-500">≈ {metrics.proteinG * 4} kcal/ngày</p>
              </div>

              <div className="rounded-xl border border-indigo-200/80 bg-indigo-50/60 p-3.5 dark:border-indigo-500/25 dark:bg-indigo-500/10">
                <p className="text-xs font-bold text-indigo-700 dark:text-indigo-300">
                  Carbs (Tinh bột · {Math.round(goalMeta.macroSplit.carb * 100)}%)
                </p>
                <p className="mt-1 text-2xl font-black text-slate-900 dark:text-white">
                  {metrics.carbG}g
                </p>
                <Progress
                  percent={Math.round(goalMeta.macroSplit.carb * 100)}
                  showInfo={false}
                  size="small"
                  strokeColor="#4F46E5"
                />
                <p className="mt-1 text-[11px] text-slate-500">≈ {metrics.carbG * 4} kcal/ngày</p>
              </div>

              <div className="rounded-xl border border-amber-200/80 bg-amber-50/60 p-3.5 dark:border-amber-500/25 dark:bg-amber-500/10">
                <p className="text-xs font-bold text-amber-700 dark:text-amber-300">
                  Fat (Chất béo tốt · {Math.round(goalMeta.macroSplit.fat * 100)}%)
                </p>
                <p className="mt-1 text-2xl font-black text-slate-900 dark:text-white">
                  {metrics.fatG}g
                </p>
                <Progress
                  percent={Math.round(goalMeta.macroSplit.fat * 100)}
                  showInfo={false}
                  size="small"
                  strokeColor="#F59E0B"
                />
                <p className="mt-1 text-[11px] text-slate-500">≈ {metrics.fatG * 9} kcal/ngày</p>
              </div>
            </div>

            <Alert
              type="info"
              showIcon
              className="mt-4 rounded-xl"
              icon={<Scale className="h-4 w-4" />}
              message={
                metrics.estWeeks > 0
                  ? `Ước tính đạt mục tiêu ${profile.targetWeightKg} kg (${metrics.diffKg > 0 ? '+' : ''}${metrics.diffKg} kg) sau khoảng ${metrics.estWeeks} tuần`
                  : `Chiến lược đề xuất: ${goalMeta.label} (~${goalMeta.sessionsPerWeek} buổi/tuần)`
              }
              description={goalMeta.tip}
            />

            <div className="mt-4 flex flex-wrap items-center justify-between gap-2 rounded-xl border border-emerald-200/80 bg-emerald-50/50 px-4 py-3 dark:border-emerald-500/25 dark:bg-emerald-500/10">
              <div className="text-xs text-slate-700 dark:text-slate-200">
                <p className="font-bold">Muốn nhận thực đơn Việt Nam chi tiết theo đúng {metrics.targetCalories} kcal?</p>
                <p className="text-[11px] text-slate-500 dark:text-slate-400">
                  Kết nối trực tiếp SportHub AI (BE) phân tích chỉ số cơ thể & gói tập của bạn.
                </p>
              </div>
              <Button
                type="primary"
                loading={aiNutritionLoading}
                icon={<Bot className="h-4 w-4" />}
                onClick={handleAskAiNutrition}
              >
                Nhờ AI lập thực đơn & lộ trình
              </Button>
            </div>

            {(aiNutritionLoading || aiNutritionAdvice) && (
              <div className="mt-3 rounded-xl border border-indigo-200/80 bg-white p-4 dark:border-indigo-500/30 dark:bg-[#141822]">
                <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                  <span className="flex items-center gap-1.5 text-xs font-bold text-indigo-700 dark:text-indigo-300">
                    <Sparkles className="h-3.5 w-3.5" /> Tư vấn cá nhân hóa từ SportHub AI
                  </span>
                  {aiNutritionAdvice && (
                    <Tag color={aiNutritionAdvice.live ? 'green' : 'blue'} className="m-0 text-[11px] font-semibold">
                      {aiNutritionAdvice.live ? 'Live AI · BE API' : 'Gợi ý nhanh'} · {aiNutritionAdvice.generatedAt}
                    </Tag>
                  )}
                </div>
                {aiNutritionLoading ? (
                  <div className="flex items-center gap-2 py-3 text-xs text-slate-500">
                    <Spin size="small" /> Đang tạo thực đơn và lộ trình từ máy chủ AI...
                  </div>
                ) : (
                  <div className="prose prose-sm max-w-none text-xs leading-relaxed text-slate-700 dark:prose-invert dark:text-slate-200">
                    <ReactMarkdown>{aiNutritionAdvice.answer}</ReactMarkdown>
                  </div>
                )}
              </div>
            )}
          </Card>
        </div>
      </div>

      {/* GỢI Ý GÓI THÀNH VIÊN PHÙ HỢP */}
      <Card
        className="mb-6 rounded-2xl border-slate-200/80 shadow-sm"
        title={
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="flex items-center gap-2 font-bold text-slate-900 dark:text-white">
              <Sparkles className="h-5 w-5 text-indigo-600" />
              Gói thành viên đề xuất cho mục tiêu "{goalMeta.label}"
            </span>
            <Button size="small" type="link" onClick={() => navigate('/member/packages')}>
              Xem toàn bộ gói <ArrowRight className="ml-1 inline h-3.5 w-3.5" />
            </Button>
          </div>
        }
      >
        {recommendedPackages.length === 0 ? (
          <Empty description="Hiện chưa có gói thành viên nào đang mở bán." />
        ) : (
          <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
            {recommendedPackages.map((pkg, idx) => {
              const isBest = idx === 0;
              return (
                <div
                  key={pkg.id}
                  className={`flex flex-col justify-between rounded-2xl border-2 p-5 transition ${
                    isBest
                      ? 'border-indigo-500 bg-indigo-50/40 shadow-sm dark:border-indigo-400 dark:bg-indigo-500/10'
                      : 'border-slate-200 bg-white dark:border-[#242938] dark:bg-[#141822]'
                  }`}
                >
                  <div>
                    <div className="mb-2 flex items-center justify-between gap-2">
                      <Tag color={isBest ? 'purple' : 'blue'} className="m-0 font-bold">
                        {isBest ? 'Phù hợp nhất' : `Gợi ý #${idx + 1}`} · {pkg.matchScore}%
                      </Tag>
                      <span className="text-xs font-semibold text-slate-500">
                        ~{formatVND(pkg.pricePerDay)}/ngày
                      </span>
                    </div>
                    <h4 className="text-lg font-extrabold text-slate-900 dark:text-white">
                      {pkg.name}
                    </h4>
                    <p className="mt-1 text-2xl font-black text-emerald-600 dark:text-emerald-400">
                      {formatVND(pkg.price)}
                    </p>
                    <p className="mt-0.5 text-xs text-slate-500">
                      {termLabel(pkg)} ·{' '}
                      {classLabel(pkg.maxClassesPerWeek, pkg)}
                    </p>
                    <ul className="mt-3 space-y-1.5 text-xs text-slate-700 dark:text-slate-300">
                      {pkg.reasons.map((reason) => (
                        <li key={reason} className="flex items-start gap-1.5">
                          <CheckCircle2 className="mt-0.5 h-3.5 w-3.5 shrink-0 text-emerald-500" />
                          <span>{reason}</span>
                        </li>
                      ))}
                    </ul>
                  </div>

                  <Button
                    type={isBest ? 'primary' : 'default'}
                    block
                    className="mt-4 font-bold"
                    onClick={() => {
                      if (hasActivePackage) {
                        navigate('/member/packages');
                        return;
                      }
                      setCheckoutPkgId(pkg.id);
                      setCheckoutOpen(true);
                    }}
                  >
                    {hasActivePackage ? 'Xem / Gia hạn gói' : 'Đăng ký gói này ngay'}
                  </Button>
                </div>
              );
            })}
          </div>
        )}
      </Card>

      {/* GỢI Ý LỚP HỌC ĐANG MỞ PHÙ HỢP */}
      <Card
        className="rounded-2xl border-slate-200/80 shadow-sm"
        title={
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="flex items-center gap-2 font-bold text-slate-900 dark:text-white">
              <CalendarDays className="h-5 w-5 text-emerald-600" />
              Lớp học đang mở phù hợp thể trạng của bạn
            </span>
            <Button size="small" type="link" onClick={() => navigate('/member/classes')}>
              Khám phá tất cả lớp <ArrowRight className="ml-1 inline h-3.5 w-3.5" />
            </Button>
          </div>
        }
      >
        {recommendedClasses.length === 0 ? (
          <Empty description="Hiện chưa có lớp học sắp diễn ra còn chỗ trống." />
        ) : (
          <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
            {recommendedClasses.map((cls) => (
              <div
                key={cls.id}
                className="flex flex-col justify-between gap-3 rounded-2xl border border-slate-200 bg-white p-4 dark:border-[#242938] dark:bg-[#141822] sm:flex-row sm:items-center"
              >
                <div className="space-y-1">
                  <div className="flex flex-wrap items-center gap-1.5">
                    <Tag color="cyan" className="m-0 font-semibold">
                      {cls.sportName || 'Bộ môn'}
                    </Tag>
                    {cls.matchedGoal && (
                      <Tag color="green" className="m-0 text-[11px] font-semibold">
                        Khớp mục tiêu
                      </Tag>
                    )}
                    <Tag color="blue" className="m-0 text-[11px]">
                      Còn {cls.capacity - cls.enrolled}/{cls.capacity} chỗ
                    </Tag>
                  </div>
                  <h4 className="text-base font-bold text-slate-900 dark:text-white">{cls.name}</h4>
                  <p className="flex items-center gap-1.5 text-xs text-slate-600 dark:text-slate-300">
                    <Clock className="h-3.5 w-3.5 text-sky-500" />
                    {cls.dayOfWeek}
                    {cls.sessionDate ? ` · ${cls.sessionDate}` : ''} ({cls.startTime}–{cls.endTime}) · {cls.roomName}
                  </p>
                  <p className="flex items-center gap-1.5 text-xs text-slate-500">
                    <UserCheck className="h-3.5 w-3.5 text-indigo-500" />
                    HLV: <strong>{cls.coachName}</strong>
                  </p>
                </div>

                <div className="shrink-0">
                  {cls.alreadyBooked ? (
                    <Tag color="green" className="m-0 px-3 py-1 font-bold">
                      Đã đăng ký
                    </Tag>
                  ) : (
                    <Button
                      type="primary"
                      loading={bookingClassId === cls.id}
                      disabled={gymOnly || !hasActivePackage}
                      onClick={() => handleQuickBook(cls)}
                    >
                      {gymOnly ? 'Gói không bao gồm lớp' : hasActivePackage ? 'Đặt lớp ngay' : 'Cần gói tập'}
                    </Button>
                  )}
                </div>
              </div>
            ))}
          </div>
        )}
      </Card>

      <OnlineCheckoutModal
        open={checkoutOpen}
        onClose={() => setCheckoutOpen(false)}
        preselectedPackageId={checkoutPkgId}
        purchaseOnly
      />
    </div>
  );
}
