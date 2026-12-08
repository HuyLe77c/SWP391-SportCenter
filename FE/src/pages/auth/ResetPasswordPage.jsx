import { useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { Alert, Button, Form, Input, Tooltip } from 'antd';
import { ArrowLeft, KeyRound, Lock, Mail, Moon, Sun } from 'lucide-react';
import { authApi } from '@/api/authApi';
import { ENV } from '@/config/env';
import { useTheme } from '@/contexts/ThemeContext';
import { notify } from '@/utils/notify';

const labelClassName = 'text-xs font-semibold text-[#374151] dark:text-[#D1D5DB]';

export default function ResetPasswordPage() {
  const { isDark, toggleTheme } = useTheme();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const [form] = Form.useForm();

  const initialEmail = searchParams.get('email') || '';
  const initialToken = searchParams.get('token') || '';
  const hasPrefilledLink = Boolean(initialEmail && initialToken);

  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(false);

  const onSubmit = async (values) => {
    setResult(null);
    setLoading(true);
    try {
      if (ENV.USE_MOCK) {
        await new Promise((r) => setTimeout(r, 400));
        notify.success('Đặt mật khẩu thành công! Vui lòng đăng nhập bằng mật khẩu mới.');
        navigate('/login', { replace: true });
        return;
      }
      await authApi.resetPassword({
        email: values.email.trim().toLowerCase(),
        token: values.token.trim(),
        newPassword: values.newPassword,
      });
      notify.success('Đặt mật khẩu thành công! Vui lòng đăng nhập bằng mật khẩu mới.');
      navigate('/login', { replace: true });
    } catch (err) {
      setResult({
        type: 'error',
        message: err.message || 'Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.',
      });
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
              Đặt lại mật khẩu
            </h1>
            <p className="mt-1.5 text-sm text-[#6B7280] dark:text-[#9CA3AF]">
              {hasPrefilledLink
                ? `Thiết lập mật khẩu mới cho tài khoản ${initialEmail}.`
                : 'Nhập email, mã token từ email kích hoạt/khôi phục và mật khẩu mới.'}
            </p>
          </div>

          {result && (
            <Alert
              type={result.type}
              showIcon
              className="mb-5 rounded-xl"
              message={result.message}
            />
          )}

          <Form
            form={form}
            layout="vertical"
            requiredMark={false}
            initialValues={{ email: initialEmail, token: initialToken }}
            onFinish={onSubmit}
          >
            <Form.Item
              name="email"
              label={<span className={labelClassName}>Email tài khoản</span>}
              rules={[
                { required: true, message: 'Vui lòng nhập email' },
                { type: 'email', message: 'Email không hợp lệ' },
              ]}
            >
              <Input
                size="large"
                disabled={Boolean(initialEmail)}
                prefix={<Mail className="h-4 w-4 text-[#9CA3AF]" />}
                placeholder="email@example.com"
              />
            </Form.Item>

            <Form.Item
              name="token"
              label={<span className={labelClassName}>Mã xác thực (Token)</span>}
              rules={[{ required: true, message: 'Vui lòng nhập mã token từ email' }]}
              hidden={hasPrefilledLink}
            >
              <Input
                size="large"
                prefix={<KeyRound className="h-4 w-4 text-[#9CA3AF]" />}
                placeholder="Dán mã token từ email kích hoạt / khôi phục"
              />
            </Form.Item>

            <Form.Item
              name="newPassword"
              label={<span className={labelClassName}>Mật khẩu mới</span>}
              rules={[
                { required: true, message: 'Vui lòng nhập mật khẩu mới' },
                { min: 8, message: 'Mật khẩu phải có ít nhất 8 ký tự' },
              ]}
            >
              <Input.Password
                size="large"
                prefix={<Lock className="h-4 w-4 text-[#9CA3AF]" />}
                placeholder="Tối thiểu 8 ký tự (có chữ hoa, chữ thường, số, ký tự đặc biệt)"
              />
            </Form.Item>

            <Form.Item
              name="confirmPassword"
              label={<span className={labelClassName}>Xác nhận mật khẩu mới</span>}
              dependencies={['newPassword']}
              rules={[
                { required: true, message: 'Vui lòng xác nhận mật khẩu mới' },
                ({ getFieldValue }) => ({
                  validator(_, value) {
                    if (!value || getFieldValue('newPassword') === value) {
                      return Promise.resolve();
                    }
                    return Promise.reject(new Error('Mật khẩu xác nhận không khớp'));
                  },
                }),
              ]}
            >
              <Input.Password
                size="large"
                prefix={<Lock className="h-4 w-4 text-[#9CA3AF]" />}
                placeholder="Nhập lại mật khẩu mới"
              />
            </Form.Item>

            <Button
              type="primary"
              htmlType="submit"
              size="large"
              block
              loading={loading}
              className="mt-2 h-11 font-bold"
            >
              Xác nhận đặt mật khẩu mới
            </Button>
          </Form>

          <p className="mt-6 text-center text-xs text-[#6B7280] dark:text-[#9CA3AF]">
            Chưa có liên kết?{' '}
            <Link to="/forgot-password" className="font-semibold text-[#0F766E] hover:underline dark:text-[#2DD4BF]">
              Gửi lại mã khôi phục
            </Link>
          </p>
        </div>
      </div>
    </main>
  );
}
