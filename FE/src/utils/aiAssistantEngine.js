import { classLabel, termLabel } from '@/utils/plan';
import dayjs from 'dayjs';
import { formatMembershipTime, formatDate, formatVND } from '@/utils/format';

export const QUICK_PROMPTS_MEMBER = [
  'Lịch tập tuần này của tôi gồm những lớp nào?',
  'Gói thành viên của tôi còn hạn đến khi nào?',
  'Cho tôi xem bảng giá các gói thành viên hiện tại',
  'Các lớp học nào đang còn chỗ trống?',
  'Kế hoạch tập luyện và nhận xét gần nhất của HLV cho tôi',
  'Gợi ý bài tập giảm mỡ an toàn trong 45 phút',
];

export const QUICK_PROMPTS_GENERAL = [
  'Cho tôi xem bảng giá các gói thành viên hiện tại',
  'Các lớp học nào đang còn chỗ trống?',
  'Giờ mở cửa và dịch vụ của trung tâm SportHub?',
  'Gợi ý bài tập giãn cơ 10 phút sau buổi tập',
];

export const QUICK_PROMPTS_UNSUBSCRIBED = [
  'Cho tôi xem bảng giá các gói thành viên hiện tại',
  'Các lớp học nào đang còn chỗ trống?',
  'Giờ mở cửa và dịch vụ của trung tâm SportHub?',
];

export const MEMBERSHIP_REMINDER_NOTE =
  '\n\n---\n💡 **Nhắc nhở:** Tài khoản của bạn hiện **chưa mua gói thành viên** (hoặc gói đã hết hạn). Hãy vào mục **Gói thành viên** để mua gói và mở khóa đầy đủ **AI tư vấn bài tập & đặt lớp học** nhé!';

function normalizeText(str) {
  return String(str || '')
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/đ/g, 'd');
}

function hasAny(text, keywords) {
  return keywords.some((kw) => text.includes(kw));
}

