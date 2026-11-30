import { Button, Tag } from 'antd';
import { useNavigate } from 'react-router-dom';
import { Activity, ArrowRight, CalendarDays, Dumbbell, ShieldCheck, Sparkles } from 'lucide-react';
import { useAuth } from '@/contexts/AuthContext';
import { useData } from '@/contexts/DataContext';

const formatVND = (v) =>
  new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND' }).format(v);

export default function LandingPage() {
  const navigate = useNavigate();
  const { isAuthenticated, homePath } = useAuth();
  const { packages } = useData();

  return (
    <div className="min-h-screen bg-slate-950 text-white">
      {/* Navbar */}
      <header className="mx-auto flex h-20 max-w-7xl items-center justify-between px-4 sm:px-6">
        <div className="flex items-center gap-2.5">
          <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-emerald-500 text-white shadow-lg shadow-emerald-500/30">
            <Activity className="h-5 w-5" />
          </div>
          <span className="text-xl font-extrabold tracking-tight">SportHub</span>
        </div>

        <div className="flex items-center gap-3">
          {isAuthenticated ? (
            <Button type="primary" size="large" onClick={() => navigate(homePath)}>
              Vào bảng điều khiển
            </Button>
          ) : (
            <Button type="primary" size="large" onClick={() => navigate('/login')}>
              Đăng nhập
            </Button>
          )}
        </div>
      </header>

      {/* Hero */}
      <section className="mx-auto max-w-7xl px-4 py-16 sm:px-6 lg:py-24">
        <div className="max-w-3xl">
          <Tag color="green" className="mb-4 rounded-full border-0 bg-emerald-500/15 px-3 py-1 text-emerald-300">
            Sports Center Management System — SWP391
          </Tag>
          <h1 className="text-4xl font-extrabold tracking-tight sm:text-5xl lg:text-6xl">
            Nâng tầm thể lực cùng{' '}
            <span className="bg-gradient-to-r from-emerald-400 to-sky-400 bg-clip-text text-transparent">
              SportHub Center
            </span>
          </h1>
          <p className="mt-5 text-lg text-slate-300">
            Đặt lớp học trực tuyến, theo dõi kế hoạch tập luyện cá nhân cùng huấn luyện viên và nhận gợi ý bài tập thông minh từ AI.
          </p>

          <div className="mt-8 flex flex-wrap gap-3">
            <Button
              type="primary"
              size="large"
              className="flex h-12 items-center gap-2 px-6 font-semibold"
              onClick={() => navigate(isAuthenticated ? homePath : '/login')}
            >
              <span>Bắt đầu ngay</span>
              <ArrowRight className="h-4 w-4" />
            </Button>
          </div>
        </div>

        {/* Highlights */}
        <div className="mt-16 grid grid-cols-1 gap-4 md:grid-cols-3">
          {[
            {
              icon: CalendarDays,
              title: 'Đặt lịch linh hoạt',
              desc: 'Xem lịch tập hàng tuần, đặt và hủy lớp chỉ với 1 chạm.',
            },
            {
              icon: Dumbbell,
              title: 'HLV đồng hành sát sao',
              desc: 'Kế hoạch tập riêng theo mục tiêu, điểm danh và đánh giá tiến độ từng buổi.',
            },
            {
              icon: Sparkles,
              title: 'Trợ lý AI thông minh',
              desc: 'Hỏi đáp dịch vụ 24/7 và gợi ý bài tập phù hợp với trình độ của bạn.',
            },
          ].map((item) => (
            <div
              key={item.title}
              className="rounded-2xl border border-slate-800 bg-slate-900/70 p-6 backdrop-blur"
            >
              <item.icon className="h-6 w-6 text-emerald-400" />
              <h3 className="mt-4 text-lg font-bold">{item.title}</h3>
              <p className="mt-2 text-sm text-slate-400">{item.desc}</p>
            </div>
          ))}
        </div>

        {/* Packages preview */}
        <div className="mt-20">
          <div className="mb-6 flex items-center justify-between">
            <h2 className="text-2xl font-bold">Các gói thành viên phổ biến</h2>
            <span className="flex items-center gap-1.5 text-xs text-slate-400">
              <ShieldCheck className="h-4 w-4 text-emerald-400" /> Minh bạch học phí, gia hạn dễ dàng
            </span>
          </div>
          <div className="grid grid-cols-1 gap-5 md:grid-cols-3">
            {packages.filter((p) => p.status === 'Active').map((pkg) => (
              <div
                key={pkg.id}
                className="flex flex-col justify-between rounded-2xl border border-slate-800 bg-slate-900 p-6"
              >
                <div>
                  <h3 className="text-lg font-bold text-white">{pkg.name}</h3>
                  <p className="mt-2 text-3xl font-extrabold text-emerald-400">{formatVND(pkg.price)}</p>
                  <p className="mt-1 text-xs text-slate-400">Thời hạn: {pkg.durationDays} ngày</p>
                  <p className="mt-4 text-sm text-slate-300">{pkg.description}</p>
                </div>
                <Button
                  type="primary"
                  ghost
                  block
                  className="mt-6"
                  onClick={() => navigate(isAuthenticated ? homePath : '/login')}
                >
                  Đăng ký ngay
                </Button>
              </div>
            ))}
          </div>
        </div>
      </section>
    </div>
  );
}
