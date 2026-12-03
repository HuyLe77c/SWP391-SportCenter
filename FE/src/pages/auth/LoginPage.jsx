import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Button, Divider, Form, Input, Tooltip } from 'antd';
import { ArrowLeft, Lock, Mail, Moon, Sun } from 'lucide-react';
import { useAuth } from '@/contexts/AuthContext';
import { useTheme } from '@/contexts/ThemeContext';
import { ROLES, ROLE_META } from '@/constants/roles';
import { DEMO_ACCOUNTS } from '@/mocks/mockData';
import { ENV } from '@/config/env';
import { notify } from '@/utils/notify';

const LOGIN_SLIDES = [
  {
    id: 'strength',
    tag: '01 / STRENGTH & CROSSFIT',
    title: 'Nền tảng vận hành thống nhất cho Quản lý, Huấn luyện viên, Lễ tân và Hội viên.',
    desc: 'Đồng bộ lịch lớp, thanh toán hóa đơn điện tử, quản trị phân quyền và trợ lý tập luyện thông minh theo thời gian thực.',
    image: '/images/hero-center.jpg',
    alt: 'Khu Strength & Power Racks SportHub',
  },
  {
    id: 'boxing',
    tag: '02 / BOXING COMBAT ARENA',
    title: 'Kiểm soát sĩ số lớp học và chống trùng lịch HLV, phòng tập tự động.',
    desc: 'Đặt lớp trực tuyến 1 chạm, cập nhật số chỗ trống tức thì và điểm danh chuyên cần nhanh ngay trong buổi tập.',
    image: '/images/boxing-arena.jpg',
    alt: 'Khu Boxing Arena SportHub',
  },
  {
    id: 'aqua',
    tag: '03 / AQUA POOL 25M',
    title: 'Trải nghiệm thanh toán VietQR, VNPay và xuất hóa đơn PDF chỉ trong vài giây.',
    desc: 'Tự động gia hạn gói thành viên, cập nhật doanh thu Dashboard và lưu vết thao tác minh bạch trên toàn hệ thống.',
    image: '/images/aqua-pool.jpg',
    alt: 'Hồ bơi 4 mùa 25m SportHub',
  },
  {
    id: 'yoga',
    tag: '04 / ZEN YOGA & PILATES',
    title: 'Cá nhân hóa lộ trình tập luyện với AI Gợi ý giáo án và Trợ lý SportHub.',
    desc: 'HLV tạo giáo án 1-click theo thể trạng học viên; hội viên tra cứu lịch tập và nhận lời khuyên phục hồi 24/7.',
    image: '/images/studio-wellness.jpg',
    alt: 'Studio Yoga Zen SportHub',
  },
  {
    id: 'cardio',
    tag: '05 / CARDIO PANORAMA',
    title: 'Theo dõi hiệu suất tập luyện và chỉ số tăng trưởng trung tâm theo thời gian thực.',
    desc: 'Báo cáo KPI trực quan cho Quản lý, kết quả đánh giá từng buổi tập cho HLV và tiến độ rõ ràng cho Hội viên.',
    image: '/images/cardio-lounge.jpg',
    alt: 'Khu Cardio Panorama SportHub',
  },
];

/**
 * Isolated animated visual panel:
 * Slide timer updates only this panel so the Login form never re-renders.
 */
