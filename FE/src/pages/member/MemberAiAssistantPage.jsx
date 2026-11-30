import { useEffect, useMemo, useRef, useState } from 'react';
import { Avatar, Button, Card, Input, Space, Tag, Tooltip } from 'antd';
import dayjs from 'dayjs';
import ReactMarkdown from 'react-markdown';
import { Bot, RotateCcw, Send, Sparkles, User } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import axiosClient from '@/api/axiosClient';
import { formatDate, formatVND } from '@/utils/format';

const QUICK_PROMPTS = [
  'Lịch tập tuần này của tôi gồm những lớp nào?',
  'Gói thành viên của tôi còn hạn đến khi nào?',
  'Cho tôi xem bảng giá các gói thành viên hiện tại',
  'Các lớp học nào đang còn chỗ trống?',
  'Kế hoạch tập luyện và nhận xét gần nhất của HLV cho tôi',
  'Gợi ý bài tập giãn cơ 10 phút sau buổi tập cường độ cao',
];

function buildContextAwareReply(question, ctx) {
  const q = (question || '').toLowerCase();
  const { member, myClasses, openClasses, activePackages, myPlans, latestResult } = ctx;

  if (q.includes('lịch tập') || q.includes('lịch học') || q.includes('tuần này')) {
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
    const daysLeft = member?.membershipExpiry
      ? dayjs(member.membershipExpiry).diff(dayjs(), 'day')
      : null;
    return `### Thông tin gói thành viên hiện tại\n- **Hội viên:** ${member.fullName}\n- **Gói đang sử dụng:** ${member.membershipPackage || 'Chưa đăng ký'}\n- **Ngày hết hạn:** **${formatDate(member.membershipExpiry)}** ${
      daysLeft !== null
        ? daysLeft >= 0
          ? `(còn **${daysLeft} ngày**)`
          : '(đã hết hạn — vui lòng gia hạn)'
        : ''
    }\n\nBạn có thể gia hạn trực tuyến qua VietQR / VNPay / MoMo ngay tại mục **Lịch sử thanh toán → Đăng ký / Gia hạn gói online**.`;
  }

  if (q.includes('bảng giá') || q.includes('gói thành viên') || q.includes('dịch vụ') || q.includes('học phí')) {
    const lines = activePackages
      .map(
        (p) =>
          `- **${p.name}** — **${formatVND(p.price)}** (${p.durationDays} ngày, ${
            p.maxClassesPerWeek >= 99 ? 'không giới hạn lớp/tuần' : `tối đa ${p.maxClassesPerWeek} lớp/tuần`
          }): ${p.description}`
      )
      .join('\n');
    return `### Các gói thành viên đang mở bán tại SportHub\n${lines}\n\nNgoài ra trung tâm có phòng Gym hiện đại, Studio Yoga, Boxing Ring, Hồ bơi 4 mùa và dịch vụ đo InBody định kỳ.`;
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
    return `### Gợi ý bài tập phù hợp cho mục tiêu của bạn\nMục tiêu hiện tại của bạn: **${
      member.goal || 'Cải thiện thể lực toàn diện'
    }**.\n\n**Chuỗi 10 phút giãn cơ & phục hồi chuẩn sau tập:**\n1. **Child's Pose (Tư thế em bé):** Giữ 60 giây — thả lỏng lưng dưới và vai.\n2. **Hip Flexor Stretch (Giãn cơ gập hông):** 45 giây mỗi bên — giảm căng cứng sau Squat/Chạy bộ.\n3. **Hamstring Stretch (Giãn đùi sau):** 45 giây mỗi bên — giữ lưng thẳng, thở sâu.\n4. **Chest Opener (Mở ngực & vai):** 40 giây — cải thiện tư thế.\n5. **Hít thở cơ hoành (Box Breathing):** 2 phút — giúp hạ nhịp tim ổn định.\n\n*Mẹo:* Uống 300–500ml nước và bổ sung protein trong vòng 60 phút sau tập để phục hồi cơ tối ưu!`;
  }

  return `Chào **${member.fullName}**! Mình là **Trợ lý AI SportHub**.\n\nMình có thể hỗ trợ bạn tra cứu tức thì:\n- **Lịch tập tuần này** và thông tin HLV của bạn\n- **Tình trạng & hạn sử dụng gói thành viên** cũng như bảng giá các gói tập\n- **Các lớp học đang còn chỗ** tại trung tâm\n- **Kế hoạch tập luyện, bài tập và nhận xét từ HLV**\n\nBạn hãy chọn nhanh một câu hỏi gợi ý bên trên hoặc gõ câu hỏi cụ thể nhé!`;
}

