import dayjs from 'dayjs';
import { formatDate, formatVND } from '@/utils/format';

export const QUICK_PROMPTS_MEMBER = [
  'Lịch tập tuần này của tôi gồm những lớp nào?',
  'Gói thành viên của tôi còn hạn đến khi nào?',
  'Cho tôi xem bảng giá các gói thành viên hiện tại',
  'Các lớp học nào đang còn chỗ trống?',
  'Kế hoạch tập luyện và nhận xét gần nhất của HLV cho tôi',
  'Gợi ý bài tập giãn cơ 10 phút sau buổi tập',
];

export const QUICK_PROMPTS_GENERAL = [
  'Cho tôi xem bảng giá các gói thành viên hiện tại',
  'Các lớp học nào đang còn chỗ trống?',
  'Giờ mở cửa và dịch vụ của trung tâm SportHub?',
  'Gợi ý bài tập giãn cơ 10 phút sau buổi tập',
];

export function buildContextAwareReply(question, ctx) {
  const q = (question || '').toLowerCase();
  const { member, myClasses = [], openClasses = [], activePackages = [], myPlans = [], latestResult = null } = ctx;

  if (q.includes('lịch tập') || q.includes('lịch học') || q.includes('tuần này')) {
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

  if (q.includes('hạn') || q.includes('gói của tôi') || q.includes('gói tập của tôi')) {
    if (!member?.membershipPackage && !member?.membershipExpiry) {
      return 'Tài khoản hiện tại chưa gắn gói thành viên. Bạn có thể xem bảng giá các gói tập đang mở bán hoặc đăng ký trực tuyến ngay trên SportHub!';
    }
    const daysLeft = member?.membershipExpiry
      ? dayjs(member.membershipExpiry).diff(dayjs(), 'day')
      : null;
    return `### Thông tin gói thành viên hiện tại\n- **Hội viên:** ${member.fullName}\n- **Gói đang sử dụng:** ${member.membershipPackage || 'Chưa đăng ký'}\n- **Ngày hết hạn:** **${formatDate(member.membershipExpiry)}** ${
      daysLeft !== null
        ? daysLeft >= 0
          ? `(còn **${daysLeft} ngày**)`
          : '(đã hết hạn — vui lòng gia hạn)'
        : ''
    }\n\nBạn có thể gia hạn trực tuyến qua **Quét mã VietQR** ngay tại mục **Lịch sử thanh toán → Đăng ký / Gia hạn gói online** hoặc thanh toán tiền mặt tại quầy lễ tân.`;
  }

  if (q.includes('bảng giá') || q.includes('gói thành viên') || q.includes('học phí')) {
    const lines = activePackages
      .map(
        (p) =>
          `- **${p.name}** — **${formatVND(p.price)}** (${p.durationDays} ngày, ${
            p.maxClassesPerWeek >= 99 ? 'không giới hạn lớp/tuần' : `tối đa ${p.maxClassesPerWeek} lớp/tuần`
          }): ${p.description}`
      )
      .join('\n');
    return `### Các gói thành viên đang mở bán tại SportHub\n${lines}\n\nHội viên có thể đăng ký & thanh toán trực tuyến qua **Quét mã VietQR** hoặc thanh toán tiền mặt trực tiếp tại quầy lễ tân.`;
  }

  if (q.includes('giờ mở cửa') || q.includes('dịch vụ') || q.includes('địa chỉ')) {
    return `### Thông tin Trung tâm Thể thao SportHub\n- **Địa chỉ:** Đại học FPT University TP. Hồ Chí Minh\n- **Giờ mở cửa:** **05:30 – 22:00** tất cả các ngày trong tuần\n- **Dịch vụ nổi bật:** Khu Gym & CrossFit chuẩn quốc tế, Studio Yoga & Pilates, Boxing Ring, Hồ bơi 4 mùa, đo chỉ số InBody định kỳ và huấn luyện viên cá nhân 1-1.`;
  }

  if (q.includes('còn chỗ') || q.includes('đăng ký lớp') || q.includes('lớp nào')) {
    if (openClasses.length === 0) {
      return 'Hiện tại tất cả các lớp học đều đã đủ sĩ số. Bạn vui lòng theo dõi thông báo mở lớp mới nhé!';
    }
    const lines = openClasses
      .map(
        (c) =>
          `- **${c.name}** (${c.dayOfWeek}, ${c.startTime}–${c.endTime}) — Còn **${
            c.capacity - c.enrolled
          }/${c.capacity} chỗ** · HLV ${c.coachName}`
      )
      .join('\n');
    return `### Danh sách lớp đang còn chỗ trống\n${lines}\n\nBạn có thể vào mục **Đăng ký lớp học** để giữ chỗ chỉ với 1 click!`;
  }

  if (q.includes('kế hoạch') || q.includes('nhận xét') || q.includes('hlv') || q.includes('huấn luyện')) {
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

  if (q.includes('giãn cơ') || q.includes('bài tập') || q.includes('giảm mỡ') || q.includes('tăng cơ')) {
    return `### Gợi ý chuỗi 10 phút giãn cơ & phục hồi\n1. **Child's Pose (Tư thế em bé):** Giữ 60 giây — thả lỏng lưng dưới và vai.\n2. **Hip Flexor Stretch (Giãn cơ gập hông):** 45 giây mỗi bên — giảm căng cứng sau Squat/Chạy bộ.\n3. **Hamstring Stretch (Giãn đùi sau):** 45 giây mỗi bên — giữ lưng thẳng, thở sâu.\n4. **Chest Opener (Mở ngực & vai):** 40 giây — cải thiện tư thế.\n5. **Hít thở cơ hoành (Box Breathing):** 2 phút — hạ nhịp tim ổn định.\n\n*Mẹo:* Uống 300–500ml nước và bổ sung protein trong vòng 60 phút sau tập!`;
  }

  return `Xin chào${member?.fullName ? ` **${member.fullName}**` : ''}! Mình là **Trợ lý AI SportHub**.\n\nMình có thể hỗ trợ tra cứu tức thì:\n- **Lịch tập tuần này** & các lớp đang còn chỗ\n- **Bảng giá & hạn sử dụng gói thành viên**\n- **Kế hoạch tập luyện, bài tập & dịch vụ trung tâm**\n\nHãy bấm nhanh một gợi ý hoặc gõ câu hỏi của bạn nhé!`;
}
