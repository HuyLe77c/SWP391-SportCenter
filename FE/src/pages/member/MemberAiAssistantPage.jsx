import { useEffect, useMemo, useRef, useState } from 'react';
import { Alert, Avatar, Button, Card, Input, Space, Tag, Tooltip } from 'antd';
import dayjs from 'dayjs';
import ReactMarkdown from 'react-markdown';
import { useNavigate } from 'react-router-dom';
import { Bot, RotateCcw, Send, Sparkles, User } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import { aiApi } from '@/api';
import {
  QUICK_PROMPTS_MEMBER as QUICK_PROMPTS,
  QUICK_PROMPTS_UNSUBSCRIBED,
  buildContextAwareReply,
} from '@/utils/aiAssistantEngine';

export default function MemberAiAssistantPage() {
  const { users, classes, bookings, packages, workoutPlans, trainingResults, getMemberMembership } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const membership = getMemberMembership(currentMember);
  const membershipReady = ENV.USE_MOCK || membership?.status !== 'Loading';
  const hasActivePackage = membership?.status === 'Active' || membership?.status === 'ExpiringSoon';
  const activePrompts = membershipReady && !hasActivePackage ? QUICK_PROMPTS_UNSUBSCRIBED : QUICK_PROMPTS;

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

    if (!ENV.USE_MOCK && hasActivePackage) {
      try {
        const data = await aiApi.askAssistant(text);
        const replyText = data?.answer || 'Cảm ơn câu hỏi của bạn!';
        setMessages((prev) => [
          ...prev,
          { id: Date.now() + 1, role: 'assistant', time: dayjs().format('HH:mm'), content: replyText },
        ]);
        setThinking(false);
        return;
      } catch (err) {
        if (err?.status && err.status !== 404 && err.status !== 503) {
          setMessages((prev) => [
            ...prev,
            {
              id: Date.now() + 1,
              role: 'assistant',
              time: dayjs().format('HH:mm'),
              content: `Xin lỗi, hiện không thể kết nối máy chủ AI: ${err.message}`,
            },
          ]);
          setThinking(false);
          return;
        }
        // Fallback sang bộ trợ lý ngữ cảnh đọc trực tiếp dữ liệu live khi BE chưa mở /api/v1/ai/assistant (404)
      }
    }

    setTimeout(() => {
      const answer = buildContextAwareReply(text, {
        member: currentMember,
        myClasses,
        openClasses,
        activePackages,
        myPlans,
        latestResult,
        hasActivePackage: !membershipReady || hasActivePackage,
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
        {membershipReady && !hasActivePackage && (
          <Alert
            type="warning"
            showIcon
            className="mb-4 rounded-xl"
            message="Tài khoản chưa có gói thành viên đang hoạt động"
            description="Bạn chỉ có thể hỏi thông tin chung như bảng giá gói tập, danh sách lớp học hoặc giờ mở cửa. Vui lòng mua gói thành viên để mở khóa AI tư vấn bài tập & lịch tập cá nhân."
            action={
              <Button size="small" type="primary" onClick={() => navigate('/member/packages')}>
                Mua gói ngay
              </Button>
            }
          />
        )}

        {/* Quick Prompts */}
        <div className="mb-4 border-b border-slate-100 pb-4">
          <p className="mb-2 flex items-center gap-1.5 text-xs font-semibold uppercase tracking-wide text-slate-500">
            <Sparkles className="h-3.5 w-3.5 text-emerald-500" /> Câu hỏi gợi ý nhanh
          </p>
          <div className="flex flex-wrap gap-2">
            {activePrompts.map((prompt) => (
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
