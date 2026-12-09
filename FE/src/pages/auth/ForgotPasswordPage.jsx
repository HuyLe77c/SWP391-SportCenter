import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Alert, Button, Form, Input, Tooltip } from 'antd';
import { ArrowLeft, KeyRound, Lock, Mail, Moon, Sun } from 'lucide-react';
import { authApi } from '@/api/authApi';
import { ENV } from '@/config/env';
import { useTheme } from '@/contexts/ThemeContext';
import { notify } from '@/utils/notify';

const labelClassName = 'text-xs font-semibold text-[#374151] dark:text-[#D1D5DB]';

export default function ForgotPasswordPage() {
  const { isDark, toggleTheme } = useTheme();
  const navigate = useNavigate();
  const [step, setStep] = useState('request'); // 'request' | 'reset'
  const [email, setEmail] = useState('');
  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(false);

  const onRequestReset = async (values) => {
    const cleanEmail = values.email.trim().toLowerCase();
    setResult(null);
    setLoading(true);
    try {
      if (ENV.USE_MOCK) {
        await new Promise((r) => setTimeout(r, 600));
        setResult({ type: 'success', message: 'Mô phỏng gửi yêu cầu khôi phục thành công.' });
      } else {
        await authApi.forgotPassword(cleanEmail);
        setEmail(cleanEmail);
        setStep('reset');
        setResult({
          type: 'success',
          message: import.meta.env.DEV
            ? 'Nếu email tồn tại và đã kích hoạt, mã đặt lại 6 số đã được gửi (Local: kiểm tra %TEMP%\\sportscenter-emails).'
            : 'Nếu email tồn tại và đã kích hoạt, mã đặt lại 6 số đã được gửi tới hộp thư của bạn.',
        });
      }
    } catch (err) {
      setResult({ type: 'error', message: err.message || 'Không thể gửi yêu cầu khôi phục.' });
    } finally {
      setLoading(false);
    }
  };

  const onResetPassword = async (values) => {
    setResult(null);
    setLoading(true);
    try {
      await authApi.resetPasswordWithCode({
        email,
        code: values.code.trim(),
        newPassword: values.newPassword,
      });
      notify.success('Đặt lại mật khẩu thành công! Vui lòng đăng nhập lại.');
      navigate('/login', { replace: true });
    } catch (err) {
      setResult({ type: 'error', message: err.message || 'Đặt lại mật khẩu thất bại.' });
    } finally {
      setLoading(false);
    }
  };

  return (
    <main className="grid min-h-screen grid-cols-1 bg-white dark:bg-[#0A0C10] lg:grid-cols-12">
      <div className="relative hidden overflow-hidden bg-[#111827] lg:col-span-7 lg:block">
        <img
          src="/images/hero-center.jpg"
          alt=""
          className="absolute inset-0 h-full w-full object-cover opacity-70"
        />
        <div className="absolute inset-0 bg-gradient-to-t from-[#090D16] via-[#090D16]/45 to-transparent" />
        <div className="relative flex items-center gap-2.5 p-12 text-white">
          <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#14B8A6] text-[#080B12]">
            <svg
              viewBox="0 0 24 24"
              className="h-5 w-5"
              fill="none"
              stroke="currentColor"
              strokeWidth="2.4"
              aria-hidden="true"
            >
              <path d="M5 17L10 7l4 6 5-8" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </div>
          <span className="text-base font-bold tracking-[0.08em]">SPORTHUB</span>
        </div>
      </div>

      <div className="grid grid-rows-[auto_1fr] px-6 py-8 dark:bg-[#0E1117] sm:px-12 lg:col-span-5 lg:px-14">
        <div className="flex items-center justify-between gap-4">
          <Link
            to="/login"
            className="inline-flex items-center gap-1.5 text-xs font-medium text-[#6B7280] transition hover:text-[#111827] dark:text-[#9CA3AF] dark:hover:text-white"
          >
            <ArrowLeft className="h-3.5 w-3.5" aria-hidden="true" />
            Quay lại trang đăng nhập
          </Link>
          <Tooltip title={isDark ? 'Chuyển sang chế độ Sáng' : 'Chuyển sang chế độ Tối'}>
            <button
              type="button"
              onClick={toggleTheme}
              aria-label={isDark ? 'Chuyển sang chế độ Sáng' : 'Chuyển sang chế độ Tối'}
              className="flex h-8 w-8 items-center justify-center rounded-lg border border-[#E5E7EB] text-[#4B5563] transition hover:bg-[#F3F4F6] dark:border-[#242938] dark:text-[#9CA3AF] dark:hover:bg-[#1B202C] dark:hover:text-[#FBBF24]"
            >
              {isDark ? <Sun className="h-4 w-4" /> : <Moon className="h-4 w-4" />}
            </button>
          </Tooltip>
        </div>

        <div className="mx-auto my-10 w-full max-w-sm self-center">
          <div className="mb-8">
            <h1 className="text-2xl font-bold tracking-[-0.02em] text-[#111827] dark:text-white">
              {step === 'request' ? 'Quên mật khẩu' : 'Nhập mã đặt lại mật khẩu'}
            </h1>
            <p className="mt-1.5 text-sm text-[#6B7280] dark:text-[#9CA3AF]">
              {step === 'request'
                ? 'Nhập email tài khoản để nhận mã khôi phục 6 chữ số.'
                : `Nhập mã 6 số gửi tới ${email} và mật khẩu mới.`}
            </p>
          </div>

          {result && <Alert className="mb-4" type={result.type} message={result.message} showIcon />}

          {step === 'request' ? (
            <Form
              name="forgotPassword"
              layout="vertical"
              onFinish={onRequestReset}
              size="large"
              requiredMark={false}
              disabled={loading}
            >
              <Form.Item
                name="email"
                label={<span className={labelClassName}>Email</span>}
                rules={[
                  { required: true, whitespace: true, message: 'Vui lòng nhập email' },
                  { type: 'email', message: 'Email chưa đúng định dạng' },
                ]}
              >
                <Input
                  prefix={<Mail className="h-4 w-4 text-[#9CA3AF]" aria-hidden="true" />}
                  inputMode="email"
                  autoComplete="email"
                  placeholder="name@sporthub.vn"
                />
              </Form.Item>

              <Button
                type="primary"
                htmlType="submit"
                block
                loading={loading}
                className="mt-2 h-11 font-semibold"
              >
                {loading ? 'Đang gửi yêu cầu…' : 'Gửi mã khôi phục'}
              </Button>
            </Form>
          ) : (
            <Form
              name="resetPasswordCode"
              layout="vertical"
              onFinish={onResetPassword}
              size="large"
              requiredMark={false}
              disabled={loading}
            >
              <Form.Item
                name="code"
                label={<span className={labelClassName}>Mã xác nhận (6 chữ số)</span>}
                rules={[
                  { required: true, message: 'Vui lòng nhập mã 6 số' },
                  { pattern: /^\d{6}$/, message: 'Mã xác nhận gồm 6 chữ số' },
                ]}
              >
                <Input
                  prefix={<KeyRound className="h-4 w-4 text-[#9CA3AF]" />}
                  maxLength={6}
                  inputMode="numeric"
                  placeholder="123456"
                  className="font-mono tracking-[0.25em]"
                />
              </Form.Item>

              <Form.Item
                name="newPassword"
                label={<span className={labelClassName}>Mật khẩu mới</span>}
                rules={[
                  { required: true, message: 'Vui lòng nhập mật khẩu mới' },
                  {
                    pattern: /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$/,
                    message: 'Tối thiểu 8 ký tự, gồm chữ hoa, chữ thường và số',
                  },
                ]}
              >
                <Input.Password
                  prefix={<Lock className="h-4 w-4 text-[#9CA3AF]" />}
                  autoComplete="new-password"
                  placeholder="VD: NewPass@123"
                />
              </Form.Item>

              <Button
                type="primary"
                htmlType="submit"
                block
                loading={loading}
                className="mt-2 h-11 font-semibold"
              >
                {loading ? 'Đang cập nhật…' : 'Đặt lại mật khẩu'}
              </Button>
            </Form>
          )}
        </div>
      </div>
    </main>
  );
}
