import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Button, Divider, Form, Input, Tooltip } from 'antd';
import { ArrowLeft, Lock, Mail, Moon, Sun } from 'lucide-react';
import { useAuth } from '@/contexts/AuthContext';
import { useTheme } from '@/contexts/ThemeContext';
import { ROLES, ROLE_META } from '@/constants/roles';
import { DEMO_ACCOUNTS } from '@/mocks/mockData';
import { ENV } from '@/config/env';
import { notify } from '@/utils/notify';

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
      {/* Left Architectural Visual Panel */}
      <div className="relative hidden overflow-hidden bg-[#111827] lg:col-span-7 lg:block">
        <img
          src="/images/hero-center.jpg"
          alt="SportHub Flagship Center"
          className="h-full w-full object-cover opacity-70"
        />
        <div className="absolute inset-0 bg-gradient-to-t from-[#090D16] via-[#090D16]/45 to-transparent" />

        <div className="absolute inset-0 flex flex-col justify-between p-12 text-white">
          <div className="flex items-center gap-2.5">
            <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-white text-[#111827]">
              <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="2.4">
                <path d="M5 17L10 7l4 6 5-8" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
            </div>
            <span className="text-base font-bold tracking-[0.08em]">SPORTHUB</span>
          </div>

          <div className="max-w-lg">
            <p className="text-xs font-semibold uppercase tracking-[0.12em] text-[#5EEAD4]">
              Enterprise Sports Operations
            </p>
            <h2 className="mt-3 text-3xl font-bold leading-snug tracking-tight">
              Nền tảng vận hành thống nhất cho Quản lý, Huấn luyện viên, Lễ tân và Hội viên.
            </h2>
            <p className="mt-3 text-sm leading-relaxed text-gray-300">
              Đồng bộ lịch lớp, thanh toán hóa đơn điện tử, quản trị phân quyền và trợ lý tập luyện thông minh theo thời gian thực.
            </p>
          </div>
        </div>
      </div>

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
