import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Button, Form, Input, Modal, Select, Tooltip } from 'antd';
import { useNavigate } from 'react-router-dom';
import {
  ArrowRight,
  Award,
  CalendarDays,
  Check,
  ChevronDown,
  Clock,
  Flame,
  MapPin,
  Maximize2,
  Menu,
  Moon,
  Phone,
  Sparkles,
  Sun,
  Users,
  X,
  Zap,
} from 'lucide-react';
import { useAuth } from '@/contexts/AuthContext';
import { useData } from '@/contexts/DataContext';
import { useTheme } from '@/contexts/ThemeContext';
import { ROLES } from '@/constants/roles';
import { MOCK_CLASSES, MOCK_PACKAGES, MOCK_SPORTS, MOCK_USERS } from '@/mocks/mockData';
import { formatVND } from '@/utils/format';
import { notify } from '@/utils/notify';
import AiAssistantWidget from '@/components/ai/AiAssistantWidget';

const HERO_SLIDES = [
  {
    id: 'strength',
    shortLabel: '01 · STRENGTH',
    code: '01 / STRENGTH & CROSSFIT',
    headline: 'BỨT PHÁ GIỚI HẠN.',
    highlight: 'ĐẶT LỊCH TRONG 3 GIÂY.',
    sub: 'Không gian Strength & Power Racks ngập tràn ánh sáng tự nhiên — đặt lớp theo thời gian thực và bứt tốc cùng AI SportHub.',
    metricLabel: 'Cường độ TB lớp sáng',
    metricVal: '640 kcal',
    liveClass: 'CrossFit Đốt Mỡ Sáng · 06:30',
    spots: 'Còn 4/20 chỗ',
    image: '/images/hero-center.jpg',
    alt: 'Không gian Strength và Power Racks tại SportHub Flagship',
  },
  {
    id: 'boxing',
    shortLabel: '02 · BOXING',
    code: '02 / BOXING COMBAT',
    headline: 'TỐC ĐỘ & SỨC MẠNH.',
    highlight: 'BÙNG NỔ MỌI BUỔI TẬP.',
    sub: 'Sàn đấu Boxing & dàn bao cát da cao cấp chuẩn phòng đấu — HLV kèm kỹ thuật trực tiếp, điểm danh và đánh giá tiến độ từng buổi.',
    metricLabel: 'Nhịp tim vùng đỉnh',
    metricVal: '156 BPM',
    liveClass: 'Boxing Cơ Bản & Tự Vệ · 19:00',
    spots: 'Lớp hot · 15/15 chỗ',
    image: '/images/boxing-arena.jpg',
    alt: 'Khu Boxing Arena và dàn bao cát cao cấp SportHub',
  },
  {
    id: 'aqua',
    shortLabel: '03 · AQUA 25M',
    code: '03 / AQUA 25M & WELLNESS',
    headline: 'TÁI TẠO PHỤC HỒI.',
    highlight: 'CHUẨN MỰC ĐỈNH CAO MỚI.',
    sub: 'Hồ bơi nước ấm 4 mùa 25m kết hợp Studio Yoga Zen — cân bằng sức bền tim mạch và phục hồi cơ bắp sau mỗi chu kỳ tập nặng.',
    metricLabel: 'Hiệu suất phục hồi AI',
    metricVal: '96%',
    liveClass: 'Bơi Sải Nâng Cao · 08:00',
    spots: 'Còn 5/12 chỗ',
    image: '/images/aqua-pool.jpg',
    alt: 'Hồ bơi 4 mùa 25m trong nhà tại SportHub Flagship',
  },
];

const TRAINING_ZONES = [
  {
    id: 'strength',
    span: 'md:col-span-7',
    height: 'h-64',
    image: '/images/hero-center.jpg',
    tag: 'Zone A · Strength & Power',
    title: 'Khu Tạ & Power Racks chuẩn quốc tế',
    desc: 'Giàn Power Rack, tạ Olympic và mặt sàn bê tông – cao su giảm chấn rộng thoáng với ánh sáng mặt trời tự nhiên.',
    capacity: '25 học viên / ca',
  },
  {
    id: 'boxing',
    span: 'md:col-span-5',
    height: 'h-64',
    image: '/images/boxing-arena.jpg',
    tag: 'Ring C · Boxing & Combat',
    title: 'Sàn Boxing & Dàn bao cát thực chiến',
    desc: 'Sàn đấu gỗ – thép đen cùng hệ thống bao cát da cao cấp cho các lớp Boxing & Kickfit cường độ cao.',
    capacity: '15 học viên / ca',
  },
  {
    id: 'yoga',
    span: 'md:col-span-4',
    height: 'h-52',
    image: '/images/studio-wellness.jpg',
    tag: 'Studio B · Zen Wellness',
    title: 'Studio Yoga & Pilates ánh sáng dịu',
    desc: 'Tường đá Travertine & sàn gỗ sồi tự nhiên mang lại sự tập trung tuyệt đối cho phục hồi cột sống.',
    capacity: '20 học viên / ca',
  },
  {
    id: 'cardio',
    span: 'md:col-span-4',
    height: 'h-52',
    image: '/images/cardio-lounge.jpg',
    tag: 'Cardio Panorama',
    title: 'Khu Cardio & Rowing view vườn xanh',
    desc: 'Dãy máy chạy bộ, rowing ergometer và assault bike hướng trọn khung kính tràn viền xanh mát.',
    capacity: 'Mở cửa tự do 05:30–22:00',
  },
  {
    id: 'aqua',
    span: 'md:col-span-4',
    height: 'h-52',
    image: '/images/aqua-pool.jpg',
    tag: 'Aqua Zone · 25m Pool',
    title: 'Hồ bơi 4 mùa 25m chuẩn làn bơi',
    desc: 'Nước ấm ổn định quanh năm, gạch xanh lục bảo sang trọng cùng khu ghế nghỉ thư giãn riêng biệt.',
    capacity: '12 học viên / ca',
  },
];

const MARQUEE_ROW_1 = [
  'STRENGTH FLOOR',
  'BOXING COMBAT',
  'CROSSFIT HIIT',
  'ZEN YOGA STUDIO',
  'CARDIO PANORAMA',
  'AQUA POOL 25M',
];

const MARQUEE_ROW_2 = [
  'AI PERFORMANCE COACH',
  'LIVE CLASS BOOKING',
  'VIETQR INSTANT PAY',
  'INBODY TRACKING',
  'ZERO WAIT DESK',
];

const FAQS = [
  {
    q: 'Người mới bắt đầu có tham gia lớp CrossFit / Boxing được không?',
    a: 'Hoàn toàn được. Mọi lớp đều được phân mức tạ và cường độ theo thể trạng từng học viên, có HLV hướng dẫn kỹ thuật chuẩn ngay từ buổi đầu.',
  },
  {
    q: 'Tôi có thể hủy hoặc đổi lớp đã đăng ký trước bao lâu?',
    a: 'Hội viên có thể hủy hoặc đổi lịch lớp trực tuyến ngay trong cổng Member trước giờ bắt đầu tối thiểu 2 tiếng mà không bị trừ lượt trong tuần.',
  },
  {
    q: 'Hệ thống hỗ trợ những hình thức thanh toán & gia hạn gói nào?',
    a: 'Hỗ trợ thanh toán Online 2 bước qua VietQR, VNPay, MoMo, thẻ ngân hàng hoặc đóng tại quầy Lễ tân và tự động xuất hóa đơn PDF.',
  },
  {
    q: 'Trợ lý AI SportHub có sẵn trong mọi gói thành viên không?',
    a: 'Có. Trợ lý AI đọc trực tiếp lịch tập đã đặt, thời hạn gói và giáo án HLV để nhắc lịch, tư vấn dinh dưỡng và phục hồi 24/7.',
  },
];