export default function MemberAiAssistantPage() {
  const { users, classes, bookings, packages, workoutPlans, trainingResults } = useData();
  const { user } = useAuth();

  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const myClasses = useMemo(() => {
    const bookedIds = bookings
      .filter((b) => b.memberId === currentMember?.id && b.status === 'Confirmed')
      .map((b) => b.classId);
    return classes.filter((c) => bookedIds.includes(c.id));
  }, [bookings, classes, currentMember]);

  const openClasses = useMemo(
    () => classes.filter((c) => c.status === 'Open' && c.enrolled < c.capacity),
    [classes]
  );

  const activePackages = useMemo(
    () => packages.filter((p) => p.status === 'Active'),
    [packages]
  );

  const myPlans = useMemo(() => {
    const myClassIds = myClasses.map((c) => c.id);
    return (workoutPlans || []).filter(
      (p) =>
        (p.scope === 'Individual' && p.targetId === currentMember?.id) ||
        (p.scope === 'Class' && myClassIds.includes(p.targetId))
    );
  }, [workoutPlans, myClasses, currentMember]);

  const latestResult = useMemo(
    () => (trainingResults || []).find((r) => r.memberId === currentMember?.id) || null,
    [trainingResults, currentMember]
  );

  const initialWelcome = {
    id: 1,
    role: 'assistant',
    time: dayjs().format('HH:mm'),
    content: `Xin chào **${currentMember?.fullName}**! Mình là **Trợ lý AI SportHub**.\n\nBạn cần hỏi về **lịch tập cá nhân**, **bài tập phù hợp mục tiêu**, hay **gói thành viên & dịch vụ của trung tâm**? Hãy chọn câu hỏi gợi ý bên dưới hoặc nhắn trực tiếp cho mình nhé!`,
  };

  const [messages, setMessages] = useState([initialWelcome]);
  const [inputVal, setInputVal] = useState('');
  const [thinking, setThinking] = useState(false);
  const bottomRef = useRef(null);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [messages, thinking]);

  const handleSend = async (textOverride) => {
    const text = (textOverride ?? inputVal).trim();
    if (!text || thinking) return;

    const userMsg = {
      id: Date.now(),
      role: 'user',
      time: dayjs().format('HH:mm'),
      content: text,
    };
    setMessages((prev) => [...prev, userMsg]);
    setInputVal('');
    setThinking(true);

    if (!ENV.USE_MOCK) {
      try {
        const res = await axiosClient.post('/ai/assistant', {
          memberId: currentMember?.id,
          question: text,
        });
        const replyText = res?.data?.answer || res?.answer || 'Cảm ơn câu hỏi của bạn!';
        setMessages((prev) => [
          ...prev,
          { id: Date.now() + 1, role: 'assistant', time: dayjs().format('HH:mm'), content: replyText },
        ]);
      } catch (err) {
        setMessages((prev) => [
          ...prev,
          {
            id: Date.now() + 1,
            role: 'assistant',
            time: dayjs().format('HH:mm'),
            content: `Xin lỗi, hiện không thể kết nối máy chủ AI: ${err.message}`,
          },
        ]);
      } finally {
        setThinking(false);
      }
      return;
    }

    setTimeout(() => {
      const answer = buildContextAwareReply(text, {
        member: currentMember,
        myClasses,
        openClasses,
        activePackages,
        myPlans,
        latestResult,
      });
      setMessages((prev) => [
        ...prev,
        { id: Date.now() + 1, role: 'assistant', time: dayjs().format('HH:mm'), content: answer },
      ]);
      setThinking(false);
    }, 500);
  };

  const handleResetChat = () => {
    setMessages([initialWelcome]);
  };

  return (
    <div>
      <PageHeader
        title="Trợ lý AI SportHub"
        subtitle="Hỏi đáp tức thì 24/7 về lịch tập, bài tập, gói thành viên và các dịch vụ của trung tâm"
        extra={
          <Tooltip title="Bắt đầu cuộc trò chuyện mới">
            <Button icon={<RotateCcw className="h-4 w-4" />} onClick={handleResetChat}>
              Làm mới đoạn chat
            </Button>
          </Tooltip>
        }
      />

      <Card className="rounded-2xl border-slate-200/80 shadow-sm">
        {/* Quick Prompts */}
        <div className="mb-4 border-b border-slate-100 pb-4">
          <p className="mb-2 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-slate-500">
            <Sparkles className="h-3.5 w-3.5 text-emerald-500" /> Câu hỏi gợi ý nhanh
          </p>
          <div className="flex flex-wrap gap-2">
            {QUICK_PROMPTS.map((prompt) => (
              <button
                key={prompt}
                type="button"
                disabled={thinking}
                onClick={() => handleSend(prompt)}
                className="rounded-full border border-emerald-200 bg-emerald-50/70 px-3 py-1.5 text-xs font-medium text-emerald-800 transition hover:bg-emerald-100 disabled:opacity-50"
              >
                {prompt}
              </button>
            ))}
          </div>
        </div>

        {/* Message List */}
        <div className="h-[420px] space-y-4 overflow-y-auto pr-1">
          {messages.map((msg) => {
            const isUser = msg.role === 'user';
            return (
              <div
                key={msg.id}
                className={`flex items-start gap-3 ${isUser ? 'flex-row-reverse' : 'flex-row'}`}
              >
                <Avatar
                  style={{ backgroundColor: isUser ? '#0ea5e9' : '#10b981' }}
                  icon={isUser ? <User className="h-4 w-4" /> : <Bot className="h-4 w-4" />}
                  className="shrink-0"
                />
                <div
                  className={`max-w-[82%] rounded-2xl px-4 py-3 text-sm ${
                    isUser
                      ? 'bg-slate-900 text-white'
                      : 'border border-slate-200/80 bg-slate-50 text-slate-800'
                  }`}
                >
                  {isUser ? (
                    <p className="m-0 whitespace-pre-wrap">{msg.content}</p>
                  ) : (
                    <div className="prose prose-sm max-w-none text-slate-800 [&_p]:my-1 [&_ul]:my-1 [&_ol]:my-1 [&_h3]:mt-0 [&_h3]:mb-2">
                      <ReactMarkdown>{msg.content}</ReactMarkdown>
                    </div>
                  )}
                  <p className={`mt-1.5 mb-0 text-[10px] ${isUser ? 'text-slate-400 text-right' : 'text-slate-400'}`}>
                    {isUser ? currentMember?.fullName : 'AI SportHub'} · {msg.time}
                  </p>
                </div>
              </div>
            );
          })}

          {thinking && (
            <div className="flex items-start gap-3">
              <Avatar style={{ backgroundColor: '#10b981' }} icon={<Bot className="h-4 w-4" />} />
              <div className="rounded-2xl border border-slate-200 bg-slate-50 px-4 py-3 text-xs text-slate-500">
                <Tag color="green" className="m-0 animate-pulse">
                  AI SportHub đang suy nghĩ câu trả lời...
                </Tag>
              </div>
            </div>
          )}
          <div ref={bottomRef} />
        </div>

        {/* Composer */}
        <div className="mt-4 border-t border-slate-100 pt-4">
          <Space.Compact className="w-full">
            <Input
              size="large"
              value={inputVal}
              onChange={(e) => setInputVal(e.target.value)}
              onPressEnter={() => handleSend()}
              placeholder="Nhập câu hỏi về lịch tập, bài tập, gói thành viên hoặc dịch vụ trung tâm..."
              disabled={thinking}
            />
            <Button
              type="primary"
              size="large"
              icon={<Send className="h-4 w-4" />}
              loading={thinking}
              onClick={() => handleSend()}
            >
              Gửi
            </Button>
          </Space.Compact>
        </div>
      </Card>
    </div>
  );
}
