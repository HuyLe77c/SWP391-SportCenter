import { useEffect, useMemo, useRef, useState } from 'react';
import { Avatar, Button, Input, Tooltip } from 'antd';
import dayjs from 'dayjs';
import ReactMarkdown from 'react-markdown';
import { useLocation, useNavigate } from 'react-router-dom';
import { Bot, Maximize2, MessageSquare, RotateCcw, Send, Sparkles, User, X } from 'lucide-react';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ROLES } from '@/constants/roles';
import { ENV } from '@/config/env';
import { aiApi } from '@/api';
import {
  QUICK_PROMPTS_MEMBER,
  QUICK_PROMPTS_UNSUBSCRIBED,
  buildContextAwareReply,
} from '@/utils/aiAssistantEngine';

export default function AiAssistantWidget() {
  const { users, classes, bookings, packages, workoutPlans, trainingResults, getMemberMembership } = useData();
  const { user, role } = useAuth();
  const location = useLocation();
  const navigate = useNavigate();

  // Ẩn widget nổi khi đang ở trang toàn màn hình /member/ai-assistant
  const isFullPage = location.pathname === '/member/ai-assistant';

  const currentMember = useMemo(
    () => (user ? users.find((u) => u.id === user.id) || user : null),
    [users, user]
  );

  const membership = getMemberMembership(currentMember);
  const membershipReady = ENV.USE_MOCK || membership?.status !== 'Loading';
  const hasActivePackage = membership?.status === 'Active' || membership?.status === 'ExpiringSoon';

  const myClasses = useMemo(() => {
    if (!currentMember) return [];
    const bookedIds = bookings
      .filter((b) => b.memberId === currentMember.id && b.status === 'Confirmed')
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
    if (!currentMember) return [];
    const myClassIds = myClasses.map((c) => c.id);
    return (workoutPlans || []).filter(
      (p) =>
        (p.scope === 'Individual' && p.targetId === currentMember.id) ||
        (p.scope === 'Class' && myClassIds.includes(p.targetId))
    );
  }, [workoutPlans, myClasses, currentMember]);

  const latestResult = useMemo(
    () => (currentMember ? (trainingResults || []).find((r) => r.memberId === currentMember.id) || null : null),
    [trainingResults, currentMember]
  );

  const quickPrompts = QUICK_PROMPTS_MEMBER.slice(0, 4);

  const makeWelcome = () => ({
    id: 1,
    role: 'assistant',
    time: dayjs().format('HH:mm'),
    content: `Xin chào **${currentMember?.fullName || 'bạn'}**! Mình là **Trợ lý AI SportHub**.\n\nBạn cần tra cứu **lịch tập tuần này**, **hạn gói thành viên**, **lớp còn chỗ**, hay **gợi ý bài tập**? Hãy chọn nhanh gợi ý bên trên hoặc nhắn trực tiếp cho mình nhé!`,
  });

  const [open, setOpen] = useState(false);
  const [messages, setMessages] = useState(() => [makeWelcome()]);
  const [inputVal, setInputVal] = useState('');
  const [thinking, setThinking] = useState(false);
  const bottomRef = useRef(null);

  useEffect(() => {
    if (open) {
      bottomRef.current?.scrollIntoView({ behavior: 'smooth' });
    }
  }, [messages, thinking, open]);

  // Chỉ hiển thị cho vai trò Member và ẩn khi đang ở trang toàn màn hình /member/ai-assistant
  if (role !== ROLES.MEMBER || isFullPage) return null;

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
              content: `Không thể kết nối máy chủ AI: ${err.message}`,
            },
          ]);
          setThinking(false);
          return;
        }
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
    }, 450);
  };

  return (
    <div className="no-print fixed right-5 bottom-5 z-50 flex flex-col items-end">
      {/* Khung chat popup nhỏ gọn */}
      {open && (
        <div className="mb-3 flex h-[500px] w-[370px] max-w-[calc(100vw-2.5rem)] flex-col overflow-hidden rounded-2xl border border-[#E5E7EB] bg-white shadow-[0_24px_60px_rgba(15,23,42,0.22)] dark:border-[#242938] dark:bg-[#11141B] dark:shadow-[0_24px_60px_rgba(0,0,0,0.65)]">
          {/* Popup Header */}
          <div className="flex items-center justify-between border-b border-[#E5E7EB] bg-[#111827] px-4 py-3 text-white dark:border-[#242938] dark:bg-[#161A24]">
            <div className="flex items-center gap-2.5">
              <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#0F766E] text-white">
                <Bot className="h-4 w-4" />
              </div>
              <div>
                <p className="text-[13px] font-bold leading-tight text-white">Trợ lý AI SportHub</p>
                <p className="mt-0.5 flex items-center gap-1.5 text-[11px] text-gray-300">
                  <span className="h-1.5 w-1.5 rounded-full bg-[#2DD4BF]" />
                  Sẵn sàng hỗ trợ 24/7
                </p>
              </div>
            </div>

            <div className="flex items-center gap-1">
              <Tooltip title="Làm mới hội thoại">
                <button
                  type="button"
                  onClick={() => setMessages([makeWelcome()])}
                  className="rounded-md p-1.5 text-gray-300 transition hover:bg-white/10 hover:text-white"
                  aria-label="Làm mới hội thoại"
                >
                  <RotateCcw className="h-3.5 w-3.5" />
                </button>
              </Tooltip>
              {role === ROLES.MEMBER && (
                <Tooltip title="Mở toàn màn hình">
                  <button
                    type="button"
                    onClick={() => {
                      setOpen(false);
                      navigate('/member/ai-assistant');
                    }}
                    className="rounded-md p-1.5 text-gray-300 transition hover:bg-white/10 hover:text-white"
                    aria-label="Mở toàn màn hình"
                  >
                    <Maximize2 className="h-3.5 w-3.5" />
                  </button>
                </Tooltip>
              )}
              <button
                type="button"
                onClick={() => setOpen(false)}
                className="rounded-md p-1.5 text-gray-300 transition hover:bg-white/10 hover:text-white"
                aria-label="Đóng khung chat"
              >
                <X className="h-4 w-4" />
              </button>
            </div>
          </div>

          {/* Gợi ý nhanh gọn không có thanh cuộn ngang */}
          <div className="border-b border-[#F1F3F5] bg-[#F9FAFB] px-3 py-2.5 dark:border-[#1E2330] dark:bg-[#0E1117]">
            {membershipReady && !hasActivePackage && (
              <div className="mb-2 flex items-center justify-between gap-2 rounded-lg border border-amber-200 bg-amber-50 px-2.5 py-1.5 text-[11px] text-amber-800 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-300">
                <span>Chưa có gói tập: chỉ hỏi được giá gói & lớp học.</span>
                <button
                  type="button"
                  onClick={() => {
                    setOpen(false);
                    navigate('/member/packages');
                  }}
                  className="shrink-0 font-bold text-[#0F766E] underline dark:text-[#2DD4BF]"
                >
                  Mua gói
                </button>
              </div>
            )}
            <div className="flex flex-wrap gap-1.5">
              {(membershipReady && !hasActivePackage
                ? [
                    { label: 'Bảng giá gói', full: QUICK_PROMPTS_UNSUBSCRIBED[0] },
                    { label: 'Lớp còn chỗ', full: QUICK_PROMPTS_UNSUBSCRIBED[1] },
                    { label: 'Giờ mở cửa', full: QUICK_PROMPTS_UNSUBSCRIBED[2] },
                  ]
                : [
                    { label: 'Lịch tập tuần này', full: QUICK_PROMPTS_MEMBER[0] },
                    { label: 'Hạn gói tập', full: QUICK_PROMPTS_MEMBER[1] },
                    { label: 'Bảng giá gói', full: QUICK_PROMPTS_MEMBER[2] },
                    { label: 'Lớp còn chỗ', full: QUICK_PROMPTS_MEMBER[3] },
                  ]
              ).map((item) => (
                <button
                  key={item.label}
                  type="button"
                  disabled={thinking}
                  onClick={() => handleSend(item.full)}
                  className="rounded-full border border-[#E5E7EB] bg-white px-2.5 py-1 text-[11px] font-medium text-[#374151] transition hover:border-[#0F766E] hover:text-[#0F766E] dark:border-[#242938] dark:bg-[#161A24] dark:text-[#D1D5DB] dark:hover:border-[#2DD4BF] dark:hover:text-[#2DD4BF]"
                >
                  {item.label}
                </button>
              ))}
            </div>
          </div>

          {/* Tin nhắn */}
          <div className="flex-1 space-y-3 overflow-y-auto px-3.5 py-3">
            {messages.map((msg) => {
              const isUser = msg.role === 'user';
              return (
                <div
                  key={msg.id}
                  className={`flex items-start gap-2 ${isUser ? 'flex-row-reverse' : 'flex-row'}`}
                >
                  <Avatar
                    size={26}
                    style={{
                      backgroundColor: isUser ? '#111827' : '#0F766E',
                      flexShrink: 0,
                    }}
                    icon={isUser ? <User className="h-3.5 w-3.5" /> : <Sparkles className="h-3.5 w-3.5" />}
                  />
                  <div
                    className={`max-w-[82%] rounded-2xl px-3 py-2 text-[12.5px] leading-relaxed ${
                      isUser
                        ? 'bg-[#0F766E] text-white dark:bg-[#2DD4BF] dark:text-[#080B12]'
                        : 'border border-[#E5E7EB] bg-[#F9FAFB] text-[#1F2937] dark:border-[#242938] dark:bg-[#161A24] dark:text-[#E5E7EB]'
                    }`}
                  >
                    {isUser ? (
                      <p className="m-0 whitespace-pre-wrap">{msg.content}</p>
                    ) : (
                      <div className="prose prose-xs max-w-none dark:prose-invert [&_p]:my-1 [&_ul]:my-1 [&_ol]:my-1 [&_h3]:mt-0 [&_h3]:mb-1 [&_h3]:text-[13px]">
                        <ReactMarkdown>{msg.content}</ReactMarkdown>
                      </div>
                    )}
                    <p
                      className={`mt-1 mb-0 text-[10px] ${
                        isUser
                          ? 'text-right text-gray-400 dark:text-gray-500'
                          : 'text-gray-400 dark:text-gray-500'
                      }`}
                    >
                      {msg.time}
                    </p>
                  </div>
                </div>
              );
            })}

            {thinking && (
              <div className="flex items-center gap-2 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                <Avatar size={26} style={{ backgroundColor: '#0F766E' }} icon={<Sparkles className="h-3.5 w-3.5" />} />
                <span className="rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] px-3 py-1.5 animate-pulse dark:border-[#242938] dark:bg-[#161A24]">
                  Đang soạn câu trả lời...
                </span>
              </div>
            )}
            <div ref={bottomRef} />
          </div>

          {/* Ô nhập tin nhắn */}
          <div className="border-t border-[#E5E7EB] bg-white p-2.5 dark:border-[#242938] dark:bg-[#11141B]">
            <div className="flex items-center gap-1.5">
              <Input
                value={inputVal}
                onChange={(e) => setInputVal(e.target.value)}
                onPressEnter={() => handleSend()}
                placeholder="Hỏi lịch tập, gói tập, bài tập..."
                disabled={thinking}
                className="text-[13px]"
              />
              <Button
                type="primary"
                icon={<Send className="h-3.5 w-3.5" />}
                loading={thinking}
                onClick={() => handleSend()}
                aria-label="Gửi tin nhắn"
              />
            </div>
          </div>
        </div>
      )}

      {/* Nút tròn/pill nổi góc dưới phải — Đồng bộ Obsidian & Pine Teal */}
      <button
        type="button"
        onClick={() => setOpen((v) => !v)}
        aria-label="Mở Trợ lý AI SportHub"
        className="group flex h-12 items-center gap-2.5 rounded-full border border-[#2DD4BF]/40 bg-[#080B12] px-4 text-white shadow-[0_12px_30px_rgba(8,11,18,0.36)] transition hover:scale-[1.03] hover:border-[#2DD4BF] hover:bg-[#0F766E] dark:border-[#2DD4BF]/50 dark:bg-[#2DD4BF] dark:text-[#080B12] dark:hover:bg-[#5EEAD4]"
      >
        {open ? (
          <>
            <X className="h-4 w-4" />
            <span className="text-[13px] font-bold">Đóng AI</span>
          </>
        ) : (
          <>
            <MessageSquare className="h-4 w-4 text-[#2DD4BF] group-hover:text-white dark:text-[#080B12] dark:group-hover:text-[#080B12]" />
            <span className="text-[13px] font-bold">Trợ lý AI</span>
          </>
        )}
      </button>
    </div>
  );
}