export function buildContextAwareReply(question, ctx) {
  const q = normalizeText(question);
  const {
    member,
    myClasses = [],
    openClasses = [],
    activePackages = [],
    myPlans = [],
    latestResult = null,
    hasActivePackage = true,
  } = ctx;

  const withReminder = (reply) => (hasActivePackage ? reply : `${reply}${MEMBERSHIP_REMINDER_NOTE}`);

  if (!hasActivePackage) {
    // Khi hội viên chưa mua gói: chỉ cho phép hỏi thông tin chung (giá gói, lớp học, giờ mở cửa, trạng thái gói)
    if (hasAny(q, ['han', 'goi cua toi', 'goi tap cua toi', 'con bao nhieu ngay', 'het han', 'dang dung'])) {
      return withReminder(
        'Tài khoản hiện tại **chưa có gói thành viên đang hoạt động**. Bạn có thể xem bảng giá các gói tập đang mở bán hoặc đăng ký trực tuyến ngay tại mục **Gói thành viên** trên SportHub!'
      );
    }

    if (hasAny(q, ['bang gia', 'goi thanh vien', 'hoc phi', 'gia goi', 'tu van goi', 'chon goi', 'bao nhieu tien', 'mua goi', 'dang ky goi'])) {
      if (activePackages.length === 0) {
        return withReminder(
          'Hiện tại trung tâm chưa có gói thành viên nào đang mở bán. Bạn vui lòng liên hệ quầy lễ tân để được hỗ trợ nhé!'
        );
      }
      const lines = activePackages
        .map(
          (p) =>
            `- **${p.name}** — **${formatVND(p.price)}** (${termLabel(p)}, ${
              classLabel(p.maxClassesPerWeek, p)
            })${p.description ? `: ${p.description}` : ''}`
        )
        .join('\n');
      return withReminder(
        `### Các gói thành viên đang mở bán tại SportHub\n${lines}\n\nBạn có thể đăng ký trực tuyến qua **VietQR** tại mục **Gói thành viên** hoặc thanh toán tiền mặt tại quầy lễ tân.`
      );
    }

    if (hasAny(q, ['con cho', 'dang ky lop', 'lop nao', 'tim lop', 'lop hoc', 'co lop', 'danh sach lop'])) {
      if (openClasses.length === 0) {
        return withReminder(
          'Hiện tại tất cả các lớp học đều đã đủ sĩ số. Bạn vui lòng theo dõi thông báo mở lớp mới nhé!'
        );
      }
      const sportMatched = openClasses.filter((c) => q.includes(normalizeText(c.sportName || c.name)));
      const targetList = sportMatched.length > 0 ? sportMatched : openClasses;
      const lines = targetList
        .map(
          (c) =>
            `- **${c.name}** (${c.sportName} · ${c.dayOfWeek}, ${c.startTime}–${c.endTime}) — Còn **${
              c.capacity - c.enrolled
            }/${c.capacity} chỗ** · HLV ${c.coachName}`
        )
        .join('\n');
      return withReminder(
        `### ${sportMatched.length > 0 ? 'Các lớp phù hợp bộ môn bạn hỏi' : 'Danh sách lớp đang mở tại SportHub'}\n${lines}`
      );
    }

    if (hasAny(q, ['gio mo cua', 'dich vu', 'dia chi', 'o dau', 'lien he', 'may gio', 'sporthub'])) {
      return withReminder(
        `### Thông tin Trung tâm Thể thao SportHub\n- **Địa chỉ:** Đại học FPT University TP. Hồ Chí Minh\n- **Giờ mở cửa:** **05:30 – 22:00** tất cả các ngày trong tuần\n- **Dịch vụ nổi bật:** Khu Gym & CrossFit chuẩn quốc tế, Studio Yoga & Pilates, Boxing Ring, Hồ bơi 4 mùa, đo chỉ số InBody định kỳ và huấn luyện viên cá nhân 1-1.`
      );
    }

    return withReminder(
      `🔒 Tài khoản của bạn hiện **chưa mua gói thành viên** (hoặc gói đã hết hạn), nên **không thể sử dụng AI để tư vấn bài tập, giáo án, dinh dưỡng hay lịch tập cá nhân**.\n\nHiện tại bạn chỉ có thể hỏi các thông tin chung như:\n- **Bảng giá các gói thành viên**\n- **Danh sách các lớp học đang có tại trung tâm**\n- **Giờ mở cửa & dịch vụ của SportHub**`
    );
  }

  // 1. Lịch tập cá nhân
  if (hasAny(q, ['lich tap', 'lich hoc', 'tuan nay', 'hom nay tap', 'sap toi', 'da dat'])) {
    if (!member) {
      return 'Bạn vui lòng đăng nhập bằng tài khoản **Hội viên (Member)** để xem lịch tập cá nhân của mình nhé!';
    }
    if (myClasses.length === 0) {
      return `Hiện tại **${member.fullName}** chưa đăng ký lớp học nào trong tuần này.\n\nBạn có thể vào mục **Đăng ký lớp học** trên thanh menu trái để chọn lớp phù hợp nhé!`;
    }
    const lines = myClasses
      .map(
        (c) =>
          `- **${c.name}** (${c.sportName}): ${c.dayOfWeek} · **${c.startTime}–${c.endTime}** tại *${c.roomName}* (HLV: ${c.coachName})`
      )
      .join('\n');
    return `### Lịch tập tuần này của ${member.fullName}\nBạn đang có **${myClasses.length} lớp học** đã xác nhận:\n${lines}\n\nNhớ đến sớm trước 10 phút để khởi động và check-in tại quầy lễ tân nhé!`;
  }

  // 2. Hạn sử dụng gói thành viên hiện tại
  if (hasAny(q, ['han', 'goi cua toi', 'goi tap cua toi', 'con bao nhieu ngay', 'het han', 'dang dung'])) {
    if (!member?.membershipPackage && !member?.membershipExpiry) {
      return 'Tài khoản hiện tại chưa gắn gói thành viên. Bạn có thể xem bảng giá các gói tập đang mở bán hoặc đăng ký trực tuyến ngay trên SportHub!';
    }
    const daysLeft = member?.membershipExpiry
      ? Math.ceil(dayjs(member.membershipExpiry).diff(dayjs(), 'day', true))
      : null;
    return `### Thông tin gói thành viên hiện tại\n- **Hội viên:** ${member.fullName}\n- **Gói đang sử dụng:** ${member.membershipPackage || 'Chưa đăng ký'}\n- **Ngày hết hạn:** **${formatMembershipTime(member.membershipExpiry)}** ${
      daysLeft !== null
        ? dayjs(member.membershipExpiry).isAfter(dayjs())
          ? `(còn **${daysLeft} ngày**)`
          : '(đã hết hạn — vui lòng gia hạn)'
        : ''
    }\n\nBạn có thể gia hạn trực tuyến qua **Quét mã VietQR** ngay tại mục **Lịch sử thanh toán → Đăng ký / Gia hạn gói online** hoặc thanh toán tiền mặt tại quầy lễ tân.`;
  }

  // 3. Bảng giá & tư vấn chọn gói
  if (hasAny(q, ['bang gia', 'goi thanh vien', 'hoc phi', 'gia goi', 'tu van goi', 'chon goi', 'bao nhieu tien'])) {
    if (activePackages.length === 0) {
      return 'Hiện tại trung tâm chưa có gói thành viên nào đang mở bán. Bạn vui lòng liên hệ quầy lễ tân để được hỗ trợ nhé!';
    }
    const lines = activePackages
      .map(
        (p) =>
          `- **${p.name}** — **${formatVND(p.price)}** (${termLabel(p)} · Bậc ${p.priority ?? 1}, ${
            classLabel(p.maxClassesPerWeek, p)
          })${p.description ? `: ${p.description}` : ''}`
      )
      .join('\n');
    return `### Các gói thành viên đang mở bán tại SportHub\n${lines}\n\n*Gợi ý chọn nhanh:* Nếu bạn tập dưới 3 buổi/tuần hãy chọn gói ngắn hạn; nếu tập đều 4–6 buổi/tuần, gói dài hạn sẽ tiết kiệm chi phí hơn nhiều. Bạn có thể đăng ký trực tuyến qua **VietQR** hoặc tại quầy lễ tân.`;
  }

  // 4. Giờ mở cửa & dịch vụ
  if (hasAny(q, ['gio mo cua', 'dich vu', 'dia chi', 'o dau', 'lien he', 'may gio'])) {
    return `### Thông tin Trung tâm Thể thao SportHub\n- **Địa chỉ:** Đại học FPT University TP. Hồ Chí Minh\n- **Giờ mở cửa:** **05:30 – 22:00** tất cả các ngày trong tuần\n- **Dịch vụ nổi bật:** Khu Gym & CrossFit chuẩn quốc tế, Studio Yoga & Pilates, Boxing Ring, Hồ bơi 4 mùa, đo chỉ số InBody định kỳ và huấn luyện viên cá nhân 1-1.`;
  }

  // 5. Lớp học còn chỗ (có lọc theo bộ môn nếu câu hỏi nhắc tên môn)
  if (hasAny(q, ['con cho', 'dang ky lop', 'lop nao', 'tim lop', 'lop hoc'])) {
    if (openClasses.length === 0) {
      return 'Hiện tại tất cả các lớp học đều đã đủ sĩ số. Bạn vui lòng theo dõi thông báo mở lớp mới nhé!';
    }
    const sportMatched = openClasses.filter((c) => q.includes(normalizeText(c.sportName || c.name)));
    const targetList = sportMatched.length > 0 ? sportMatched : openClasses;
    const lines = targetList
      .map(
        (c) =>
          `- **${c.name}** (${c.sportName} · ${c.dayOfWeek}, ${c.startTime}–${c.endTime}) — Còn **${
            c.capacity - c.enrolled
          }/${c.capacity} chỗ** · HLV ${c.coachName}`
      )
      .join('\n');
    return `### ${sportMatched.length > 0 ? 'Các lớp phù hợp bộ môn bạn hỏi' : 'Danh sách lớp đang còn chỗ trống'}\n${lines}\n\nBạn có thể vào mục **Đăng ký lớp học** để giữ chỗ chỉ với 1 click!`;
  }

  // 6. Kế hoạch & nhận xét HLV
  if (hasAny(q, ['ke hoach', 'giao an', 'nhan xet', 'danh gia', 'hlv', 'huan luyen vien'])) {
    const planText =
      myPlans.length > 0
        ? myPlans
            .map(
              (p) =>
                `- **${p.title}** (${p.level}, ${p.durationWeeks} tuần — ${p.exercises?.length || 0} bài tập)`
            )
            .join('\n')
        : '- Hiện chưa có kế hoạch tập riêng nào được gán.';
    const resText = latestResult
      ? `\n\n**Nhận xét gần nhất (${formatDate(latestResult.date)} — HLV ${latestResult.coachName}):**\n> "${latestResult.feedback}" *(Tiến độ: ${latestResult.progressStatus}, Hoàn thành ${latestResult.completionRate}%)*`
      : '';
    return `### Kế hoạch tập & Đánh giá từ HLV\n${planText}${resText}`;
  }

  // 7. Mục tiêu Giảm mỡ / Giảm cân
  if (hasAny(q, ['giam mo', 'giam can', 'dot mo', 'eo thon', 'beo', 'hiit'])) {
    const cardioClasses = openClasses.filter((c) =>
      hasAny(normalizeText(`${c.sportName} ${c.name}`), ['boxing', 'cardio', 'hiit', 'boi', 'gym'])
    );
    const classSuggest =
      cardioClasses.length > 0
        ? `\n\n**Lớp tại SportHub phù hợp mục tiêu giảm mỡ:**\n${cardioClasses
            .slice(0, 3)
            .map((c) => `- **${c.name}** (${c.dayOfWeek} · ${c.startTime}–${c.endTime}, còn ${c.capacity - c.enrolled} chỗ)`)
            .join('\n')}`
        : '';
    return `### Gợi ý tập luyện mục tiêu **Giảm mỡ & Đốt calo**\n1. **Khởi động (5 phút):** Xoay khớp + Jumping Jacks nhẹ.\n2. **Sức mạnh toàn thân (20 phút):** Goblet Squat (3×15), Push-up (3×12), Dumbbell Row (3×12) — nghỉ 45 giây/hiệp.\n3. **Đốt mỡ HIIT (15 phút):** 30 giây chạy/đạp xe nhanh + 30 giây chậm (lặp 10–12 vòng).\n4. **Siết Core & Thả lỏng (5 phút):** Plank 3×45 giây + giãn cơ.\n\n**Dinh dưỡng đi kèm:** Tạo thâm hụt 300–400 kcal/ngày, ưu tiên ức gà/cá/trứng/rau xanh, hạn chế đồ uống có đường.${classSuggest}`;
  }

  // 8. Mục tiêu Tăng cơ / Tăng cân / Thể hình
  if (hasAny(q, ['tang co', 'tang can', 'the hinh', 'co bap', 'tap ta', 'bulking', 'suc manh'])) {
    return `### Gợi ý tập luyện mục tiêu **Tăng cơ & Sức mạnh**\n1. **Bài tập chính (Compound — 30 phút):**\n   - **Squat / Leg Press:** 4 hiệp × 8–10 lần\n   - **Incline Dumbbell Press:** 4 hiệp × 8–10 lần\n   - **Lat Pulldown / Kéo xô:** 4 hiệp × 10–12 lần\n2. **Bài bổ trợ (15 phút):**\n   - **Romanian Deadlift (RDL):** 3 hiệp × 10 lần\n   - **Plank / Hanging Knee Raise:** 3 hiệp × 12–15 lần\n\n**Nguyên tắc vàng:** Tăng nhẹ mức tạ mỗi 1–2 tuần, nghỉ 90 giây giữa các hiệp nặng, ăn dư nhẹ 250–300 kcal/ngày với **1.8g protein/kg cân nặng** và ngủ đủ 7–8 tiếng.`;
  }

  // 9. Mục tiêu Sức bền / Tim mạch / Chạy bộ / Bơi lội
  if (hasAny(q, ['suc ben', 'tim mach', 'cardio', 'chay bo', 'the luc', 'boi'])) {
    return `### Gợi ý tập luyện mục tiêu **Tăng sức bền & Tim mạch**\n1. **Zone 2 Cardio (25–30 phút):** Chạy bộ, đạp xe hoặc bơi ở nhịp độ đều (còn nói chuyện được thành câu, ~65–70% nhịp tim tối đa).\n2. **Bổ trợ sức bền cơ (15 phút):** Walking Lunge (3×12 mỗi chân), Kettlebell Swing (3×15), Mountain Climber (3×30 giây).\n3. **Thở hồi phục (5 phút):** Giãn bắp chân, đùi sau và điều hòa nhịp thở.\n\n*Mẹo:* Kết hợp 2 buổi Zone 2 + 1 buổi biến tốc/tuần sẽ giúp cải thiện VO2max rõ rệt sau 4 tuần.`;
  }

  // 10. Giãn cơ / Đau lưng / Phục hồi / Yoga
  if (hasAny(q, ['gian co', 'phuc hoi', 'dau lung', 'vai gay', 'yoga', 'pilates', 'deo dai', 'van phong'])) {
    return `### Chuỗi 10 phút giãn cơ & phục hồi cột sống\n1. **Child's Pose (Tư thế em bé):** Giữ 60 giây — thả lỏng lưng dưới và vai.\n2. **Cat-Cow (Mèo - Bò):** 10 nhịp chậm theo hơi thở — giải phóng áp lực cột sống.\n3. **Hip Flexor Stretch (Giãn cơ gập hông):** 45 giây mỗi bên — giảm căng cứng khi ngồi nhiều hoặc sau Squat.\n4. **Hamstring Stretch (Giãn đùi sau):** 45 giây mỗi bên — giữ lưng thẳng.\n5. **Chest Opener (Mở ngực & vai):** 40 giây — cải thiện gù vai.\n\n*Mẹo:* Uống 300–500ml nước ấm và hít thở sâu chậm trong suốt quá trình giãn cơ.`;
  }

  // 11. Dinh dưỡng / Chế độ ăn
  if (hasAny(q, ['dinh duong', 'an uong', 'thuc don', 'protein', 'calo', 'uong nuoc', 'bua an'])) {
    return `### Hướng dẫn Dinh dưỡng Tập luyện Cơ bản\n- **Trước tập 60–90 phút:** Ăn nhẹ tinh bột hấp thu chậm + ít đạm (VD: yến mạch + chuối, hoặc 1 lát bánh mì nguyên cám + trứng).\n- **Trong khi tập:** Uống 400–600ml nước lọc chia từng ngụm nhỏ.\n- **Sau tập trong 60 phút:** Bổ sung **20–30g protein** (thịt nạc, cá, trứng, sữa whey) kèm tinh bột để phục hồi cơ.\n- **Tùy mục tiêu:** Giảm mỡ thì ăn thâm hụt 300–400 kcal/ngày; tăng cơ thì ăn dư nhẹ 250–300 kcal/ngày.`;
  }

  // 12. Fallback có ngữ cảnh (nhắc lại đúng câu hỏi người dùng)
  return `Mình đã nhận câu hỏi: *"${question}"*.\n\nHiện mình có thể trả lời chính xác theo dữ liệu thật của SportHub về:\n- **Lịch tập tuần này** & **các lớp đang còn chỗ**\n- **Hạn gói thành viên của bạn** & **bảng giá các gói**\n- **Giáo án & nhận xét của HLV**\n- **Gợi ý bài tập theo mục tiêu** (*giảm mỡ*, *tăng cơ*, *tăng sức bền*, *giãn cơ/đau lưng*, *dinh dưỡng*)\n\nBạn thử viết rõ hơn mục tiêu hoặc bấm một câu hỏi gợi ý bên dưới nhé!`;
}