function LoginVisualCarousel() {
  const [mounted, setMounted] = useState(false);
  const [activeSlide, setActiveSlide] = useState(0);
  const [exitingSlide, setExitingSlide] = useState(null);
  const [displayedSlide, setDisplayedSlide] = useState(0);
  const [copySwapping, setCopySwapping] = useState(false);

  const slideRef = useRef(0);
  const intervalRef = useRef(null);
  const exitTimerRef = useRef(null);
  const copyTimerRef = useRef(null);

  // Trigger Ken Burns zoom on the very first slide right after initial paint
  useEffect(() => {
    let raf2 = 0;
    const raf1 = requestAnimationFrame(() => {
      raf2 = requestAnimationFrame(() => setMounted(true));
    });
    return () => {
      cancelAnimationFrame(raf1);
      cancelAnimationFrame(raf2);
    };
  }, []);

  useEffect(() => {
    LOGIN_SLIDES.forEach((s) => {
      const img = new Image();
      img.src = s.image;
      if (typeof img.decode === 'function') {
        img.decode().catch(() => {});
      }
    });
  }, []);

  const goToSlide = useCallback((nextIndex) => {
    const prevIndex = slideRef.current;
    if (prevIndex === nextIndex) return;

    slideRef.current = nextIndex;
    setExitingSlide(prevIndex);
    setActiveSlide(nextIndex);

    clearTimeout(exitTimerRef.current);
    exitTimerRef.current = setTimeout(() => {
      setExitingSlide(null);
    }, 1150);

    setCopySwapping(true);
    clearTimeout(copyTimerRef.current);
    copyTimerRef.current = setTimeout(() => {
      setDisplayedSlide(nextIndex);
      setCopySwapping(false);
    }, 180);
  }, []);

  useEffect(() => {
    const prefersReduced =
      typeof window !== 'undefined' &&
      window.matchMedia &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    if (prefersReduced) return undefined;

    intervalRef.current = setInterval(() => {
      const next = (slideRef.current + 1) % LOGIN_SLIDES.length;
      goToSlide(next);
    }, 5200);

    return () => {
      clearInterval(intervalRef.current);
      clearTimeout(exitTimerRef.current);
      clearTimeout(copyTimerRef.current);
    };
  }, [goToSlide]);

  const current = LOGIN_SLIDES[displayedSlide];

  return (
    <div className="relative hidden overflow-hidden bg-[#080B12] lg:col-span-7 lg:block">
      {/* Permanently Mounted Real Photos — Smooth GPU Opacity Crossfade + Ken Burns Zoom */}
      {LOGIN_SLIDES.map((slide, idx) => {
        const isCurrent = idx === activeSlide;
        const isExiting = idx === exitingSlide;
        return (
          <div
            key={slide.id}
            style={{
              opacity: isCurrent ? 1 : 0,
              zIndex: isCurrent ? 1 : 0,
              transition: 'opacity 1100ms cubic-bezier(0.4, 0, 0.2, 1)',
              willChange: 'opacity',
              transform: 'translateZ(0)',
            }}
            className="pointer-events-none absolute inset-0"
          >
            <img
              src={slide.image}
              alt={slide.alt}
              decoding="async"
              style={{
                transform:
                  mounted && (isCurrent || isExiting)
                    ? 'scale(1.08) translate3d(-1.2%, -0.8%, 0)'
                    : 'scale(1) translate3d(0, 0, 0)',
                transition:
                  mounted && (isCurrent || isExiting)
                    ? 'transform 6000ms ease-out'
                    : 'transform 0ms linear',
                willChange: 'transform',
                backfaceVisibility: 'hidden',
              }}
              className="h-full w-full object-cover"
            />
          </div>
        );
      })}

      {/* Cinematic Scrim */}
      <div
        className="pointer-events-none absolute inset-0 z-[2]"
        style={{
          background:
            'linear-gradient(180deg, rgba(8,11,18,0.45) 0%, rgba(8,11,18,0.28) 40%, rgba(8,11,18,0.92) 100%)',
        }}
      />

      <div className="relative z-10 flex h-full flex-col justify-between p-12 text-white">
        <div className="flex items-center gap-2.5">
          <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#14B8A6] text-[#080B12]">
            <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="2.6">
              <path d="M5 17L10 7l4 6 5-8" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </div>
          <span className="text-base font-black tracking-[0.12em]">SPORTHUB</span>
        </div>

        <div className="max-w-xl">
          <div
            className={`min-h-[168px] transition-all duration-300 ${
              copySwapping ? 'translate-y-1.5 opacity-0' : 'translate-y-0 opacity-100'
            }`}
          >
            <p className="text-xs font-extrabold uppercase tracking-[0.14em] text-[#5EEAD4]">
              {current.tag}
            </p>
            <h2 className="mt-3 text-3xl/[1.32] font-bold tracking-[0.01em] text-white">
              {current.title}
            </h2>
            <p className="mt-3 text-sm leading-relaxed text-[#E5E7EB]">
              {current.desc}
            </p>
          </div>
        </div>
      </div>
    </div>
  );
}