const NAV_LINKS = [
  { href: '#zones', label: 'Không gian (5 khu)' },
  { href: '#schedule', label: 'Lịch lớp' },
  { href: '#coaches', label: 'HLV' },
  { href: '#membership', label: 'Gói tập' },
  { href: '#faq', label: 'FAQ' },
];

/**
 * React-state-managed repeatable ScrollReveal wrapper:
 * Uses hysteresis thresholds ([0, 0.1]) so elements reveal smoothly at >=10%
 * visibility and only reset once 100% out of viewport (zero edge flicker).
 */
function ScrollReveal({ children, delay = 0, className = '', style, ...rest }) {
  const ref = useRef(null);
  const [visible, setVisible] = useState(false);
  const [settled, setSettled] = useState(false);

  useEffect(() => {
    const prefersReduced =
      typeof window !== 'undefined' &&
      window.matchMedia &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    if (prefersReduced || typeof IntersectionObserver === 'undefined') {
      setVisible(true);
      setSettled(true);
      return undefined;
    }

    const node = ref.current;
    if (!node) return undefined;

    let settleTimer;
    const observer = new IntersectionObserver(
      (entries) => {
        const entry = entries[0];
        if (!entry) return;

        if (entry.isIntersecting && entry.intersectionRatio >= 0.08) {
          clearTimeout(settleTimer);
          setVisible(true);
          settleTimer = setTimeout(() => setSettled(true), delay + 680);
        } else if (!entry.isIntersecting || entry.intersectionRatio === 0) {
          clearTimeout(settleTimer);
          setVisible(false);
          setSettled(false);
        }
      },
      { threshold: [0, 0.08], rootMargin: '0px 0px -20px 0px' }
    );

    observer.observe(node);
    return () => {
      observer.disconnect();
      clearTimeout(settleTimer);
    };
  }, [delay]);

  return (
    <div
      ref={ref}
      className={`landing-reveal ${visible ? 'is-visible' : ''} ${className}`}
      style={{
        ...style,
        transitionDelay: visible && !settled && delay ? `${delay}ms` : '0ms',
      }}
      {...rest}
    >
      {children}
    </div>
  );
}

function AnimatedCounter({ target, suffix = '' }) {
  const [count, setCount] = useState(0);
  const elRef = useRef(null);
  const hasRunRef = useRef(false);

  useEffect(() => {
    const prefersReduced =
      typeof window !== 'undefined' &&
      window.matchMedia &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    if (prefersReduced) {
      setCount(target);
      return undefined;
    }

    const startCounting = () => {
      if (hasRunRef.current) return undefined;
      hasRunRef.current = true;
      const duration = 1100;
      const startTime = performance.now();
      let rafId = 0;

      const tick = (now) => {
        const progress = Math.min((now - startTime) / duration, 1);
        const eased = 1 - Math.pow(1 - progress, 3);
        setCount(Math.round(target * eased));
        if (progress < 1) {
          rafId = requestAnimationFrame(tick);
        }
      };

      rafId = requestAnimationFrame(tick);
      return () => cancelAnimationFrame(rafId);
    };

    const node = elRef.current;
    if (!node || typeof IntersectionObserver === 'undefined') {
      return startCounting();
    }

    let cleanupAnim;
    const observer = new IntersectionObserver(
      (entries) => {
        if (entries[0]?.isIntersecting) {
          cleanupAnim = startCounting();
          observer.disconnect();
        }
      },
      { threshold: 0.2 }
    );
    observer.observe(node);

    return () => {
      observer.disconnect();
      if (cleanupAnim) cleanupAnim();
    };
  }, [target]);

  return (
    <span ref={elRef} className="tabular-nums">
      {count}
      {suffix}
    </span>
  );
}

/**
 * Isolated Hero Carousel component:
 * Slide timer updates only this component so lower page sections stay untouched.
 */
