import { Button, Tooltip } from 'antd';
import { useNavigate } from 'react-router-dom';
import { ArrowRight, ArrowUpRight, CalendarDays, Check, Clock, MapPin, Moon, ShieldCheck, Sun, Users } from 'lucide-react';
import { useAuth } from '@/contexts/AuthContext';
import { useData } from '@/contexts/DataContext';
import { useTheme } from '@/contexts/ThemeContext';
import { formatVND } from '@/utils/format';
import AiAssistantWidget from '@/components/ai/AiAssistantWidget';

export default function LandingPage() {
  const navigate = useNavigate();
  const { isAuthenticated, homePath } = useAuth();
  const { packages, classes } = useData();
  const { isDark, toggleTheme } = useTheme();

  const activePackages = packages.filter((p) => p.status === 'Active');
  const openClasses = classes.slice(0, 4);

  return (
    <div className="min-h-screen bg-white text-[#111827] transition-colors dark:bg-[#0A0C10] dark:text-[#F3F4F6]">
      {/* Executive Navigation Bar */}
      <header className="sticky top-0 z-40 border-b border-[#E5E7EB] bg-white/95 backdrop-blur-md dark:border-[#1E2330] dark:bg-[#0E1117]/95">
        <div className="mx-auto flex h-16 max-w-7xl items-center justify-between px-4 sm:px-6 lg:px-8">
          <div className="flex items-center gap-2.5">
            <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#111827] text-white dark:bg-[#F9FAFB] dark:text-[#0A0C10]">
              <svg viewBox="0 0 24 24" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth="2.4">
                <path d="M5 17L10 7l4 6 5-8" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
            </div>
            <span className="text-[15px] font-bold tracking-[0.08em] text-[#111827] dark:text-white">SPORTHUB</span>
          </div>

          <nav className="hidden items-center gap-8 text-[13.5px] font-medium text-[#4B5563] dark:text-[#9CA3AF] md:flex">
            <a href="#facilities" className="transition hover:text-[#111827] dark:hover:text-white">
              Không gian tập luyện
            </a>
            <a href="#schedule" className="transition hover:text-[#111827] dark:hover:text-white">
              Lịch lớp nổi bật
            </a>
            <a href="#membership" className="transition hover:text-[#111827] dark:hover:text-white">
              Gói thành viên
            </a>
          </nav>

          <div className="flex items-center gap-2">
            <Tooltip title={isDark ? 'Chuyển sang chế độ Sáng' : 'Chuyển sang chế độ Tối'}>
              <button
                type="button"
                onClick={toggleTheme}
                aria-label="Chuyển đổi Dark Mode"
                className="flex h-9 w-9 items-center justify-center rounded-lg border border-[#E5E7EB] text-[#4B5563] transition hover:bg-[#F3F4F6] hover:text-[#111827] dark:border-[#242938] dark:text-[#9CA3AF] dark:hover:bg-[#1B202C] dark:hover:text-[#FBBF24]"
              >
                {isDark ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
              </button>
            </Tooltip>
            <Button
              type="text"
              className="hidden text-[13.5px] font-medium text-[#374151] dark:text-[#D1D5DB] sm:inline-flex"
              onClick={() => navigate('/login')}
            >
              Đăng nhập
            </Button>
            <Button
              type="primary"
              className="h-9 rounded-lg px-4 text-[13px]"
              onClick={() => navigate(isAuthenticated ? homePath : '/login')}
            >
              {isAuthenticated ? 'Vào hệ thống quản lý' : 'Trải nghiệm ngay'}
            </Button>
          </div>
        </div>
      </header>

      {/* Editorial Asymmetric Hero */}
      <section className="mx-auto max-w-7xl px-4 pt-12 pb-16 sm:px-6 lg:px-8 lg:pt-16 lg:pb-24">
        <div className="grid grid-cols-1 items-center gap-12 lg:grid-cols-12">
          <div className="lg:col-span-6">
            <div className="inline-flex items-center gap-2 rounded-full border border-[#E5E7EB] bg-[#F9FAFB] px-3 py-1 text-xs font-medium text-[#374151] dark:border-[#242938] dark:bg-[#141822] dark:text-[#D1D5DB]">
              <span className="h-1.5 w-1.5 rounded-full bg-[#0F766E] dark:bg-[#2DD4BF]" />
              Trung tâm Thể thao & Huấn luyện Tiêu chuẩn Quốc tế
            </div>

            <h1 className="mt-5 text-4xl font-extrabold tracking-[-0.03em] text-[#111827] dark:text-white sm:text-5xl lg:text-[52px] lg:leading-[1.12]">
              Không gian thể chất chuẩn mực cho hiệu suất đỉnh cao.
            </h1>

            <p className="mt-5 max-w-xl text-[15.5px] leading-relaxed text-[#4B5563] dark:text-[#9CA3AF]">
              Quản lý lịch tập cá nhân, đặt lớp trực tuyến, đồng hành cùng đội ngũ huấn luyện viên chuyên nghiệp và cá nhân hóa lộ trình tập luyện trên một nền tảng duy nhất.
            </p>

            <div className="mt-8 flex flex-wrap items-center gap-3">
              <Button
                type="primary"
                size="large"
                className="flex h-12 items-center gap-2 rounded-lg px-6 text-[14px]"
                onClick={() => navigate(isAuthenticated ? homePath : '/login')}
              >
                <span>{isAuthenticated ? 'Mở bảng điều khiển' : 'Đăng nhập hệ thống'}</span>
                <ArrowRight className="h-4 w-4" />
              </Button>
              <a
                href="#membership"
                className="inline-flex h-12 items-center gap-1.5 rounded-lg border border-[#D1D5DB] bg-white px-5 text-[14px] font-medium text-[#111827] transition hover:border-[#111827] dark:border-[#2B3142] dark:bg-[#141822] dark:text-[#F3F4F6] dark:hover:border-[#6B7280]"
              >
                Xem bảng giá hội viên
                <ArrowUpRight className="h-4 w-4 text-[#6B7280]" />
              </a>
            </div>

            {/* Key Corporate Metrics */}
            <div className="mt-10 grid grid-cols-3 gap-6 border-t border-[#E5E7EB] pt-7 dark:border-[#1E2330]">
              <div>
                <p className="tabular-nums text-2xl font-bold text-[#111827] dark:text-white">300+</p>
                <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">Hội viên thường xuyên</p>
              </div>
              <div>
                <p className="tabular-nums text-2xl font-bold text-[#111827] dark:text-white">15+</p>
                <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">Bộ môn & Studio chuẩn</p>
              </div>
              <div>
                <p className="tabular-nums text-2xl font-bold text-[#111827] dark:text-white">98%</p>
                <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">Mức độ hài lòng HLV</p>
              </div>
            </div>
          </div>

          {/* Bespoke Editorial Photo */}
          <div className="lg:col-span-6">
            <div className="relative overflow-hidden rounded-2xl border border-[#E5E7EB] bg-[#F3F4F6] shadow-[0_24px_60px_rgba(17,24,39,0.12)] dark:border-[#242938] dark:bg-[#141822]">
              <img
                src="/images/hero-center.jpg"
                alt="Không gian tập luyện cao cấp SportHub Flagship"
                className="aspect-[16/11] w-full object-cover"
              />
              <div className="absolute bottom-4 left-4 right-4 flex items-center justify-between rounded-xl border border-white/20 bg-[#111827]/85 px-4 py-3 text-white backdrop-blur-md">
                <div>
                  <p className="text-xs font-semibold tracking-wide text-white">SportHub Flagship — Quận 1</p>
                  <p className="text-[11px] text-gray-300">Mở cửa hằng ngày 05:30 – 22:00</p>
                </div>
                <span className="inline-flex items-center gap-1.5 rounded-full bg-white/15 px-2.5 py-1 text-[11px] font-medium">
                  <MapPin className="h-3 w-3" /> TP. Hồ Chí Minh
                </span>
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* Facilities & Studio Section */}
      <section id="facilities" className="border-y border-[#E5E7EB] bg-[#F6F7F9] py-20 dark:border-[#1E2330] dark:bg-[#0E1117]">
        <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8">
          <div className="grid grid-cols-1 items-center gap-12 lg:grid-cols-12">
            <div className="lg:col-span-5">
              <div className="overflow-hidden rounded-2xl border border-[#E5E7EB] bg-white shadow-sm dark:border-[#242938] dark:bg-[#141822]">
                <img
                  src="/images/studio-wellness.jpg"
                  alt="Studio Yoga và Pilates chuẩn quốc tế"
                  className="aspect-[4/3] w-full object-cover"
                />
              </div>
            </div>
            <div className="lg:col-span-7">
              <p className="text-xs font-semibold uppercase tracking-[0.08em] text-[#0F766E] dark:text-[#2DD4BF]">
                Hệ sinh thái toàn diện
              </p>
              <h2 className="mt-2 text-3xl font-bold tracking-[-0.02em] text-[#111827] dark:text-white">
                Thiết kế cho từng mục tiêu — từ sức mạnh đến phục hồi.
              </h2>
              <p className="mt-3 text-[14.5px] leading-relaxed text-[#4B5563] dark:text-[#9CA3AF]">
                Mỗi khu vực chức năng tại SportHub được trang bị thiết bị đồng bộ, kiểm soát sĩ số lớp học chặt chẽ và tích hợp theo dõi tiến độ khoa học.
              </p>

              <div className="mt-8 grid grid-cols-1 gap-4 sm:grid-cols-3">
                {[
                  {
                    icon: CalendarDays,
                    title: 'Đặt lịch tức thì',
                    desc: 'Kiểm tra chỗ trống theo thời gian thực, đặt và hủy lớp linh hoạt.',
                  },
                  {
                    icon: Users,
                    title: 'HLV đồng hành',
                    desc: 'Giáo án riêng theo mục tiêu, điểm danh và đánh giá từng buổi tập.',
                  },
                  {
                    icon: ShieldCheck,
                    title: 'Quản trị minh bạch',
                    desc: 'Hóa đơn điện tử rõ ràng, gia hạn trực tuyến qua VietQR & VNPay.',
                  },
                ].map((item) => (
                  <div
                    key={item.title}
                    className="rounded-xl border border-[#E5E7EB] bg-white p-4 dark:border-[#242938] dark:bg-[#141822]"
                  >
                    <item.icon className="h-5 w-5 text-[#111827] dark:text-[#2DD4BF]" strokeWidth={1.75} />
                    <h3 className="mt-3 text-sm font-bold text-[#111827] dark:text-white">{item.title}</h3>
                    <p className="mt-1 text-xs leading-relaxed text-[#6B7280] dark:text-[#9CA3AF]">{item.desc}</p>
                  </div>
                ))}
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* Featured Classes Strip */}
      <section id="schedule" className="mx-auto max-w-7xl px-4 py-20 sm:px-6 lg:px-8">
        <div className="mb-8 flex flex-col justify-between gap-3 sm:flex-row sm:items-end">
          <div>
            <p className="text-xs font-semibold uppercase tracking-[0.08em] text-[#0F766E] dark:text-[#2DD4BF]">
              Lịch hoạt động hàng tuần
            </p>
            <h2 className="mt-1.5 text-3xl font-bold tracking-[-0.02em] text-[#111827] dark:text-white">
              Các lớp học nổi bật đang mở đăng ký
            </h2>
          </div>
          <Button onClick={() => navigate(isAuthenticated ? homePath : '/login')}>
            Xem toàn bộ lịch lớp
          </Button>
        </div>

        <div className="grid grid-cols-1 gap-4 md:grid-cols-2 lg:grid-cols-4">
          {openClasses.map((cls) => (
            <div
              key={cls.id}
              className="flex flex-col justify-between rounded-xl border border-[#E5E7EB] bg-white p-5 transition hover:border-[#111827] dark:border-[#242938] dark:bg-[#11141B] dark:hover:border-[#4B5563]"
            >
              <div>
                <span className="text-[11px] font-semibold uppercase tracking-wide text-[#0F766E] dark:text-[#2DD4BF]">
                  {cls.sportName}
                </span>
                <h3 className="mt-1.5 text-[15px] font-bold text-[#111827] dark:text-white">{cls.name}</h3>
                <div className="mt-3 space-y-1.5 text-xs text-[#4B5563] dark:text-[#9CA3AF]">
                  <p className="flex items-center gap-1.5">
                    <Clock className="h-3.5 w-3.5 text-[#9CA3AF] dark:text-[#6B7280]" />
                    {cls.dayOfWeek} · {cls.startTime}–{cls.endTime}
                  </p>
                  <p className="flex items-center gap-1.5">
                    <MapPin className="h-3.5 w-3.5 text-[#9CA3AF] dark:text-[#6B7280]" />
                    {cls.roomName}
                  </p>
                </div>
              </div>
              <div className="mt-4 flex items-center justify-between border-t border-[#F1F3F5] pt-3 text-xs dark:border-[#1E2330]">
                <span className="font-medium text-[#6B7280] dark:text-[#9CA3AF]">HLV {cls.coachName}</span>
                <span className="tabular-nums font-semibold text-[#111827] dark:text-white">
                  {cls.enrolled}/{cls.capacity}
                </span>
              </div>
            </div>
          ))}
        </div>
      </section>

      {/* Membership Pricing */}
      <section id="membership" className="border-t border-[#E5E7EB] bg-[#F6F7F9] py-20 dark:border-[#1E2330] dark:bg-[#0E1117]">
        <div className="mx-auto max-w-7xl px-4 sm:px-6 lg:px-8">
          <div className="mb-10 max-w-2xl">
            <p className="text-xs font-semibold uppercase tracking-[0.08em] text-[#0F766E] dark:text-[#2DD4BF]">
              Quyền lợi hội viên
            </p>
            <h2 className="mt-1.5 text-3xl font-bold tracking-[-0.02em] text-[#111827] dark:text-white">
              Minh bạch học phí, linh hoạt theo lộ trình của bạn.
            </h2>
          </div>

          <div className="grid grid-cols-1 gap-6 md:grid-cols-3">
            {activePackages.map((pkg, idx) => {
              const isFeatured = idx === 1;
              return (
                <div
                  key={pkg.id}
                  className={`flex flex-col justify-between rounded-2xl border p-7 transition ${
                    isFeatured
                      ? 'border-[#111827] bg-[#111827] text-white shadow-[0_20px_50px_rgba(17,24,39,0.16)] dark:border-[#2DD4BF]/50 dark:bg-[#171C28]'
                      : 'border-[#E5E7EB] bg-white text-[#111827] dark:border-[#242938] dark:bg-[#11141B] dark:text-white'
                  }`}
                >
                  <div>
                    <div className="flex items-center justify-between">
                      <h3 className="text-base font-bold">{pkg.name}</h3>
                      {isFeatured && (
                        <span className="rounded-full bg-white/15 px-2.5 py-0.5 text-[11px] font-semibold text-white dark:bg-[#2DD4BF]/20 dark:text-[#5EEAD4]">
                          Phổ biến nhất
                        </span>
                      )}
                    </div>

                    <div className="mt-5 flex items-baseline gap-1.5">
                      <span className="tabular-nums text-3xl font-extrabold tracking-tight">
                        {formatVND(pkg.price)}
                      </span>
                      <span className={`text-xs ${isFeatured ? 'text-gray-400' : 'text-[#6B7280] dark:text-[#9CA3AF]'}`}>
                        / {pkg.durationDays} ngày
                      </span>
                    </div>

                    <p
                      className={`mt-4 text-[13.5px] leading-relaxed ${
                        isFeatured ? 'text-gray-300' : 'text-[#4B5563] dark:text-[#9CA3AF]'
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
                        'Đặt lịch & quản lý tiến độ trực tuyến 24/7',
                      ].map((perk) => (
                        <li key={perk} className="flex items-center gap-2">
                          <Check
                            className={`h-4 w-4 shrink-0 ${
                              isFeatured ? 'text-[#5EEAD4]' : 'text-[#0F766E] dark:text-[#2DD4BF]'
                            }`}
                          />
                          <span className={isFeatured ? 'text-gray-200' : 'text-[#374151] dark:text-[#D1D5DB]'}>
                            {perk}
                          </span>
                        </li>
                      ))}
                    </ul>
                  </div>

                  <button
                    type="button"
                    onClick={() => navigate(isAuthenticated ? homePath : '/login')}
                    className={`mt-8 w-full rounded-lg py-2.5 text-sm font-semibold transition ${
                      isFeatured
                        ? 'bg-white text-[#111827] hover:bg-gray-100'
                        : 'bg-[#111827] text-white hover:bg-[#1F2937] dark:bg-[#F9FAFB] dark:text-[#0A0C10] dark:hover:bg-gray-200'
                    }`}
                  >
                    Đăng ký gói này
                  </button>
                </div>
              );
            })}
          </div>
        </div>
      </section>

      {/* Clean Corporate Footer */}
      <footer className="border-t border-[#E5E7EB] bg-white py-10 dark:border-[#1E2330] dark:bg-[#0A0C10]">
        <div className="mx-auto flex max-w-7xl flex-col items-center justify-between gap-4 px-4 text-xs text-[#6B7280] dark:text-[#9CA3AF] sm:flex-row sm:px-6 lg:px-8">
          <div className="flex items-center gap-2 font-semibold text-[#111827] dark:text-white">
            <span className="tracking-[0.08em]">SPORTHUB</span>
            <span className="text-[#D1D5DB] dark:text-[#374151]">|</span>
            <span className="font-normal text-[#6B7280] dark:text-[#9CA3AF]">Sports Center Management System</span>
          </div>
          <p className="m-0">© 2026 SportHub Center. SWP391 Enterprise Edition.</p>
        </div>
      </footer>

      <AiAssistantWidget />
    </div>
  );
}