export default function LoginPage() {
  const { login, switchDemoRole } = useAuth();
  const { isDark, toggleTheme } = useTheme();
  const navigate = useNavigate();
  const [loading, setLoading] = useState(false);

  const onFinish = async (values) => {
    try {
      setLoading(true);
      const user = await login(values);
      notify.success(`Chào mừng ${user.fullName} quay trở lại!`);
      navigate(ROLE_META[user.role]?.homePath || '/');
    } catch (err) {
      notify.error(err.message || 'Đăng nhập thất bại');
    } finally {
      setLoading(false);
    }
  };

  const handleQuickLogin = (role) => {
    switchDemoRole(role);
    notify.success(`Đã đăng nhập với vai trò ${ROLE_META[role].label}`);
    navigate(ROLE_META[role].homePath);
  };

  return (
    <div className="grid min-h-screen grid-cols-1 bg-white dark:bg-[#0A0C10] lg:grid-cols-12">
      {/* Left Animated Architectural Visual Panel */}
      <LoginVisualCarousel />

      {/* Right Clean Sign-in Workspace */}
      <div className="flex flex-col justify-between px-6 py-8 dark:bg-[#0E1117] sm:px-12 lg:col-span-5 lg:px-14">
        <div className="flex items-center justify-between">
          <button
            type="button"
            onClick={() => navigate('/')}
            className="inline-flex items-center gap-1.5 text-xs font-medium text-[#6B7280] transition hover:text-[#111827] dark:text-[#9CA3AF] dark:hover:text-white"
          >
            <ArrowLeft className="h-3.5 w-3.5" />
            Quay về trang giới thiệu
          </button>
          <Tooltip title={isDark ? 'Chuyển sang chế độ Sáng' : 'Chuyển sang chế độ Tối'}>
            <button
              type="button"
              onClick={toggleTheme}
              aria-label="Chuyển đổi Dark Mode"
              className="flex h-8 w-8 items-center justify-center rounded-lg border border-[#E5E7EB] text-[#4B5563] transition hover:bg-[#F3F4F6] dark:border-[#242938] dark:text-[#9CA3AF] dark:hover:bg-[#1B202C] dark:hover:text-[#FBBF24]"
            >
              {isDark ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
            </button>
          </Tooltip>
        </div>

        <div className="mx-auto my-10 w-full max-w-sm">
          <div className="mb-8">
            <h1 className="text-2xl font-bold tracking-[-0.02em] text-[#111827] dark:text-white">
              Đăng nhập tài khoản
            </h1>
            <p className="mt-1.5 text-sm text-[#6B7280] dark:text-[#9CA3AF]">
              Nhập email và mật khẩu được cấp để truy cập hệ thống SportHub.
            </p>
          </div>

          <Form layout="vertical" onFinish={onFinish} size="large" requiredMark={false}>
            <Form.Item
              name="email"
              label={<span className="text-xs font-semibold text-[#374151] dark:text-[#D1D5DB]">Email công việc / hội viên</span>}
              rules={[{ required: true, message: 'Vui lòng nhập email' }]}
            >
              <Input
                prefix={<Mail className="h-4 w-4 text-[#9CA3AF]" />}
                placeholder="name@sporthub.vn"
              />
            </Form.Item>

            <Form.Item
              name="password"
              label={<span className="text-xs font-semibold text-[#374151] dark:text-[#D1D5DB]">Mật khẩu</span>}
              rules={[{ required: true, message: 'Vui lòng nhập mật khẩu' }]}
            >
              <Input.Password
                prefix={<Lock className="h-4 w-4 text-[#9CA3AF]" />}
                placeholder="••••••••"
              />
            </Form.Item>

            <div className="mb-2 text-right">
              <Link
                to="/forgot-password"
                className="text-sm font-semibold text-[#0F766E] hover:underline dark:text-[#5EEAD4]"
              >
                Quên mật khẩu?
              </Link>
            </div>

            <Button type="primary" htmlType="submit" block loading={loading} className="mt-2 h-11 font-semibold">
              Đăng nhập
            </Button>
          </Form>

          <p className="mt-5 text-center text-sm text-[#6B7280] dark:text-[#9CA3AF]">
            Chưa có tài khoản?{' '}
            <Link
              to="/register"
              className="font-semibold text-[#0F766E] hover:underline dark:text-[#5EEAD4]"
            >
              Đăng ký
            </Link>
          </p>

          {ENV.USE_MOCK && (
            <>
              <Divider className="my-7 text-[11px] uppercase tracking-wider text-[#9CA3AF]">
                Truy cập nhanh vai trò mẫu
              </Divider>
              <div className="grid grid-cols-2 gap-2.5">
                {Object.values(ROLES).map((r) => (
                  <button
                    type="button"
                    key={r}
                    onClick={() => handleQuickLogin(r)}
                    className="rounded-lg border border-[#E5E7EB] bg-[#F9FAFB] px-3 py-2.5 text-left transition hover:border-[#111827] hover:bg-white dark:border-[#242938] dark:bg-[#141822] dark:hover:border-[#4B5563] dark:hover:bg-[#1B202C]"
                  >
                    <p className="text-xs font-semibold text-[#111827] dark:text-white">{ROLE_META[r].shortLabel}</p>
                    <p className="mt-0.5 truncate text-[11px] text-[#6B7280] dark:text-[#9CA3AF]">{DEMO_ACCOUNTS[r].email}</p>
                  </button>
                ))}
              </div>
            </>
          )}
        </div>

        <p className="text-center text-xs text-[#9CA3AF] lg:text-left">
          © 2026 SportHub Center · Bảo mật & Phân quyền chuẩn doanh nghiệp
        </p>
      </div>
    </div>
  );
}