function HeroSection({ activeMemberCount, onOpenTrial, onBookClass }) {
  const [mounted, setMounted] = useState(false);
  const [activeSlide, setActiveSlide] = useState(0);
  const [exitingSlide, setExitingSlide] = useState(null);
  const [displayedSlide, setDisplayedSlide] = useState(0);
  const [copySwapping, setCopySwapping] = useState(false);
  const [barCycle, setBarCycle] = useState(0);

  const slideRef = useRef(0);
  const parallaxRef = useRef(null);
  const intervalRef = useRef(null);
  const exitTimerRef = useRef(null);
  const copyTimerRef = useRef(null);

  // Trigger Ken Burns zoom on Slide 0 right after initial paint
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

  // Pre-decode all 3 Hero textures into GPU memory on mount (prevents first-switch frame hitch)
  useEffect(() => {
    HERO_SLIDES.forEach((s) => {
      const img = new Image();
      img.src = s.image;
      if (typeof img.decode === 'function') {
        img.decode().catch(() => {});
      }
    });
  }, []);

  // StrictMode-safe transition helper (ZERO side-effects inside React state updaters)
  const goToSlide = useCallback((nextIndex) => {
    const prevIndex = slideRef.current;
    if (prevIndex === nextIndex) return;

    slideRef.current = nextIndex;
    setExitingSlide(prevIndex);
    setActiveSlide(nextIndex);
    setBarCycle((n) => n + 1);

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

  const startAutoPlay = useCallback(() => {
    clearInterval(intervalRef.current);
    const prefersReduced =
      typeof window !== 'undefined' &&
      window.matchMedia &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    if (prefersReduced) return;

    intervalRef.current = setInterval(() => {
      const next = (slideRef.current + 1) % HERO_SLIDES.length;
      goToSlide(next);
    }, 5200);
  }, [goToSlide]);

  useEffect(() => {
    startAutoPlay();
    return () => {
      clearInterval(intervalRef.current);
      clearTimeout(exitTimerRef.current);
      clearTimeout(copyTimerRef.current);
    };
  }, [startAutoPlay]);

  const handleManualSlide = (idx) => {
    goToSlide(idx);
    startAutoPlay();
  };

  const handleHeroMouseMove = (e) => {
    if (!parallaxRef.current) return;
    const rect = e.currentTarget.getBoundingClientRect();
    const x = ((e.clientX - rect.left) / rect.width - 0.5) * 14;
    const y = ((e.clientY - rect.top) / rect.height - 0.5) * 10;
    parallaxRef.current.style.transform = `translate3d(${-x}px, ${-y}px, 0)`;
  };

  const handleHeroMouseLeave = () => {
    if (!parallaxRef.current) return;
    parallaxRef.current.style.transform = 'translate3d(0, 0, 0)';
  };

  const currentCopy = HERO_SLIDES[displayedSlide];

  return (
    <section
      onMouseMove={handleHeroMouseMove}
      onMouseLeave={handleHeroMouseLeave}
      className="relative overflow-hidden bg-[#080B12] px-4 pt-14 pb-16 text-white sm:px-6 lg:px-8 lg:pt-20 lg:pb-20"
    >
      {/* Permanently Mounted Real Photo Layers — Smooth GPU Opacity + Transform Transition (Zero Snap) */}
      {HERO_SLIDES.map((slide, idx) => {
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
                    ? 'scale(1.07) translate3d(-1%, -0.6%, 0)'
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

      {/* Cinematic Gradient Scrim */}
      <div
        className="pointer-events-none absolute inset-0 z-[2]"
        style={{
          background:
            'linear-gradient(95deg, rgba(8,11,18,0.92) 0%, rgba(8,11,18,0.74) 52%, rgba(8,11,18,0.44) 100%)',
        }}
      />
      <div
        className="pointer-events-none absolute inset-0 z-[2]"
        style={{
          background:
            'linear-gradient(180deg, rgba(8,11,18,0.35) 0%, transparent 45%, rgba(8,11,18,0.90) 100%)',
        }}
      />

      <div className="relative z-10 mx-auto max-w-7xl">
        <div className="grid grid-cols-1 items-center gap-10 lg:grid-cols-12">
          {/* Left Kinetic Copy (min-height locked -> 0px vertical layout shift) */}
          <div className="lg:col-span-7">
            <div
              className={`min-h-[235px] transition-all duration-300 sm:min-h-[265px] ${
                copySwapping ? 'translate-y-1.5 opacity-0' : 'translate-y-0 opacity-100'
              }`}
            >
              <div className="inline-flex items-center gap-2 rounded-md border border-[#2DD4BF]/45 bg-[#080B12]/80 px-3 py-1 text-xs font-extrabold uppercase tracking-widest text-[#5EEAD4]">
                <span className="relative flex h-2 w-2">
                  <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-[#2DD4BF] opacity-75" />
                  <span className="relative inline-flex h-2 w-2 rounded-full bg-[#2DD4BF]" />
                </span>
                {currentCopy.code}
              </div>

              <h1 className="mt-5 flex flex-col gap-3.5 text-3xl/[1.35] font-black uppercase tracking-[0.02em] text-white sm:text-4xl/[1.35] lg:text-[46px]/[1.32]">
                <span className="block">{currentCopy.headline}</span>
                <span className="block text-[#2DD4BF]">{currentCopy.highlight}</span>
              </h1>

              <p className="mt-5 max-w-xl text-[15px] leading-relaxed text-[#E5E7EB]">
                {currentCopy.sub}
              </p>
            </div>

            <div className="mt-7 flex flex-wrap items-center gap-3">
              <button
                type="button"
                onClick={onOpenTrial}
                className="inline-flex h-12 items-center gap-2 rounded-lg bg-[#2DD4BF] px-6 text-xs font-black uppercase tracking-wider text-[#080B12] transition hover:-translate-y-0.5 hover:bg-[#5EEAD4] hover:shadow-lg focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white"
              >
                <span>Nhận 3 ngày tập thử miễn phí</span>
                <ArrowRight className="h-4 w-4" />
              </button>
              <a
                href="#zones"
                className="inline-flex h-12 items-center gap-2 rounded-lg border border-white/35 bg-[#080B12]/65 px-6 text-xs font-extrabold uppercase tracking-wider text-white transition hover:bg-white/15"
              >
                Khám phá 5 khu phòng tập
              </a>
            </div>

            {/* Interactive Slide Switcher Progress Bars */}
            <div className="mt-9 grid max-w-md grid-cols-3 gap-3">
              {HERO_SLIDES.map((slide, idx) => (
                <button
                  key={slide.id}
                  type="button"
                  onClick={() => handleManualSlide(idx)}
                  className="group text-left focus-visible:outline-none"
                >
                  <p
                    className={`mb-1.5 text-xs font-bold transition-colors ${
                      idx === activeSlide
                        ? 'text-[#2DD4BF]'
                        : 'text-[#D1D5DB]/75 group-hover:text-white'
                    }`}
                  >
                    {slide.shortLabel}
                  </p>
                  <div className="h-1 overflow-hidden rounded-full bg-white/25">
                    <div
                      key={idx === activeSlide ? `bar-${idx}-${barCycle}` : `bar-${idx}`}
                      className={`h-full rounded-full bg-[#2DD4BF] ${
                        idx === activeSlide
                          ? 'landing-bar-running'
                          : idx < activeSlide
                          ? 'w-full'
                          : 'w-0'
                      }`}
                    />
                  </div>
                </button>
              ))}
            </div>
          </div>

          {/* Right Parallax Floating Telemetry Stack (No heavy backdrop-blur over animating Hero -> locked 60fps) */}
          <div
            ref={parallaxRef}
            className="transition-transform duration-200 ease-out lg:col-span-5"
          >
            <div
              className={`space-y-4 transition-all duration-300 ${
                copySwapping ? 'translate-y-1.5 opacity-0' : 'translate-y-0 opacity-100'
              }`}
            >
              <div className="landing-float-a rounded-2xl border border-[#2DD4BF]/40 bg-[#080B12]/88 p-5 shadow-2xl">
                <div className="flex items-center justify-between text-xs">
                  <span className="inline-flex items-center gap-1.5 font-bold uppercase tracking-wider text-[#5EEAD4]">
                    <Flame className="h-3.5 w-3.5" /> Live Telemetry
                  </span>
                  <span className="font-mono text-[#D1D5DB]">REAL-TIME</span>
                </div>
                <div className="mt-2.5 flex items-baseline justify-between gap-2">
                  <p className="tabular-nums text-3xl font-black text-white">
                    {currentCopy.metricVal}
                  </p>
                  <p className="text-xs text-[#E5E7EB]">{currentCopy.metricLabel}</p>
                </div>
                <svg viewBox="0 0 280 42" className="mt-3 h-10 w-full" fill="none">
                  <path
                    d="M0 28 L42 28 L58 14 L74 36 L94 8 L114 34 L132 22 L175 22 L195 10 L214 32 L238 20 L280 20"
                    stroke="rgba(255,255,255,0.14)"
                    strokeWidth="2"
                  />
                  <path
                    className="landing-energy-wave"
                    d="M0 28 L42 28 L58 14 L74 36 L94 8 L114 34 L132 22 L175 22 L195 10 L214 32 L238 20 L280 20"
                    stroke="#2DD4BF"
                    strokeWidth="2.5"
                    strokeLinecap="round"
                    strokeLinejoin="round"
                  />
                </svg>
              </div>

              <div className="landing-float-b flex items-center justify-between gap-3 rounded-2xl border border-white/20 bg-[#080B12]/90 p-5 shadow-2xl">
                <div className="min-w-0">
                  <span className="inline-flex items-center gap-1.5 text-xs font-bold text-[#2DD4BF]">
                    <span className="h-2 w-2 animate-pulse rounded-full bg-[#2DD4BF]" />
                    {currentCopy.spots}
                  </span>
                  <p className="mt-1 truncate text-sm font-extrabold text-white">
                    {currentCopy.liveClass}
                  </p>
                  <p className="mt-0.5 flex items-center gap-1 text-xs text-[#D1D5DB]">
                    <MapPin className="h-3.5 w-3.5 shrink-0 text-[#5EEAD4]" /> Đại học FPT University TP. Hồ Chí Minh
                  </p>
                </div>
                <button
                  type="button"
                  onClick={onBookClass}
                  className="shrink-0 rounded-lg bg-white px-4 py-2 text-xs font-black uppercase text-[#080B12] transition hover:bg-gray-100"
                >
                  Giữ chỗ
                </button>
              </div>
            </div>
          </div>
        </div>

        {/* Animated KPI Counters Strip */}
        <div className="mt-12 grid grid-cols-2 gap-3.5 border-t border-white/20 pt-7 sm:grid-cols-4">
          {[
            { target: activeMemberCount, suffix: '+', label: 'Hội viên năng động' },
            { target: TRAINING_ZONES.length, suffix: ' Khu', label: 'Không gian chuyên biệt' },
            { target: 98, suffix: '%', label: 'Hài lòng chất lượng HLV' },
            { target: 100, suffix: '%', label: 'Đặt lịch & QR Online' },
          ].map((kpi, idx) => (
            <ScrollReveal
              key={kpi.label}
              delay={idx * 75}
              className="rounded-xl border border-white/15 bg-[#080B12]/75 p-4"
            >
              <p className="text-2xl font-black text-[#2DD4BF] sm:text-3xl">
                <AnimatedCounter target={kpi.target} suffix={kpi.suffix} />
              </p>
              <p className="mt-1 text-xs text-[#E5E7EB]">{kpi.label}</p>
            </ScrollReveal>
          ))}
        </div>
      </div>
    </section>
  );
}

export default function LandingPage() {
  const navigate = useNavigate();
  const { isAuthenticated, homePath, role } = useAuth();
  const { packages, classes, users, sports } = useData();
  const { isDark, toggleTheme } = useTheme();

  const [sportFilter, setSportFilter] = useState('ALL');
  const [openFaq, setOpenFaq] = useState(0);
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [lightboxZone, setLightboxZone] = useState(null);
  const [trialOpen, setTrialOpen] = useState(false);
  const [trialForm] = Form.useForm();

  // Ưu tiên 100% dữ liệu thật từ BE sau khi đăng nhập; khách vãng lai chưa đăng nhập (BE khóa [Authorize]) tự hiển thị danh mục giới thiệu
  const displayPackages = useMemo(
    () => (packages && packages.length > 0 ? packages : MOCK_PACKAGES),
    [packages]
  );

  const displayClasses = useMemo(
    () => (classes && classes.length > 0 ? classes : MOCK_CLASSES),
    [classes]
  );

  const displayUsers = useMemo(
    () => (users && users.some((u) => u.role === ROLES.COACH) ? users : MOCK_USERS),
    [users]
  );

  const displaySports = useMemo(
    () => (sports && sports.length > 0 ? sports : MOCK_SPORTS),
    [sports]
  );

  const activePackages = useMemo(
    () => displayPackages.filter((p) => p.status === 'Active'),
    [displayPackages]
  );

  const baseMonthlyPrice = useMemo(() => {
    const monthlyPkg = activePackages.find((p) => p.durationDays <= 35);
    return monthlyPkg ? monthlyPkg.price : 550000;
  }, [activePackages]);

  const coaches = useMemo(() => {
    return displayUsers
      .filter((u) => u.role === ROLES.COACH && u.status === 'Active')
      .map((coach) => {
        const assignedCount = displayClasses.filter((c) => c.coachId === coach.id).length;
        return {
          ...coach,
          assignedCount,
        };
      });
  }, [displayUsers, displayClasses]);

  const availableSportNames = useMemo(() => {
    const set = new Set(displayClasses.map((c) => c.sportName).filter(Boolean));
    return ['ALL', ...Array.from(set)];
  }, [displayClasses]);

  const filteredClasses = useMemo(() => {
    if (sportFilter === 'ALL') return displayClasses;
    return displayClasses.filter((c) => c.sportName === sportFilter);
  }, [displayClasses, sportFilter]);

  const activeMemberCount = useMemo(() => {
    const sum = displayPackages.reduce((acc, p) => acc + (p.activeMembers || 0), 0);
    return sum > 0 ? sum : 300;
  }, [displayPackages]);

  // Cursor spotlight glow on cards (direct CSS var update, zero re-renders)
  const handleCardMouseMove = (e) => {
    const rect = e.currentTarget.getBoundingClientRect();
    e.currentTarget.style.setProperty('--mx', `${e.clientX - rect.left}px`);
    e.currentTarget.style.setProperty('--my', `${e.clientY - rect.top}px`);
  };

  const handleBookClassAction = useCallback(() => {
    if (isAuthenticated && role === ROLES.MEMBER) {
      navigate('/member/classes');
      return;
    }
    if (isAuthenticated) {
      notify.info('Vui lòng đăng nhập bằng tài khoản Hội viên (Member) để đặt lớp học.');
    }
    navigate('/login');
  }, [isAuthenticated, role, navigate]);

  const handleSelectPackageAction = () => {
    if (isAuthenticated && role === ROLES.MEMBER) {
      navigate('/member/packages');
      return;
    }
    if (isAuthenticated) {
      notify.info('Vui lòng đăng nhập bằng tài khoản Hội viên (Member) để đăng ký gói tập.');
    }
    navigate('/login');
  };

  const handleAiCoachAction = () => {
    navigate('/login');
  };

  const handleTrialSubmit = (values) => {
    notify.success(
      `Đã ghi nhận vé tập thử 3 ngày (${values.sport}) cho ${values.fullName}! Lễ tân SportHub sẽ liên hệ xác nhận sớm.`
    );
    trialForm.resetFields();
    setTrialOpen(false);
  };

  return (
    <div className="min-h-screen bg-white text-[#111827] transition-colors dark:bg-[#080A0F] dark:text-[#F3F4F6]">
      {/* Bold Kinetic Sticky Header */}
      <header className="sticky top-0 z-40 border-b border-white/10 bg-[#080B12]/90 text-white backdrop-blur-md">
        <div className="mx-auto flex h-16 max-w-7xl items-center justify-between px-4 sm:px-6 lg:px-8">
          <button
            type="button"
            onClick={() => window.scrollTo({ top: 0, behavior: 'smooth' })}
            className="flex items-center gap-2.5 rounded-lg focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#2DD4BF]"
          >
            <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#14B8A6] text-[#080B12]">
              <svg viewBox="0 0 24 24" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth="2.8">
                <path d="M5 17L10 7l4 6 5-8" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
            </div>
            <span className="text-[15px] font-black tracking-[0.14em] text-white">SPORTHUB</span>
          </button>

          <nav className="hidden items-center gap-7 text-xs font-bold uppercase tracking-wider text-[#9CA3AF] md:flex">
            {NAV_LINKS.map((link) => (
              <a
                key={link.href}
                href={link.href}
                className="transition hover:text-[#2DD4BF] focus-visible:text-[#2DD4BF] focus-visible:outline-none"
              >
                {link.label}
              </a>
            ))}
          </nav>

          <div className="flex items-center gap-2">
            <Tooltip title={isDark ? 'Chuyển sang chế độ Sáng' : 'Chuyển sang chế độ Tối'}>
              <button
                type="button"
                onClick={toggleTheme}
                aria-label="Chuyển đổi Dark Mode"
                className="flex h-9 w-9 items-center justify-center rounded-lg border border-white/15 bg-white/5 text-[#D1D5DB] transition hover:border-[#2DD4BF]/50 hover:text-[#2DD4BF] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#2DD4BF]"
              >
                {isDark ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
              </button>
            </Tooltip>

            <button
              type="button"
              onClick={() => setTrialOpen(true)}
              className="hidden h-9 items-center rounded-lg border border-[#2DD4BF]/50 px-3.5 text-xs font-bold uppercase tracking-wide text-[#5EEAD4] transition hover:bg-[#14B8A6]/15 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#2DD4BF] xl:inline-flex"
            >
              Tập thử 3 ngày
            </button>

            <button
              type="button"
              onClick={() => navigate('/login')}
              className="hidden h-9 items-center rounded-lg border border-white/15 bg-white/5 px-3.5 text-xs font-bold text-[#E5E7EB] transition hover:border-white/35 hover:bg-white/10 hover:text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#2DD4BF] sm:inline-flex"
            >
              Đăng nhập
            </button>

            <button
              type="button"
              onClick={() => navigate(isAuthenticated ? homePath : '/login')}
              className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#2DD4BF] px-4 text-xs font-black uppercase tracking-wide text-[#080B12] transition hover:bg-[#5EEAD4] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-white"
            >
              <span>{isAuthenticated ? 'Vào hệ thống' : 'Trải nghiệm'}</span>
            </button>

            <button
              type="button"
              onClick={() => setMobileMenuOpen((prev) => !prev)}
              aria-label="Mở menu điều hướng"
              className="flex h-9 w-9 items-center justify-center rounded-lg border border-white/15 text-gray-300 transition hover:text-white md:hidden"
            >
              {mobileMenuOpen ? <X className="h-4 w-4" /> : <Menu className="h-4 w-4" />}
            </button>
          </div>
        </div>

        {/* Mobile Navigation Drawer */}
        {mobileMenuOpen && (
          <div className="border-t border-white/10 bg-[#0B0F19] px-4 py-4 md:hidden">
            <nav className="flex flex-col gap-2.5 text-xs font-bold uppercase tracking-wider text-gray-300">
              {NAV_LINKS.map((link) => (
                <a
                  key={link.href}
                  href={link.href}
                  onClick={() => setMobileMenuOpen(false)}
                  className="rounded-lg px-3 py-2 transition hover:bg-white/5 hover:text-[#2DD4BF]"
                >
                  {link.label}
                </a>
              ))}
              <button
                type="button"
                onClick={() => {
                  setMobileMenuOpen(false);
                  navigate('/login');
                }}
                className="mt-1 rounded-lg border border-white/20 px-3 py-2.5 text-left text-white"
              >
                Đăng nhập / Đổi tài khoản
              </button>
              <button
                type="button"
                onClick={() => {
                  setMobileMenuOpen(false);
                  setTrialOpen(true);
                }}
                className="rounded-lg border border-[#2DD4BF]/50 px-3 py-2.5 text-left text-[#5EEAD4]"
              >
                Đăng ký tập thử 3 ngày miễn phí
              </button>
            </nav>
          </div>
        )}
      </header>

      {/* SECTION 1: ISOLATED KINETIC HERO */}
      <HeroSection
        activeMemberCount={activeMemberCount}
        onOpenTrial={() => setTrialOpen(true)}
        onBookClass={handleBookClassAction}
      />

      {/* DUAL-ROW COUNTER-SCROLLING KINETIC MARQUEE */}
      <div className="overflow-hidden border-y border-[#2DD4BF]/40 bg-[#0F766E] py-3 text-white">
        <div className="landing-marquee-l gap-8 text-xs font-black uppercase tracking-[0.2em]">
          {[...MARQUEE_ROW_1, ...MARQUEE_ROW_1].map((item, idx) => (
            <span key={`${item}-${idx}`} className="flex items-center gap-8">
              <span>{item}</span>
              <Zap className="h-3.5 w-3.5 text-[#5EEAD4]" />
            </span>
          ))}
        </div>
      </div>
      <div className="overflow-hidden border-b border-[#E5E7EB] bg-[#F3F4F6] py-2.5 text-[#374151] dark:border-[#1E2330] dark:bg-[#0E1117] dark:text-[#9CA3AF]">
        <div className="landing-marquee-r gap-8 text-xs font-bold uppercase tracking-[0.16em]">
          {[...MARQUEE_ROW_2, ...MARQUEE_ROW_2].map((item, idx) => (
            <span key={`${item}-${idx}`} className="flex items-center gap-8">
              <span>{item}</span>
              <span className="text-[#0F766E] dark:text-[#2DD4BF]">◆</span>
            </span>
          ))}
        </div>
      </div>

      {/* SECTION 2: 5 REAL GYM PHOTOS — ACTION BENTO GALLERY WITH HOVER ZOOM + LIGHTBOX */}
      <section id="zones" className="scroll-mt-16 mx-auto max-w-7xl px-4 py-16 sm:px-6 lg:px-8 lg:py-20">
        <ScrollReveal
          delay={0}
          className="mb-8 flex flex-col justify-between gap-3 sm:flex-row sm:items-end"
        >
          <div>
            <p className="text-xs font-black uppercase tracking-[0.14em] text-[#0F766E] dark:text-[#2DD4BF]">
              5 Real Training Spaces
            </p>
            <h2 className="mt-1.5 text-3xl font-black uppercase tracking-[0.01em] leading-snug text-[#111827] dark:text-white">
              Không gian phòng tập chuẩn Flagship
            </h2>
          </div>
          <span className="text-xs font-medium text-[#6B7280] dark:text-[#9CA3AF]">
            Bấm vào từng ảnh để xem phóng to toàn màn hình
          </span>
        </ScrollReveal>

        <div className="grid grid-cols-1 gap-5 md:grid-cols-12">
          {TRAINING_ZONES.map((zone, idx) => (
            <ScrollReveal
              key={zone.id}
              delay={idx * 80}
              role="button"
              tabIndex={0}
              onClick={() => setLightboxZone(zone)}
              onKeyDown={(e) => {
                if (e.key === 'Enter' || e.key === ' ') {
                  e.preventDefault();
                  setLightboxZone(zone);
                }
              }}
              onMouseMove={handleCardMouseMove}
              className={`landing-glow-card group flex cursor-pointer flex-col justify-between rounded-2xl border border-[#E5E7EB] bg-[#F9FAFB] hover:-translate-y-1 hover:shadow-xl focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[#0F766E] dark:border-[#242938] dark:bg-[#11141B] ${zone.span}`}
            >
              <div className={`relative overflow-hidden ${zone.height}`}>
                <img
                  src={zone.image}
                  alt={zone.title}
                  loading="lazy"
                  className="h-full w-full object-cover transition-transform duration-700 ease-out group-hover:scale-105"
                />
                <div
                  className="pointer-events-none absolute inset-0"
                  style={{
                    background:
                      'linear-gradient(180deg, rgba(8,11,18,0.12) 0%, rgba(8,11,18,0.76) 100%)',
                  }}
                />
                <span className="absolute top-3 left-3 rounded-md border border-[#2DD4BF]/40 bg-[#080B12]/75 px-2.5 py-1 text-xs font-black uppercase text-[#5EEAD4] backdrop-blur-md">
                  {zone.tag}
                </span>
                <span className="absolute right-3 bottom-3 inline-flex items-center gap-1 rounded-md bg-white/15 px-2.5 py-1 text-xs font-semibold text-white opacity-0 backdrop-blur-md transition group-hover:opacity-100">
                  <Maximize2 className="h-3 w-3" /> Phóng to
                </span>
                <div className="absolute right-24 bottom-3 left-3 text-white">
                  <p className="text-xs font-semibold text-[#99F6E4]">{zone.capacity}</p>
                  <h3 className="mt-0.5 text-base font-extrabold leading-snug">{zone.title}</h3>
                </div>
              </div>
              <div className="relative z-10 p-4">
                <p className="text-xs leading-relaxed text-[#4B5563] dark:text-[#9CA3AF]">
                  {zone.desc}
                </p>
              </div>
            </ScrollReveal>
          ))}

          {/* Full-width AI Energy Spotlight Banner */}
          <ScrollReveal
            delay={180}
            onMouseMove={handleCardMouseMove}
            className="landing-glow-card flex flex-col justify-between gap-6 rounded-2xl border border-[#2DD4BF]/35 p-6 text-white md:col-span-12 md:flex-row md:items-center lg:p-7"
            style={{
              background: 'linear-gradient(120deg, #080B12 0%, #0F3D3E 62%, #0F766E 100%)',
            }}
          >
            <div className="relative z-10 max-w-2xl">
              <span className="inline-flex items-center gap-1.5 rounded-md bg-[#2DD4BF] px-2.5 py-0.5 text-xs font-black uppercase text-[#080B12]">
                <Sparkles className="h-3.5 w-3.5" /> AI SportHub Coach
              </span>
              <h3 className="mt-2.5 text-xl font-black uppercase tracking-[0.01em] leading-snug">
                Tối ưu từng buổi tập bằng trí tuệ nhân tạo
              </h3>
              <p className="mt-1.5 text-xs leading-relaxed text-[#E5E7EB]">
                AI phân tích lịch sử điểm danh, mục tiêu cá nhân và hỗ trợ HLV tạo giáo án 1-click — giúp mọi hội viên tập đúng kỹ thuật và thấy rõ tiến độ mỗi tuần.
              </p>
            </div>
            <button
              type="button"
              onClick={handleAiCoachAction}
              className="relative z-10 inline-flex shrink-0 items-center gap-2 rounded-lg bg-white px-5 py-3 text-xs font-black uppercase tracking-wider text-[#080B12] transition hover:bg-gray-100"
            >
              <span>Trải nghiệm AI Coach</span>
              <ArrowRight className="h-4 w-4" />
            </button>
          </ScrollReveal>
        </div>
      </section>

      {/* SECTION 3: LIVE CAPACITY SCHEDULE WITH SPORT FILTER */}
      <section
        id="schedule"
        className="scroll-mt-16 border-y border-[#E5E7EB] bg-[#F6F7F9] py-16 dark:border-[#1E2330] dark:bg-[#0E1117] lg:py-20"
      >
        <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8">
          <ScrollReveal
            delay={0}
            className="mb-8 flex flex-col justify-between gap-4 md:flex-row md:items-end"
          >
            <div>
              <p className="text-xs font-black uppercase tracking-[0.14em] text-[#0F766E] dark:text-[#2DD4BF]">
                Live Capacity
              </p>
              <h2 className="mt-1.5 text-3xl font-black uppercase tracking-[0.01em] leading-snug text-[#111827] dark:text-white">
                Lớp tập đang mở — giữ chỗ ngay
              </h2>
            </div>

            <div className="flex flex-wrap gap-2">
              {availableSportNames.map((sp) => {
                const active = sportFilter === sp;
                return (
                  <button
                    key={sp}
                    type="button"
                    onClick={() => setSportFilter(sp)}
                    className={`rounded-lg border px-3.5 py-1.5 text-xs font-extrabold uppercase tracking-wide transition ${
                      active
                        ? 'border-[#0F766E] bg-[#0F766E] text-white'
                        : 'border-[#E5E7EB] bg-white text-[#4B5563] hover:border-[#0F766E] dark:border-[#242938] dark:bg-[#141822] dark:text-[#9CA3AF] dark:hover:border-[#2DD4BF]'
                    }`}
                  >
                    {sp === 'ALL' ? 'Tất cả bộ môn' : sp}
                  </button>
                );
              })}
            </div>
          </ScrollReveal>

          <div className="grid grid-cols-1 gap-5 md:grid-cols-2 lg:grid-cols-4">
            {filteredClasses.map((cls, idx) => {
              const capacity = cls.capacity || 1;
              const enrolled = cls.enrolled || 0;
              const pct = Math.min(100, Math.round((enrolled / capacity) * 100));
              const isFull = enrolled >= capacity || cls.status === 'Full';
              const remaining = Math.max(0, capacity - enrolled);

              return (
                <ScrollReveal
                  key={cls.id}
                  delay={idx * 75}
                  onMouseMove={handleCardMouseMove}
                  className="landing-glow-card flex flex-col justify-between rounded-xl border border-[#E5E7EB] bg-white p-5 hover:-translate-y-1 hover:shadow-lg dark:border-[#242938] dark:bg-[#11141B]"
                >
                  <div className="relative z-10">
                    <div className="flex items-center justify-between gap-2">
                      <span className="text-xs font-black uppercase text-[#0F766E] dark:text-[#2DD4BF]">
                        {cls.sportName}
                      </span>
                      <span
                        className={`rounded-md px-2 py-0.5 text-xs font-bold ${
                          isFull
                            ? 'bg-[#FEE2E2] text-[#B91C1C] dark:bg-[#7F1D1D]/40 dark:text-[#FCA5A5]'
                            : 'bg-[#CCFBF1] text-[#0F766E] dark:bg-[#134E4A] dark:text-[#5EEAD4]'
                        }`}
                      >
                        {isFull ? 'FULL' : `CÒN ${remaining}`}
                      </span>
                    </div>

                    <h3 className="mt-2.5 text-[15px] font-extrabold leading-snug text-[#111827] dark:text-white">
                      {cls.name}
                    </h3>

                    <div className="mt-3 space-y-1.5 text-xs text-[#4B5563] dark:text-[#9CA3AF]">
                      <p className="flex items-center gap-1.5 font-medium">
                        <Clock className="h-3.5 w-3.5 shrink-0 text-[#0F766E] dark:text-[#2DD4BF]" />
                        {cls.dayOfWeek} · {cls.startTime}–{cls.endTime}
                      </p>
                      <p className="flex items-center gap-1.5">
                        <MapPin className="h-3.5 w-3.5 shrink-0 text-[#9CA3AF]" />
                        {cls.roomName}
                      </p>
                      <p className="flex items-center gap-1.5">
                        <Users className="h-3.5 w-3.5 shrink-0 text-[#9CA3AF]" />
                        HLV {cls.coachName}
                      </p>
                    </div>
                  </div>

                  <div className="relative z-10 mt-5 border-t border-[#F1F3F5] pt-3.5 dark:border-[#1E2330]">
                    <div className="mb-1.5 flex items-center justify-between text-xs">
                      <span className="text-[#6B7280] dark:text-[#9CA3AF]">Sĩ số hiện tại</span>
                      <span className="tabular-nums font-extrabold text-[#111827] dark:text-white">
                        {enrolled}/{capacity}
                      </span>
                    </div>
                    <div className="h-2 w-full overflow-hidden rounded-full bg-[#E5E7EB] dark:bg-[#242938]">
                      <div
                        className={`h-full rounded-full transition-all duration-700 ${
                          isFull ? 'bg-[#EF4444]' : 'bg-[#14B8A6]'
                        }`}
                        style={{ width: `${pct}%` }}
                      />
                    </div>
                    <button
                      type="button"
                      onClick={handleBookClassAction}
                      className={`mt-3.5 w-full rounded-lg py-2 text-xs font-extrabold uppercase tracking-wide transition ${
                        isFull
                          ? 'bg-[#F3F4F6] text-[#6B7280] hover:bg-[#E5E7EB] dark:bg-[#1B202C] dark:text-[#9CA3AF]'
                          : 'bg-[#0F766E] text-white hover:bg-[#115E59]'
                      }`}
                    >
                      {isFull ? 'Xem lớp tương tự' : 'Giữ chỗ ngay'}
                    </button>
                  </div>
                </ScrollReveal>
              );
            })}
          </div>
        </div>
      </section>

      {/* SECTION 4: PRO COACHING SQUAD */}
      <section id="coaches" className="scroll-mt-16 mx-auto max-w-7xl px-4 py-16 sm:px-6 lg:px-8 lg:py-20">
        <ScrollReveal delay={0} className="mb-8">
          <p className="text-xs font-black uppercase tracking-[0.14em] text-[#0F766E] dark:text-[#2DD4BF]">
            Pro Coaching Squad
          </p>
          <h2 className="mt-1.5 text-3xl font-black uppercase tracking-[0.01em] leading-snug text-[#111827] dark:text-white">
            Đội ngũ HLV dẫn dắt hiệu suất
          </h2>
        </ScrollReveal>

        <div className="grid grid-cols-1 gap-5 md:grid-cols-3">
          {coaches.map((coach, idx) => (
            <ScrollReveal
              key={coach.id}
              delay={idx * 90}
              onMouseMove={handleCardMouseMove}
              className="landing-glow-card rounded-2xl border border-[#E5E7EB] bg-white p-6 hover:-translate-y-1 hover:shadow-lg dark:border-[#242938] dark:bg-[#11141B]"
            >
              <div className="relative z-10 flex items-center justify-between">
                <div className="flex h-12 w-12 items-center justify-center rounded-xl border border-[#2DD4BF]/40 bg-[#080B12] text-sm font-black text-[#2DD4BF]">
                  {coach.avatar || coach.fullName?.charAt(0)}
                </div>
                <span className="inline-flex items-center gap-1 rounded-md bg-[#0F766E]/15 px-2.5 py-1 text-xs font-black text-[#0F766E] dark:bg-[#134E4A] dark:text-[#5EEAD4]">
                  <Award className="h-3.5 w-3.5" /> PRO COACH
                </span>
              </div>
              <h3 className="relative z-10 mt-4 text-base font-extrabold text-[#111827] dark:text-white">
                {coach.fullName}
              </h3>
              <p className="relative z-10 mt-0.5 text-xs font-bold text-[#0F766E] dark:text-[#2DD4BF]">
                {coach.specialty || 'Huấn luyện viên chuyên nghiệp'}
              </p>
              <div className="relative z-10 mt-4 flex items-center justify-between border-t border-[#F1F3F5] pt-3 text-xs text-[#6B7280] dark:border-[#1E2330] dark:text-[#9CA3AF]">
                <span className="flex items-center gap-1.5">
                  <CalendarDays className="h-3.5 w-3.5" />
                  {coach.assignedCount > 0
                    ? `Phụ trách ${coach.assignedCount} lớp tuần này`
                    : 'Nhận kèm PT 1-1'}
                </span>
                <button
                  type="button"
                  onClick={handleBookClassAction}
                  className="font-bold text-[#0F766E] hover:underline dark:text-[#2DD4BF]"
                >
                  Xem lịch →
                </button>
              </div>
            </ScrollReveal>
          ))}
        </div>
      </section>

      {/* SECTION 5: MEMBERSHIP PRICING WITH MONTHLY ANCHOR */}
      <section
        id="membership"
        className="scroll-mt-16 border-y border-[#E5E7EB] bg-[#F6F7F9] py-16 dark:border-[#1E2330] dark:bg-[#0E1117] lg:py-20"
      >
        <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8">
          <ScrollReveal delay={0} className="mb-10 max-w-2xl">
            <p className="text-xs font-black uppercase tracking-[0.14em] text-[#0F766E] dark:text-[#2DD4BF]">
              Membership Tiers
            </p>
            <h2 className="mt-1.5 text-3xl font-black uppercase tracking-[0.01em] leading-snug text-[#111827] dark:text-white">
              Chọn gói tập — bắt đầu ngay hôm nay
            </h2>
          </ScrollReveal>

          <div className="grid grid-cols-1 gap-6 md:grid-cols-3">
            {activePackages.map((pkg, idx) => {
              const isFeatured = idx === 1;
              const months = Math.max(1, Math.round((pkg.durationDays || 30) / 30));
              const perMonth = Math.round(pkg.price / months);
              const savingPct =
                months > 1 && baseMonthlyPrice > 0
                  ? Math.max(0, Math.round((1 - perMonth / baseMonthlyPrice) * 100))
                  : 0;

              return (
                <ScrollReveal
                  key={pkg.id}
                  delay={idx * 90}
                  onMouseMove={handleCardMouseMove}
                  className={`landing-glow-card flex flex-col justify-between rounded-2xl border p-7 hover:-translate-y-1.5 ${
                    isFeatured
                      ? 'border-[#14B8A6] bg-[#0F766E] text-white shadow-xl'
                      : 'border-[#E5E7EB] bg-white text-[#111827] dark:border-[#242938] dark:bg-[#11141B] dark:text-white'
                  }`}
                >
                  <div className="relative z-10">
                    <div className="flex items-center justify-between gap-2">
                      <h3 className="text-sm font-black uppercase tracking-wide">{pkg.name}</h3>
                      {isFeatured ? (
                        <span className="rounded-md bg-[#080B12] px-2.5 py-0.5 text-xs font-black text-[#2DD4BF]">
                          PHỔ BIẾN{savingPct > 0 ? ` · -${savingPct}%` : ''}
                        </span>
                      ) : savingPct > 0 ? (
                        <span className="rounded-md bg-[#0F766E]/15 px-2.5 py-0.5 text-xs font-black text-[#0F766E] dark:bg-[#134E4A] dark:text-[#5EEAD4]">
                          TIẾT KIỆM {savingPct}%
                        </span>
                      ) : null}
                    </div>

                    <div className="mt-5 flex items-baseline gap-1.5">
                      <span className="tabular-nums text-3xl font-black tracking-tight">
                        {formatVND(pkg.price)}
                      </span>
                      <span
                        className={`text-xs ${
                          isFeatured ? 'text-[#CCFBF1]' : 'text-[#6B7280] dark:text-[#9CA3AF]'
                        }`}
                      >
                        / {pkg.durationDays} ngày
                      </span>
                    </div>

                    <p
                      className={`mt-1 text-xs font-bold ${
                        isFeatured ? 'text-[#99F6E4]' : 'text-[#0F766E] dark:text-[#2DD4BF]'
                      }`}
                    >
                      Quy đổi chỉ ~{formatVND(perMonth)} / tháng
                    </p>

                    <p
                      className={`mt-4 text-xs leading-relaxed ${
                        isFeatured ? 'text-[#F0FDF9]' : 'text-[#4B5563] dark:text-[#9CA3AF]'
                      }`}
                    >
                      {pkg.description}
                    </p>

                    <ul className="mt-6 space-y-2.5 text-xs">
                      {[
                        `Thời hạn sử dụng liên tục ${pkg.durationDays} ngày`,
                        pkg.maxClassesPerWeek >= 99
                          ? 'Không giới hạn số lớp học nhóm mỗi tuần'
                          : `Tham gia tối đa ${pkg.maxClassesPerWeek} lớp học nhóm / tuần`,
                        'Đặt lịch & quản lý tiến độ cùng AI SportHub 24/7',
                      ].map((perk) => (
                        <li key={perk} className="flex items-center gap-2 font-medium">
                          <Check
                            className={`h-4 w-4 shrink-0 ${
                              isFeatured ? 'text-[#5EEAD4]' : 'text-[#0F766E] dark:text-[#2DD4BF]'
                            }`}
                          />
                          <span
                            className={
                              isFeatured ? 'text-[#F0FDF9]' : 'text-[#374151] dark:text-[#D1D5DB]'
                            }
                          >
                            {perk}
                          </span>
                        </li>
                      ))}
                    </ul>
                  </div>

                  <button
                    type="button"
                    onClick={handleSelectPackageAction}
                    className={`relative z-10 mt-8 w-full rounded-lg py-2.5 text-xs font-black uppercase tracking-wider transition ${
                      isFeatured
                        ? 'bg-white text-[#080B12] hover:bg-gray-100'
                        : 'bg-[#080B12] text-[#2DD4BF] hover:bg-[#111827] dark:bg-[#2DD4BF] dark:text-[#080B12] dark:hover:bg-[#5EEAD4]'
                    }`}
                  >
                    Đăng ký gói này
                  </button>
                </ScrollReveal>
              );
            })}
          </div>
        </div>
      </section>

      {/* SECTION 6: FAQ ACCORDION */}
      <section id="faq" className="scroll-mt-16 mx-auto max-w-4xl px-4 py-16 sm:px-6 lg:px-8">
        <ScrollReveal delay={0} className="mb-7 text-center">
          <p className="text-xs font-black uppercase tracking-[0.14em] text-[#0F766E] dark:text-[#2DD4BF]">
            Giải đáp nhanh
          </p>
          <h2 className="mt-1.5 text-2xl font-black uppercase tracking-[0.01em] leading-snug text-[#111827] dark:text-white">
            Câu hỏi thường gặp
          </h2>
        </ScrollReveal>

        <div className="space-y-3">
          {FAQS.map((item, idx) => {
            const isOpen = openFaq === idx;
            return (
              <ScrollReveal
                key={item.q}
                delay={idx * 60}
                className="rounded-xl border border-[#E5E7EB] bg-white dark:border-[#242938] dark:bg-[#11141B]"
              >
                <button
                  type="button"
                  onClick={() => setOpenFaq(isOpen ? -1 : idx)}
                  className="flex w-full items-center justify-between gap-4 px-5 py-4 text-left text-sm font-bold text-[#111827] focus-visible:outline-none dark:text-white"
                >
                  <span>{item.q}</span>
                  <ChevronDown
                    className={`h-4 w-4 shrink-0 text-[#0F766E] transition-transform duration-200 dark:text-[#2DD4BF] ${
                      isOpen ? 'rotate-180' : ''
                    }`}
                  />
                </button>
                {isOpen && (
                  <div className="border-t border-[#F1F3F5] px-5 pt-3 pb-4 text-xs leading-relaxed text-[#4B5563] dark:border-[#1E2330] dark:text-[#9CA3AF]">
                    {item.a}
                  </div>
                )}
              </ScrollReveal>
            );
          })}
        </div>
      </section>

      {/* COMPLETE 4-COLUMN FOOTER */}
      <footer className="border-t border-[#1E2330] bg-[#080B12] text-[#D1D5DB]">
        <div className="mx-auto grid max-w-7xl grid-cols-1 gap-8 px-4 py-12 text-xs sm:grid-cols-2 sm:px-6 lg:grid-cols-4 lg:px-8">
          <div>
            <div className="flex items-center gap-2">
              <div className="flex h-7 w-7 items-center justify-center rounded-md bg-[#14B8A6] text-[#080B12]">
                <svg viewBox="0 0 24 24" className="h-3.5 w-3.5" fill="none" stroke="currentColor" strokeWidth="2.8">
                  <path d="M5 17L10 7l4 6 5-8" strokeLinecap="round" strokeLinejoin="round" />
                </svg>
              </div>
              <span className="text-sm font-black tracking-[0.14em] text-white">SPORTHUB</span>
            </div>
            <p className="mt-3 leading-relaxed text-[#9CA3AF]">
              Trung tâm Thể thao & Nền tảng Quản trị Huấn luyện thông minh kết hợp đặt lịch thời gian thực và trợ lý AI.
            </p>
          </div>

          <div>
            <p className="font-bold uppercase tracking-wider text-white">5 Khu tập chuyên biệt</p>
            <ul className="mt-3 space-y-2 text-[#9CA3AF]">
              <li>Strength & Power Racks Floor</li>
              <li>Boxing & Kickfit Combat Arena</li>
              <li>Studio Zen Yoga & Pilates</li>
              <li>Cardio Panorama & Hồ bơi 4 mùa 25m</li>
            </ul>
          </div>

          <div>
            <p className="font-bold uppercase tracking-wider text-white">Chi nhánh Flagship</p>
            <div className="mt-3 space-y-2 text-[#9CA3AF]">
              <p className="flex items-start gap-2">
                <MapPin className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[#2DD4BF]" /> Đại học FPT University TP. Hồ Chí Minh
              </p>
              <p className="flex items-center gap-2">
                <Clock className="h-3.5 w-3.5 text-[#2DD4BF]" /> 05:30 – 22:00 hằng ngày
              </p>
              <p className="flex items-center gap-2 font-bold text-[#2DD4BF]">
                <Phone className="h-3.5 w-3.5" /> Hotline: 1900 6868
              </p>
            </div>
          </div>

          <div>
            <p className="font-bold uppercase tracking-wider text-white">Bắt đầu ngay hôm nay</p>
            <p className="mt-3 leading-relaxed text-[#9CA3AF]">
              Nhận vé tập thử 3 ngày miễn phí kèm buổi đo InBody và tư vấn lộ trình cùng HLV.
            </p>
            <button
              type="button"
              onClick={() => setTrialOpen(true)}
              className="mt-4 rounded-lg bg-[#2DD4BF] px-4 py-2.5 text-xs font-black uppercase tracking-wide text-[#080B12] transition hover:bg-[#5EEAD4]"
            >
              Đăng ký tập thử miễn phí
            </button>
          </div>
        </div>
        <div className="border-t border-white/10 py-4 text-center text-xs text-[#6B7280]">
          © 2026 SportHub Center · SWP391 Sports Center Management System.
        </div>
      </footer>

      {/* PHOTO LIGHTBOX MODAL */}
      <Modal
        open={Boolean(lightboxZone)}
        onCancel={() => setLightboxZone(null)}
        footer={null}
        width={860}
        centered
        styles={{ body: { padding: 0 } }}
      >
        {lightboxZone && (
          <div className="overflow-hidden rounded-xl">
            <img
              src={lightboxZone.image}
              alt={lightboxZone.title}
              className="max-h-[65vh] w-full object-cover"
            />
            <div className="p-5">
              <p className="text-xs font-black uppercase tracking-wider text-[#0F766E] dark:text-[#2DD4BF]">
                {lightboxZone.tag} · {lightboxZone.capacity}
              </p>
              <h3 className="mt-1 text-lg font-bold text-[#111827] dark:text-white">
                {lightboxZone.title}
              </h3>
              <p className="mt-1.5 text-sm leading-relaxed text-[#4B5563] dark:text-[#9CA3AF]">
                {lightboxZone.desc}
              </p>
            </div>
          </div>
        )}
      </Modal>

      {/* FREE 3-DAY TRIAL REGISTRATION MODAL */}
      <Modal
        open={trialOpen}
        onCancel={() => setTrialOpen(false)}
        footer={null}
        title="Đăng ký tập thử 3 ngày miễn phí"
        centered
      >
        <p className="mb-4 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
          Trải nghiệm trọn vẹn 5 khu phòng tập, lớp nhóm và đo chỉ số InBody miễn phí cùng HLV SportHub.
        </p>
        <Form form={trialForm} layout="vertical" onFinish={handleTrialSubmit} requiredMark={false}>
          <Form.Item
            name="fullName"
            label="Họ và tên"
            rules={[{ required: true, message: 'Vui lòng nhập họ và tên' }]}
          >
            <Input placeholder="Nguyễn Văn A" />
          </Form.Item>
          <Form.Item
            name="phone"
            label="Số điện thoại"
            rules={[
              { required: true, message: 'Vui lòng nhập số điện thoại' },
              { pattern: /^[0-9+\s-]{9,15}$/, message: 'Số điện thoại không hợp lệ' },
            ]}
          >
            <Input placeholder="0901 234 567" />
          </Form.Item>
          <Form.Item
            name="sport"
            label="Bộ môn quan tâm"
            initialValue={displaySports[0]?.name || 'Gym & CrossFit'}
          >
            <Select
              options={
                displaySports.length > 0
                  ? displaySports.map((s) => ({ value: s.name, label: s.name }))
                  : [
                      { value: 'Gym & CrossFit', label: 'Gym & CrossFit' },
                      { value: 'Boxing & Kickfit', label: 'Boxing & Kickfit' },
                      { value: 'Yoga & Pilates', label: 'Yoga & Pilates' },
                      { value: 'Bơi lội', label: 'Bơi lội' },
                    ]
              }
            />
          </Form.Item>
          <Button type="primary" htmlType="submit" block size="large" className="font-bold">
            Xác nhận nhận vé tập thử 3 ngày
          </Button>
        </Form>
      </Modal>

      <AiAssistantWidget />
    </div>
  );
}
