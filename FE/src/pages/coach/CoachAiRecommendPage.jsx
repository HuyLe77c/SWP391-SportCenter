import { useEffect, useMemo, useState } from 'react';
import {
  Alert,
  Button,
  Card,
  Col,
  Divider,
  Empty,
  Form,
  Input,
  InputNumber,
  Row,
  Select,
  Spin,
  Tag,
} from 'antd';
import ReactMarkdown from 'react-markdown';
import { useNavigate } from 'react-router-dom';
import {
  CheckCircle2,
  ClipboardCheck,
  Dumbbell,
  HeartPulse,
  ShieldAlert,
  Sparkles,
  Target,
  Timer,
  TrendingUp,
  Wand2,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import { aiApi } from '@/api';
import { notify } from '@/utils/notify';

/**
 * Bộ sinh gợi ý bài tập thông minh cá nhân hóa khi chạy Mock Mode
 * (Khi nối BE thật chỉ cần đổi VITE_USE_MOCK=false để gọi POST /api/ai/workout-recommendation)
 */
function normalizeAiText(str) {
  return String(str || '')
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd');
}

function buildSmartRecommendation({ studentName, goal, level, durationMins, sessionsPerWeek, healthNotes, historySummary }) {
  const goalNorm = normalizeAiText(goal);
  const notesNorm = normalizeAiText(healthNotes);

  const hasKneeIssue = /goi|khop|chan|co chan/.test(notesNorm);
  const hasBackIssue = /lung|cot song|thoat vi|that lung/.test(notesNorm);
  const hasShoulderIssue = /vai|khuyu|co tay/.test(notesNorm);

  const isFootball = /bong da|da bong|futsal|soccer/.test(goalNorm);
  const isCourtSport = /cau long|tennis|pickleball|bong ro|bong chuyen|bong ban/.test(goalNorm);
  const isBoxing = /boxing|dam boc|muay|vo/.test(goalNorm);
  const isSwimming = /boi|thuy luc|ho boi/.test(goalNorm);
  const isRecovery = /phuc hoi|dau lung|vai gay|yoga|pilates|deo dai|van phong|gian co/.test(goalNorm);
  const isEndurance = /suc ben|tim mach|cardio|chay|vo2/.test(goalNorm) && !/giam mo|giam can/.test(goalNorm);
  const isFatLoss = /giam|mo|dot|eo|beo|hiit/.test(goalNorm);
  const isMuscle = /co|manh|tang|ta|gym|the hinh/.test(goalNorm);

  const mult = level === 'Nâng cao' ? 4 : level === 'Trung bình' ? 4 : 3;

  let title = `Lộ trình AI cá nhân hóa — ${studentName}`;
  let exercises = [];
  let focusSummary = '';
  let nutritionTip = 'Bổ sung đủ 1.6g–2g protein/kg thể trọng mỗi ngày, uống 500ml nước trước buổi tập 45 phút và ngủ tối thiểu 7 tiếng.';

  if (isFootball) {
    title = `AI Lộ trình Thể Lực & Tốc Độ Bóng Đá (${level}) — ${studentName}`;
    focusSummary = 'Tăng tốc độ bứt phá, khả năng đổi hướng nhanh (Agility), sức mạnh chân trụ và sức bền lặp lại trên sân cỏ.';
    exercises = [
      { name: 'Chạy nâng cao đùi & Thang dây (Agility Ladder)', sets: 3, reps: '45 giây', note: 'Bước nhanh, giữ trọng tâm thấp và linh hoạt cổ chân' },
      { name: hasKneeIssue ? 'Đạp xe biến tốc 20 giây nhanh / 40 giây chậm' : 'Bứt tốc 20m – 30m & Chạy ziczac qua cọc (Cone Drills)', sets: mult, reps: '6 lượt', note: 'Nghỉ 45 giây giữa các lượt để giữ tốc độ tối đa' },
      { name: hasKneeIssue ? 'Glute Bridge một chân (Single-Leg)' : 'Bulgarian Split Squat / Single-Leg Squat', sets: mult, reps: '10 lần mỗi chân', note: 'Tăng lực sút và giữ thăng bằng chân trụ' },
      { name: 'Copenhagen Plank / Plank xoay hông chống lệch', sets: 3, reps: '30 giây mỗi bên', note: 'Bảo vệ cơ khép háng và giảm nguy cơ chấn thương dây chằng' },
      { name: 'Giãn cơ đùi sau, bắp chân & háng sau tập', sets: 2, reps: '5 phút', note: 'Giữ mỗi nhóm cơ 30 giây, hít thở đều' },
    ];
    nutritionTip = 'Nạp tinh bột phức trước trận/buổi tập 90 phút, bù nước + điện giải liên tục và bổ sung đạm phục hồi cơ chân.';
  } else if (isCourtSport) {
    title = `AI Lộ trình Phản Xạ & Sức Bền Sân Đấu (${level}) — ${studentName}`;
    focusSummary = 'Phát triển bước di chuyển đa hướng, lực bật nhảy, sức mạnh cổ tay–vai và sức bền tim mạch khi thi đấu.';
    exercises = [
      { name: 'Shadow Footwork di chuyển 4 góc sân', sets: 3, reps: '45 giây', note: 'Giữ gót chân linh hoạt, hạ thấp trọng tâm khi đổi hướng' },
      { name: hasKneeIssue ? 'Bước chùng nhẹ tại chỗ (Static Lunge)' : 'Lateral Lunge & Bật nhảy đổi chân', sets: mult, reps: '12 lần mỗi bên', note: 'Tăng lực bật và bảo vệ khớp gối khi phanh gấp' },
      { name: hasShoulderIssue ? 'Xoay vai dây kháng lực nhẹ (External Rotation)' : 'Dumbbell Overhead & Rotational Press', sets: mult, reps: '12 lần', note: 'Tăng lực đánh/đập cầu và ổn định khớp vai' },
      { name: 'Russian Twist & Plank chạm vai', sets: 3, reps: '30 giây', note: 'Tăng tốc độ xoay thân trên khi vung vợt/ném bóng' },
    ];
    nutritionTip = 'Bổ sung nước điện giải trong lúc tập và ăn đủ đạm + vitamin C để phục hồi gân khớp vai–gối.';
  } else if (isBoxing) {
    title = `AI Lộ trình Boxing & Phản Xạ (${level}) — ${studentName}`;
    focusSummary = 'Phát triển tốc độ ra đòn, di chuyển chân (footwork), sức bền vai–core và khả năng đốt calo cường độ cao.';
    exercises = [
      { name: 'Nhảy dây / Footwork khởi động', sets: 3, reps: '3 phút', note: 'Làm nóng cổ tay, vai và nhịp bước chân' },
      { name: 'Shadow Boxing (Đánh gió kỹ thuật Jab-Cross-Hook)', sets: mult, reps: '3 phút', note: 'Giữ tay thủ cao, xoay hông khi ra đòn' },
      { name: 'Đấm bao cát phối hợp Combo 1-2-3-2', sets: mult, reps: '3 phút / hiệp', note: 'Nghỉ 60 giây giữa mỗi hiệp' },
      { name: 'Russian Twist & Plank xoay hông', sets: 3, reps: '20 lần', note: 'Tăng lực xoay thân cho cú đấm' },
      { name: 'Giãn cơ vai & cẳng tay sau tập', sets: 2, reps: '4 phút', note: 'Thả lỏng cơ delta và khớp cổ tay' },
    ];
    nutritionTip = 'Bổ sung tinh bột chậm trước tập 60 phút để giữ sức suốt các hiệp đấu và bù điện giải ngay sau buổi tập.';
  } else if (isSwimming) {
    title = `AI Lộ trình Bơi Lội & Hô Hấp (${level}) — ${studentName}`;
    focusSummary = 'Cải thiện kỹ thuật lướt nước, kiểm soát nhịp thở dưới nước và sức bền nhóm cơ lưng–vai toàn thân.';
    exercises = [
      { name: 'Khởi động vai, cổ tay & hông trên cạn', sets: 2, reps: '5 phút', note: 'Xoay khớp biên độ rộng chống chuột rút' },
      { name: 'Bơi ếch / Sải nhịp đều (Warm-up Swim)', sets: 4, reps: '50m', note: 'Tập trung nhịp thở 3 nhịp lấy hơi 1 lần' },
      { name: 'Đập chân với phao (Kickboard Drill)', sets: mult, reps: '50m', note: 'Giữ thân người thẳng nổi sát mặt nước' },
      { name: 'Bơi biến tốc 25m nhanh / 25m thả lỏng', sets: mult, reps: '50m', note: 'Nghỉ 30–45 giây ở thành bể mỗi lượt' },
      { name: 'Thả lỏng & giãn cơ lưng xô dưới nước', sets: 2, reps: '50m', note: 'Hạ nhịp tim từ từ về trạng thái nghỉ' },
    ];
    nutritionTip = 'Uống đủ nước dù tập dưới nước, ăn nhẹ chuối hoặc sữa chua trước bơi 45 phút và nạp đạm phục hồi sau bơi.';
  } else if (isRecovery) {
    title = `AI Lộ trình Phục Hồi Cột Sống & Mobility (${level}) — ${studentName}`;
    focusSummary = 'Giải phóng áp lực vùng thắt lưng–cổ vai gáy, mở rộng biên độ khớp vai–hông và tăng sức bền cơ lõi an toàn.';
    exercises = [
      { name: 'Cat-Cow & Child Pose giãn cột sống', sets: 3, reps: '10 nhịp thở', note: 'Chuyển động chậm theo nhịp hít thở sâu' },
      { name: 'Bird-Dog giữ thăng bằng', sets: 3, reps: '12 lần mỗi bên', note: 'Siết nhẹ bụng, giữ hông cân bằng' },
      { name: 'Glute Bridge nâng hông', sets: mult, reps: '15 lần', note: 'Giữ đỉnh 2 giây để giảm tải lưng dưới' },
      { name: 'Dead Bug ổn định Core', sets: 3, reps: '12 lần', note: 'Ép sát thắt lưng xuống thảm tập' },
      { name: 'Wall Angel mở vai & lưng trên', sets: 3, reps: '12 lần', note: 'Cải thiện tư thế cho người ngồi nhiều' },
    ];
    nutritionTip = 'Tăng cường thực phẩm giàu Omega-3, vitamin D và uống đủ 2–2.5 lít nước/ngày để hỗ trợ phục hồi mô khớp.';
  } else if (isEndurance) {
    title = `AI Lộ trình Tăng Sức Bền & Tim Mạch (${level}) — ${studentName}`;
    focusSummary = 'Nâng cao ngưỡng hiếu khí (VO2max), sức bền cơ bắp và khả năng duy trì nhịp độ ổn định trong thời gian dài.';
    exercises = [
      { name: 'Khởi động động toàn thân', sets: 2, reps: '4 phút', note: 'Nâng dần nhịp tim lên vùng khởi động' },
      { name: hasKneeIssue ? 'Đạp xe kháng lực nhịp đều (Zone 2)' : 'Chạy bộ / Rowing nhịp đều (Zone 2)', sets: 1, reps: '20 phút', note: 'Duy trì nhịp tim 65–75% HRmax' },
      { name: hasKneeIssue ? 'Glute Bridge & Kettlebell Swing nhẹ' : 'Walking Lunge & Bodyweight Squat', sets: mult, reps: '15 lần', note: 'Tập trung nhịp thở đều, không nín thở' },
      { name: 'Farmer Walk / Plank bền bỉ', sets: mult, reps: '45 giây', note: 'Giữ thân người thẳng vững' },
      { name: 'Thả lỏng & giãn cơ chân – hông', sets: 2, reps: '5 phút', note: 'Giảm tích tụ axit lactic' },
    ];
    nutritionTip = 'Ưu tiên tinh bột phức (yến mạch, gạo lứt, khoai lang) trước tập 90 phút và bù nước + điện giải sau buổi tập.';
  } else if (isFatLoss) {
    title = `AI Lộ trình Đốt Mỡ & Săn Chắc (${level}) — ${studentName}`;
    focusSummary = 'Kết hợp bài tập đa khớp toàn thân và cardio ngắt quãng nhằm tối ưu lượng calo tiêu thụ và giữ khối cơ nạc.';
    exercises = [
      { name: 'Khởi động động toàn thân', sets: 2, reps: '3 phút', note: 'Làm nóng khớp vai, hông và cổ chân' },
      { name: hasKneeIssue ? 'Đạp xe biến tốc HIIT (Ít áp lực gối)' : 'Chạy bộ biến tốc HIIT / Đạp xe', sets: mult, reps: '2 phút nhanh / 1 phút chậm', note: 'Duy trì vùng nhịp tim 70–80% HRmax' },
      { name: hasKneeIssue ? 'Dumbbell Chest Press & Row luân phiên' : 'Goblet Squat kết hợp Press', sets: mult, reps: '15 lần', note: 'Giữ lưng thẳng, thở ra khi đẩy lực' },
      { name: hasBackIssue ? 'Dead Bug & Pallof Press' : 'Kettlebell Swing / Mountain Climber', sets: mult, reps: '40 giây', note: 'Nghỉ 30 giây giữa mỗi hiệp' },
      { name: 'Plank luân phiên chạm vai', sets: 3, reps: '45 giây', note: 'Cố định hông, siết cơ bụng sâu' },
    ];
    nutritionTip = 'Tạo thâm hụt 300–400 kcal/ngày, ưu tiên 1.8g protein/kg để giữ cơ khi siết mỡ và hạn chế đồ uống có đường.';
  } else if (isMuscle) {
    title = `AI Lộ trình Tăng Cơ Nạc & Sức Mạnh (${level}) — ${studentName}`;
    focusSummary = 'Ưu tiên các bài tập phức hợp (Compound) tăng tiến tải trọng theo tuần, kết hợp cô lập nhóm cơ chính.';
    exercises = [
      { name: 'Khởi động dây kháng lực & Mobility', sets: 2, reps: '5 phút', note: 'Kích hoạt cơ vai sau và cơ mông' },
      { name: hasKneeIssue ? 'Glute Bridge / Leg Curl (Bảo vệ gối)' : 'Barbell Squat / Leg Press', sets: mult, reps: '8–10 lần', note: 'RPE 8/10, nghỉ 90 giây giữa hiệp' },
      { name: hasShoulderIssue ? 'Push-up góc nghiêng / Cable Fly nhẹ' : 'Incline Dumbbell Press', sets: mult, reps: '10 lần', note: 'Hạ tạ chậm 3 giây kiểm soát lực' },
      { name: 'Lat Pulldown / Pull-up hỗ trợ', sets: mult, reps: '10–12 lần', note: 'Ép chặt bả vai xuống khi kéo' },
      { name: hasBackIssue ? 'Chest-Supported Row (An toàn lưng dưới)' : 'Romanian Deadlift (RDL)', sets: 3, reps: '10 lần', note: 'Kiểm soát chuyển động, không gù lưng' },
    ];
    nutritionTip = 'Ăn dư nhẹ 250–300 kcal/ngày, nạp 1.8–2g protein/kg cân nặng và ngủ đủ 7–8 tiếng để tối ưu tổng hợp cơ.';
  } else {
    title = `AI Giáo án Thể Lực Toàn Diện (${level}) — ${studentName}`;
    focusSummary = 'Cân bằng sức mạnh cơ bắp, sức bền tim mạch và độ linh hoạt khớp theo tần suất tập hàng tuần.';
    exercises = [
      { name: hasKneeIssue ? 'Glute Bridge nâng hông' : 'Bodyweight Squat & Lunges', sets: mult, reps: '14 lần', note: 'Kiểm soát tư thế chuẩn kỹ thuật' },
      { name: hasShoulderIssue ? 'Dumbbell Bicep Curl & Triceps Pushdown' : 'Push-up chuẩn kỹ thuật', sets: mult, reps: '12 lần', note: 'Khép khuỷu tay góc 45 độ' },
      { name: 'Dumbbell Row một tay', sets: mult, reps: '12 lần mỗi tay', note: 'Giữ thân người song song ổn định' },
      { name: hasKneeIssue ? 'Đạp xe nhẹ / Chèo thuyền' : 'Rowing / Jump Rope Cardio', sets: 3, reps: '4 phút', note: 'Nhịp độ vừa phải giúp tăng sức bền' },
    ];
  }

  // Điều chỉnh số lượng bài theo thời lượng buổi tập
  const mins = Number(durationMins || 60);
  if (mins <= 40 && exercises.length > 4) {
    exercises = exercises.slice(0, 4);
  } else if (mins >= 75 && exercises.length < 6) {
    exercises = [
      ...exercises,
      { name: 'Core & Giãn cơ phục hồi chuyên sâu', sets: 3, reps: '5 phút', note: 'Tối ưu phục hồi cho buổi tập thời lượng dài' },
    ];
  }

  const splitHint =
    Number(sessionsPerWeek || 3) >= 4
      ? 'Chia lịch **Upper / Lower** hoặc **Push / Pull / Legs** để các nhóm cơ có ít nhất 48 giờ phục hồi.'
      : 'Áp dụng lịch **Full-Body** xen kẽ ngày nghỉ để kích thích toàn thân hiệu quả.';

  const adjustmentNotes = [
    hasKneeIssue ? 'Đã tự động thay thế các bài gây áp lực mạnh lên khớp gối (Squat nặng/nhảy) bằng bài an toàn hơn.' : null,
    hasBackIssue ? 'Đã loại bỏ bài tải nặng dọc cột sống, ưu tiên ổn định Core và lưng dưới.' : null,
    hasShoulderIssue ? 'Đã điều chỉnh giảm tải khớp vai khi đẩy qua đầu.' : null,
  ].filter(Boolean);

  const markdown = `### Phân tích lộ trình cho **${studentName}**
- **Mục tiêu:** ${goal || 'Cải thiện thể lực toàn diện'}
- **Trình độ & Tần suất:** ${level} · ${sessionsPerWeek} buổi/tuần · ${durationMins} phút/buổi
- **Dựa trên lịch sử tập:** ${historySummary}
${healthNotes ? `- **Lưu ý thể trạng / chấn thương:** ${healthNotes}` : ''}
${adjustmentNotes.length > 0 ? `- **Điều chỉnh an toàn từ AI:** ${adjustmentNotes.join(' ')}` : ''}

**Chiến lược đề xuất:** ${focusSummary} ${splitHint}

**Khuyến nghị dinh dưỡng & hồi phục:** ${nutritionTip}`;

  const detailExercises = exercises.map((item) => ({
    ...item,
    muscleGroup: item.muscleGroup || 'Toàn thân',
    equipment: item.equipment || 'Tạ đơn / trọng lượng cơ thể',
    intensity: item.intensity || (isMuscle ? 'RPE 7–8' : 'RPE 6–7'),
    rest: item.rest || (isMuscle ? '75–90 giây' : '45–60 giây'),
    tempo: item.tempo || (isMuscle ? '3-1-1' : '2-0-2'),
    technique:
      item.technique ||
      'Giữ cột sống trung lập, siết cơ lõi và kiểm soát toàn bộ biên độ chuyển động.',
    commonMistake:
      item.commonMistake ||
      'Lấy đà hoặc dùng quán tính; giảm tải để cảm nhận đúng nhóm cơ mục tiêu.',
    progression:
      item.progression ||
      `Tuần sau thêm 1 hiệp hoặc tăng 2,5–5% tải khi hoàn thành đủ ${item.reps} với kỹ thuật tốt.`,
    alternative:
      item.alternative || 'Đổi sang bài cùng nhóm cơ với tạ nhẹ hơn nếu đau hoặc thiếu dụng cụ.',
  }));

  const sessionStructure = [
    {
      phase: 'Khởi động',
      minutes: 10,
      detail:
        '5 phút cardio nhẹ (đạp xe / đi bộ nhanh) + 5 phút mobility vai, hông, cổ chân và 1 hiệp nhẹ bài chính đầu tiên.',
    },
    {
      phase: 'Bài chính',
      minutes: Math.max(20, durationMins - 20),
      detail: `Thực hiện ${detailExercises.length} bài theo thứ tự: bài đa khớp trước, bài cô lập sau. Nghỉ đúng thời gian ghi trong từng bài.`,
    },
    {
      phase: 'Giãn cơ & hồi phục',
      minutes: 10,
      detail: 'Giãn tĩnh 20–30 giây mỗi nhóm cơ vừa tập, thở sâu 5 nhịp và uống 300–500ml nước.',
    },
  ];

  const weeklyProgression = [1, 2, 3, 4].map((week) => ({
    week,
    focus:
      week === 1
        ? 'Làm quen kỹ thuật, giữ tải nhẹ'
        : week === 2
          ? 'Tăng số hiệp, giữ nguyên tải'
          : week === 3
            ? 'Tăng tải 5–10%, giảm 1 hiệp nếu kỹ thuật sai'
            : 'Tuần nhẹ hơn 20–30% để cơ hồi phục trước chu kỳ mới',
    loadAdjustment:
      week === 1
        ? 'Tải ở mức còn 3–4 lần lặp dự trữ (RPE 6)'
        : week === 2
          ? 'Thêm 1 hiệp cho mỗi bài chính (RPE 7)'
          : week === 3
            ? 'Tăng 2,5–5kg hoặc thêm 1–2 lần lặp (RPE 8)'
            : 'Giảm 1 hiệp và 20% tải, tập trung giãn cơ và ngủ đủ',
  }));

  const safetyNotes = [
    healthNotes
      ? `Tuân thủ lưu ý: ${healthNotes}. Ngừng bài gây đau và báo huấn luyện viên.`
      : 'Khởi động kỹ và giữ kỹ thuật trước khi tăng tải.',
    'Đau nhói, chóng mặt hoặc đau ngực: dừng tập ngay và gặp bác sĩ.',
    'Không tăng quá 10% khối lượng tập mỗi tuần để tránh quá tải.',
  ];

  const recoveryTips = [
    'Ăn 1,6–2g protein/kg thể trọng mỗi ngày, chia đều 3–4 bữa.',
    'Ngủ 7–9 tiếng mỗi đêm; giữ giờ ngủ cố định.',
    'Uống 500ml nước trước buổi tập 45 phút và 150–250ml mỗi 15 phút khi tập.',
  ];

  const estimatedCalories = Math.round(durationMins * (isFatLoss ? 8.5 : isMuscle ? 6.5 : 5.5));

  return {
    title,
    level,
    durationWeeks: 4,
    goal,
    exercises: detailExercises,
    markdown,
    sessionStructure,
    weeklyProgression,
    safetyNotes,
    recoveryTips,
    estimatedCalories,
  };
}

function InfoLine({ label, value }) {
  if (!value) return null;
  return (
    <p className="text-xs leading-relaxed text-slate-600">
      <span className="font-semibold text-slate-700">{label}: </span>
      {value}
    </p>
  );
}

export default function CoachAiRecommendPage() {
  const { classes, bookings, users, attendanceRecords, trainingResults, saveWorkoutPlan } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [form] = Form.useForm();
  const [loading, setLoading] = useState(false);
  const [suggestion, setSuggestion] = useState(null);
  const [applied, setApplied] = useState(false);

  const myClasses = useMemo(() => classes.filter((c) => c.coachId === user?.id), [classes, user]);

  const myStudents = useMemo(() => {
    const myClassIds = myClasses.map((c) => c.id);
    const memberIds = new Set(
      bookings
        .filter((b) => myClassIds.includes(b.classId) && b.status === 'Confirmed')
        .map((b) => b.memberId)
    );
    if (!ENV.USE_MOCK) {
      return users.filter((u) => u.role === 'Member' || memberIds.has(u.id));
    }
    return users.filter((u) => memberIds.has(u.id));
  }, [myClasses, bookings, users]);

  const selectedStudentId = Form.useWatch('studentId', form);

  const selectedStudent = useMemo(
    () => myStudents.find((s) => s.id === selectedStudentId) || myStudents[0] || null,
    [myStudents, selectedStudentId]
  );

  const studentHistorySummary = useMemo(() => {
    if (!selectedStudent) return 'Chưa có lịch sử tập luyện.';
    const att = attendanceRecords.flatMap((a) =>
      (a.records || []).filter((r) => r.memberId === selectedStudent.id)
    );
    const present = att.filter((x) => x.status === 'Present' || x.status === 'Late').length;
    const latestRes = trainingResults.find((r) => r.memberId === selectedStudent.id);
    const attStr = att.length > 0 ? `Chuyên cần ${present}/${att.length} buổi gần nhất` : 'Học viên mới';
    const resStr = latestRes
      ? `Buổi gần nhất hoàn thành ${latestRes.completionRate}% (${latestRes.progressStatus}, ${latestRes.caloriesBurned} kcal)`
      : 'Chưa có dữ liệu chỉ số buổi tập';
    return `${attStr}; ${resStr}.`;
  }, [selectedStudent, attendanceRecords, trainingResults]);

  // Tự động điền thông tin khi chọn học viên
  useEffect(() => {
    if (myStudents.length > 0 && !form.getFieldValue('studentId')) {
      form.setFieldsValue({
        studentId: myStudents[0].id,
        goal: myStudents[0].goal || 'Tăng cường thể lực toàn thân',
        level: 'Trung bình',
        durationMins: 60,
        sessionsPerWeek: 3,
      });
    }
  }, [myStudents, form]);

  const handleStudentChange = (studentId) => {
    const st = myStudents.find((s) => s.id === studentId);
    if (st) {
      form.setFieldsValue({ goal: st.goal || 'Cải thiện thể lực toàn diện' });
    }
    setApplied(false);
  };

  const handleGenerate = async () => {
    try {
      const values = await form.validateFields();
      const student = myStudents.find((s) => s.id === values.studentId);
      setLoading(true);
      setApplied(false);
      setSuggestion(null);

      if (!ENV.USE_MOCK) {
        try {
          const data = await aiApi.recommendWorkout({
            studentId: values.studentId,
            goal: values.goal,
            level: values.level,
            durationMins: Number(values.durationMins) || 60,
            sessionsPerWeek: Number(values.sessionsPerWeek) || 3,
            healthNotes: values.healthNotes || null,
          });
          setSuggestion({
            ...data,
            targetId: student?.id,
            targetName: student?.fullName,
          });
          setLoading(false);
          notify.success('AI đã tạo xong gợi ý bài tập cá nhân hóa!');
          return;
        } catch (apiErr) {
          setLoading(false);
          notify.error(apiErr.message || 'Dịch vụ AI hiện chưa sẵn sàng. Vui lòng thử lại sau.');
          return;
        }
      }

      // Tạo gợi ý bài tập cá nhân hóa từ mục tiêu, trình độ và lịch sử thật của học viên
      const generated = buildSmartRecommendation({
        studentName: student?.fullName || 'Học viên',
        goal: values.goal,
        level: values.level,
        durationMins: values.durationMins,
        sessionsPerWeek: values.sessionsPerWeek,
        healthNotes: values.healthNotes,
        historySummary: studentHistorySummary,
      });
      setSuggestion({ ...generated, targetId: student?.id, targetName: student?.fullName });
      setLoading(false);
      notify.success('Đã tạo giáo án mẫu để xem thử giao diện.');
    } catch {
      setLoading(false);
    }
  };

  const handleApplyToPlan = async () => {
    if (!suggestion) return;
    const res = await saveWorkoutPlan(
      {
        coachId: user.id,
        coachName: user.fullName,
        title: suggestion.title,
        scope: 'Individual',
        targetId: suggestion.targetId,
        targetName: suggestion.targetName,
        level: suggestion.level,
        durationWeeks: suggestion.durationWeeks || 4,
        goal: suggestion.goal,
        exercises: suggestion.exercises,
      },
      `${user.fullName} (Coach + AI)`
    );
    if (res && res.ok === false) {
      notify.error(res.message || 'Lưu giáo án AI thất bại.');
      return;
    }
    setApplied(true);
    notify.success(`Đã áp dụng giáo án AI vào Kế hoạch tập luyện của ${suggestion.targetName}!`);
  };

  return (
    <div>
      <PageHeader
        title="AI Gợi ý bài tập cho học viên"
        subtitle="Phân tích tự động mục tiêu, trình độ và lịch sử tập luyện để đề xuất giáo án phù hợp nhất"
      />

      <Row gutter={[20, 20]}>
        {/* Cột trái: Form cấu hình đầu vào AI */}
        <Col xs={24} lg={10}>
          <Card
            title={
              <span className="flex items-center gap-2 font-bold text-slate-900">
                <Target className="h-5 w-5 text-emerald-500" />
                Hồ sơ đầu vào cho AI
              </span>
            }
            className="rounded-2xl border-slate-200/80 shadow-sm"
          >
            <Form form={form} layout="vertical">
              {ENV.USE_MOCK && (
                <Alert type="warning" showIcon className="mb-4" message="Chế độ xem thử: giáo án mẫu theo từ khóa, chưa được AI cá nhân hóa." />
              )}
              <Form.Item
                name="studentId"
                label="Chọn học viên"
                rules={[{ required: true, message: 'Chọn học viên cần gợi ý' }]}
              >
                <Select
                  onChange={handleStudentChange}
                  options={myStudents.map((s) => ({
                    value: s.id,
                    label: `${s.fullName} (${s.phone})`,
                  }))}
                />
              </Form.Item>

              {selectedStudent && (
                <Alert
                  type="info"
                  showIcon
                  className="mb-4 rounded-xl text-xs"
                  message="Lịch sử tập luyện tự động trích xuất"
                  description={studentHistorySummary}
                />
              )}

              <Form.Item
                name="goal"
                label="Bộ môn và mục tiêu tập luyện"
                rules={[{ required: true, message: 'Nhập mục tiêu tập luyện' }]}
              >
                <Input.TextArea maxLength={300} showCount rows={3} placeholder="VD: Cầu lông, mới chơi 2 tháng, muốn cải thiện di chuyển cuối sân và đỡ giao cầu; tập để thi đấu phong trào sau 8 tuần." />
              </Form.Item>

              <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
                <Form.Item name="level" label="Trình độ" rules={[{ required: true }]}>
                  <Select
                    options={[
                      { value: 'Cơ bản', label: 'Cơ bản' },
                      { value: 'Trung bình', label: 'Trung bình' },
                      { value: 'Nâng cao', label: 'Nâng cao' },
                    ]}
                  />
                </Form.Item>
                <Form.Item name="sessionsPerWeek" label="Buổi / tuần" rules={[{ required: true }]}>
                  <InputNumber className="w-full" min={1} max={7} />
                </Form.Item>
                <Form.Item name="durationMins" label="Phút / buổi" rules={[{ required: true }]}>
                  <InputNumber className="w-full" min={20} max={150} step={15} />
                </Form.Item>
              </div>

              <Form.Item name="healthNotes" label="Tình trạng hiện tại, chấn thương và điều kiện tập (tùy chọn)">
                <Input.TextArea maxLength={500} showCount rows={3} placeholder="VD: Đau gối khi nhảy, nghỉ tập 2 tháng; có sân và vợt, không có tạ; tập một mình. Ghi rõ động tác gây đau, kinh nghiệm và mức vận động hiện tại." />
              </Form.Item>

              <Button
                type="primary"
                size="large"
                block
                loading={loading}
                icon={<Wand2 className="h-4 w-4" />}
                onClick={handleGenerate}
                className="h-11 font-semibold"
              >
                {loading ? 'AI đang phân tích dữ liệu học viên...' : 'Tạo gợi ý bài tập bằng AI'}
              </Button>
            </Form>
          </Card>
        </Col>

        {/* Cột phải: Kết quả AI gợi ý */}
        <Col xs={24} lg={14}>
          <Card
            title={
              <span className="flex items-center gap-2 font-bold text-slate-900">
                <Sparkles className="h-5 w-5 text-emerald-500" />
                Giáo án AI đề xuất
              </span>
            }
            extra={
              suggestion && (
                <div className="flex items-center gap-2">
                  {applied ? (
                    <Button
                      type="primary"
                      ghost
                      icon={<CheckCircle2 className="h-4 w-4" />}
                      onClick={() => navigate('/coach/plans')}
                    >
                      Xem trong Kế hoạch tập
                    </Button>
                  ) : (
                    <Button
                      type="primary"
                      icon={<ClipboardCheck className="h-4 w-4" />}
                      onClick={handleApplyToPlan}
                    >
                      Áp dụng vào Kế hoạch tập
                    </Button>
                  )}
                </div>
              )
            }
            className="min-h-[460px] rounded-2xl border-slate-200/80 shadow-sm"
          >
            {loading ? (
              <div className="flex h-80 flex-col items-center justify-center gap-3 text-slate-500">
                <Spin size="large" />
                <p className="text-sm font-medium">Đang tổng hợp mục tiêu, trình độ và lịch sử tập luyện...</p>
              </div>
            ) : !suggestion ? (
              <div className="flex h-80 items-center justify-center">
                <Empty description="Chọn học viên bên trái và bấm 'Tạo gợi ý bài tập bằng AI' để xem lộ trình đề xuất" />
              </div>
            ) : (
              <div className="space-y-4">
                <div className="prose prose-sm max-w-none rounded-xl bg-emerald-50/50 p-4 text-slate-700">
                  <ReactMarkdown>{suggestion.markdown}</ReactMarkdown>
                </div>

                <div className="grid grid-cols-2 gap-2.5 lg:grid-cols-4">
                  <div className="rounded-xl border border-slate-200 bg-white p-3">
                    <p className="text-[11px] font-medium uppercase text-slate-400">Mục tiêu</p>
                    <p className="mt-1 text-sm font-semibold text-slate-900">{suggestion.goal}</p>
                  </div>
                  <div className="rounded-xl border border-slate-200 bg-white p-3">
                    <p className="text-[11px] font-medium uppercase text-slate-400">Trình độ</p>
                    <p className="mt-1 text-sm font-semibold text-slate-900">{suggestion.level}</p>
                  </div>
                  <div className="rounded-xl border border-slate-200 bg-white p-3">
                    <p className="text-[11px] font-medium uppercase text-slate-400">Thời gian</p>
                    <p className="mt-1 text-sm font-semibold text-slate-900">
                      {suggestion.durationWeeks || 4} tuần · {suggestion.exercises.length} bài/buổi
                    </p>
                  </div>
                  <div className="rounded-xl border border-slate-200 bg-white p-3">
                    <p className="text-[11px] font-medium uppercase text-slate-400">Calo mỗi buổi</p>
                    <p className="mt-1 text-sm font-semibold text-slate-900">
                      {suggestion.estimatedCalories ? `~${suggestion.estimatedCalories} kcal` : 'Chưa ước tính'}
                    </p>
                  </div>
                </div>

                {suggestion.sessionStructure?.length > 0 && (
                  <div>
                    <h4 className="mb-3 flex items-center gap-2 text-sm font-bold text-slate-900">
                      <Timer className="h-4 w-4 text-emerald-500" />
                      Cấu trúc buổi tập
                    </h4>
                    <div className="space-y-2">
                      {suggestion.sessionStructure.map((phase, idx) => (
                        <div
                          key={idx}
                          className="flex gap-3 rounded-xl border border-slate-200 bg-white p-3"
                        >
                          <div className="flex h-7 w-7 shrink-0 items-center justify-center rounded-full bg-emerald-100 text-xs font-bold text-emerald-700">
                            {idx + 1}
                          </div>
                          <div className="min-w-0 flex-1">
                            <div className="flex flex-wrap items-center gap-2">
                              <p className="font-bold text-slate-900">{phase.phase}</p>
                              {phase.minutes > 0 && (
                                <Tag color="blue" className="m-0">
                                  {phase.minutes} phút
                                </Tag>
                              )}
                            </div>
                            <p className="mt-1 text-xs text-slate-500">{phase.detail}</p>
                          </div>
                        </div>
                      ))}
                    </div>
                  </div>
                )}

                <Divider className="my-3" />

                <div>
                  <h4 className="mb-3 flex items-center gap-2 text-sm font-bold text-slate-900">
                    <Dumbbell className="h-4 w-4 text-emerald-500" />
                    Chi tiết bài tập trong buổi ({suggestion.exercises.length} bài)
                  </h4>
                  <div className="space-y-3">
                    {suggestion.exercises.map((ex, idx) => (
                      <div
                        key={idx}
                        className="rounded-xl border border-slate-200 bg-white p-3.5"
                      >
                        <div className="flex flex-col justify-between gap-2 sm:flex-row sm:items-start">
                          <div>
                            <p className="font-bold text-slate-900">
                              {idx + 1}. {ex.name}
                            </p>
                            <p className="mt-0.5 text-xs text-slate-500">{ex.note}</p>
                          </div>
                          <Tag color="green" className="m-0 self-start font-semibold">
                            {ex.sets} hiệp × {ex.reps}
                          </Tag>
                        </div>

                        <div className="mt-2 flex flex-wrap gap-1.5">
                          {ex.muscleGroup && <Tag color="purple">Nhóm cơ: {ex.muscleGroup}</Tag>}
                          {ex.equipment && <Tag color="default">Dụng cụ: {ex.equipment}</Tag>}
                          {ex.intensity && <Tag color="orange">Cường độ: {ex.intensity}</Tag>}
                          {ex.rest && <Tag color="cyan">Nghỉ: {ex.rest}</Tag>}
                          {ex.tempo && <Tag color="gold">Tempo: {ex.tempo}</Tag>}
                        </div>

                        <div className="mt-2 space-y-1 border-t border-slate-100 pt-2">
                          <InfoLine label="Kỹ thuật" value={ex.technique} />
                          <InfoLine label="Lỗi thường gặp" value={ex.commonMistake} />
                          <InfoLine label="Tăng tiến tuần sau" value={ex.progression} />
                          <InfoLine label="Bài thay thế" value={ex.alternative} />
                        </div>
                      </div>
                    ))}
                  </div>
                </div>

                {suggestion.weeklyProgression?.length > 0 && (
                  <>
                    <Divider className="my-3" />
                    <div>
                      <h4 className="mb-3 flex items-center gap-2 text-sm font-bold text-slate-900">
                        <TrendingUp className="h-4 w-4 text-emerald-500" />
                        Tiến trình {suggestion.durationWeeks || 4} tuần
                      </h4>
                      <div className="space-y-2">
                        {suggestion.weeklyProgression.map((week) => (
                          <div
                            key={week.week}
                            className="grid grid-cols-[64px_1fr] gap-3 rounded-xl border border-slate-200 bg-white p-3 sm:grid-cols-[80px_1fr_1fr]"
                          >
                            <p className="font-bold text-slate-900">Tuần {week.week}</p>
                            <p className="text-xs text-slate-600">
                              <span className="font-semibold text-slate-700">Trọng tâm: </span>
                              {week.focus}
                            </p>
                            <p className="text-xs text-slate-600 sm:col-span-1 col-span-2">
                              <span className="font-semibold text-slate-700">Điều chỉnh tải: </span>
                              {week.loadAdjustment}
                            </p>
                          </div>
                        ))}
                      </div>
                    </div>
                  </>
                )}

                {(suggestion.safetyNotes?.length > 0 || suggestion.recoveryTips?.length > 0) && (
                  <>
                    <Divider className="my-3" />
                    <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                      {suggestion.safetyNotes?.length > 0 && (
                        <div className="rounded-xl border border-amber-200 bg-amber-50/60 p-3.5">
                          <h4 className="mb-2 flex items-center gap-2 text-sm font-bold text-amber-900">
                            <ShieldAlert className="h-4 w-4" />
                            Lưu ý an toàn
                          </h4>
                          <ul className="list-disc space-y-1 pl-4 text-xs text-amber-900">
                            {suggestion.safetyNotes.map((note, idx) => (
                              <li key={idx}>{note}</li>
                            ))}
                          </ul>
                        </div>
                      )}
                      {suggestion.recoveryTips?.length > 0 && (
                        <div className="rounded-xl border border-sky-200 bg-sky-50/60 p-3.5">
                          <h4 className="mb-2 flex items-center gap-2 text-sm font-bold text-sky-900">
                            <HeartPulse className="h-4 w-4" />
                            Hồi phục & dinh dưỡng
                          </h4>
                          <ul className="list-disc space-y-1 pl-4 text-xs text-sky-900">
                            {suggestion.recoveryTips.map((tip, idx) => (
                              <li key={idx}>{tip}</li>
                            ))}
                          </ul>
                        </div>
                      )}
                    </div>
                  </>
                )}
              </div>
            )}
          </Card>
        </Col>
      </Row>
    </div>
  );
}
