import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { Alert, Button, Form, Input, Tooltip } from 'antd';
import { ArrowLeft, Eye, EyeOff, KeyRound, Lock, Mail, Moon, Phone, Sun, User } from 'lucide-react';
import {
  registerMember,
  resendMemberVerificationCode,
  verifyMemberRegistration,
} from '@/api/registrationService';
import { ENV } from '@/config/env';
import { useTheme } from '@/contexts/ThemeContext';
import { notify } from '@/utils/notify';

const labelClassName = 'text-xs font-semibold text-[#374151] dark:text-[#D1D5DB]';

function renderPasswordIcon(fieldLabel, disabled) {
  return (visible) => (
    <button
      type="button"
      disabled={disabled}
      aria-label={`${visible ? 'Ẩn' : 'Hiện'} ${fieldLabel}`}
    >
      {visible ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
    </button>
  );
}

export default function RegisterPage() {
  const { isDark, toggleTheme } = useTheme();
  const navigate = useNavigate();
  const [searchParams] = useSearchParams();
  const [loading, setLoading] = useState(false);
  const [resending, setResending] = useState(false);
  const [error, setError] = useState('');
  const [pendingEmail, setPendingEmail] = useState('');
  const [memberNumber, setMemberNumber] = useState('');
  const pendingRequest = useRef(null);

  useEffect(() => () => pendingRequest.current?.abort(), []);

  const onFinishRegister = async (values) => {
    if (pendingRequest.current) return;

    const request = new AbortController();
    pendingRequest.current = request;
    setLoading(true);
    setError('');

    try {
      const result = await registerMember(values, {
        signal: request.signal,
        mockError: searchParams.get('mock') === 'error',
      });
      if (request.signal.aborted) return;

      if (result.requiresEmailVerification) {
        setPendingEmail(result.email || values.email.trim().toLowerCase());
        setMemberNumber(result.memberNumber || '');
        notify.success(result.message);
      } else {
        notify.success(result.message || 'Đăng ký tài khoản thành công.');
        navigate('/login', { replace: true });
      }
    } catch (err) {
      if (!request.signal.aborted) {
        setError(err.message || 'Đăng ký tài khoản thất bại. Vui lòng thử lại.');
      }
    } finally {
      pendingRequest.current = null;
      if (!request.signal.aborted) setLoading(false);
    }
  };

  const onFinishVerify = async (values) => {
    setLoading(true);
    setError('');
    try {
      const result = await verifyMemberRegistration({
        email: pendingEmail,
        code: values.code,
      });
      notify.success(result.message);
      navigate('/login', { replace: true });
    } catch (err) {
      setError(err.message || 'Xác thực mã thất bại. Vui lòng kiểm tra lại.');
    } finally {
      setLoading(false);
    }
  };

  const handleResendCode = async () => {
    if (!pendingEmail) return;
    setResending(true);
    setError('');
    try {
      const res = await resendMemberVerificationCode(pendingEmail);
      notify.info(res.message);
    } catch (err) {
      setError(err.message || 'Không thể gửi lại mã lúc này.');
    } finally {
      setResending(false);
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

      <div className="flex flex-col justify-between px-6 py-8 dark:bg-[#0E1117] sm:px-12 lg:col-span-5 lg:px-14">
        <div className="flex items-center justify-between gap-4">
          <Link
            to="/login"
            className="inline-flex items-center gap-1.5 text-xs font-medium text-[#6B7280] transition hover:text-[#111827] dark:text-[#9CA3AF] dark:hover:text-white"
          >
            <ArrowLeft className="h-3.5 w-3.5" />
            Quay về trang đăng nhập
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

        <div className="mx-auto my-8 w-full max-w-sm">
          {!pendingEmail ? (
            <>
              <div className="mb-6">
                <h1 className="text-2xl font-bold tracking-[-0.02em] text-[#111827] dark:text-white">
                  Đăng ký tài khoản hội viên
                </h1>
                <p className="mt-1.5 text-sm text-[#6B7280] dark:text-[#9CA3AF]">
                  {ENV.USE_MOCK
                    ? 'Đang ở chế độ mô phỏng.'
                    : 'Tạo tài khoản hội viên mới và xác thực qua email.'}
                </p>
              </div>

              <Form
                name="registration"
                layout="vertical"
                onFinish={onFinishRegister}
                size="large"
                requiredMark={false}
                disabled={loading}
                aria-busy={loading}
              >
                <Form.Item
                  name="fullName"
                  label={<span className={labelClassName}>Họ và tên</span>}
                  rules={[
                    { required: true, message: 'Vui lòng nhập họ và tên' },
                    { min: 2, message: 'Họ và tên tối thiểu 2 ký tự' },
                  ]}
                >
                  <Input
                    prefix={<User className="h-4 w-4 text-[#9CA3AF]" />}
                    autoComplete="name"
                    placeholder="Nguyễn Văn A"
                  />
                </Form.Item>

                <Form.Item
                  name="email"
                  label={<span className={labelClassName}>Email</span>}
                  rules={[
                    { required: true, message: 'Vui lòng nhập email' },
                    { type: 'email', message: 'Email chưa đúng định dạng' },
                  ]}
                >
                  <Input
                    prefix={<Mail className="h-4 w-4 text-[#9CA3AF]" />}
                    inputMode="email"
                    autoComplete="email"
                    placeholder="name@sporthub.vn"
                  />
                </Form.Item>

                <Form.Item
                  name="phoneNumber"
                  label={<span className={labelClassName}>Số điện thoại</span>}
                  rules={[
                    { required: true, message: 'Vui lòng nhập số điện thoại' },
                    {
                      pattern: /^(0|\+84)\d{9}$/,
                      message: 'SĐT gồm 10 chữ số bắt đầu bằng 0 (VD: 0901234567)',
                    },
                  ]}
                >
                  <Input
                    prefix={<Phone className="h-4 w-4 text-[#9CA3AF]" />}
                    inputMode="tel"
                    autoComplete="tel"
                    placeholder="0901234567"
                  />
                </Form.Item>

                <Form.Item
                  name="password"
                  label={<span className={labelClassName}>Mật khẩu</span>}
                  rules={[
                    { required: true, message: 'Vui lòng nhập mật khẩu' },
                    {
                      pattern: /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$/,
                      message: 'Tối thiểu 8 ký tự, gồm chữ hoa, chữ thường và số',
                    },
                  ]}
                >
                  <Input.Password
                    prefix={<Lock className="h-4 w-4 text-[#9CA3AF]" />}
                    autoComplete="new-password"
                    placeholder="VD: Member@123"
                    iconRender={renderPasswordIcon('mật khẩu', loading)}
                  />
                </Form.Item>

                <Form.Item
                  name="confirmPassword"
                  dependencies={['password']}
                  label={<span className={labelClassName}>Xác nhận mật khẩu</span>}
                  rules={[
                    { required: true, message: 'Vui lòng nhập xác nhận mật khẩu' },
                    ({ getFieldValue }) => ({
                      validator(_, value) {
                        if (!value || getFieldValue('password') === value) {
                          return Promise.resolve();
                        }
                        return Promise.reject(new Error('Mật khẩu xác nhận không khớp'));
                      },
                    }),
                  ]}
                >
                  <Input.Password
                    prefix={<Lock className="h-4 w-4 text-[#9CA3AF]" />}
                    autoComplete="new-password"
                    placeholder="Nhập lại mật khẩu"
                    iconRender={renderPasswordIcon('mật khẩu xác nhận', loading)}
                  />
                </Form.Item>

                {error && <Alert className="mb-4" type="error" message={error} showIcon />}

                <Button
                  type="primary"
                  htmlType="submit"
                  block
                  loading={loading}
                  disabled={loading}
                  className="mt-2 h-11 font-semibold"
                >
                  {loading ? 'Đang đăng ký…' : 'Đăng ký'}
                </Button>
              </Form>
            </>
          ) : (
            <>
              <div className="mb-6">
                <h1 className="text-2xl font-bold tracking-[-0.02em] text-[#111827] dark:text-white">
                  Xác thực email hội viên
                </h1>
                <p className="mt-1.5 text-sm text-[#6B7280] dark:text-[#9CA3AF]">
                  Tài khoản đã được tạo{memberNumber ? ` (Mã HV: ${memberNumber})` : ''}. Nhập mã xác thực 6 số đã gửi tới <strong>{pendingEmail}</strong> để kích hoạt đăng nhập.
                </p>
              </div>

              <Alert
                type="info"
                showIcon
                className="mb-5"
                message="Lưu ý môi trường Local Dev"
                description="Email chứa mã 6 số được Backend lưu tại thư mục %TEMP%\sportscenter-emails trên máy bạn."
              />

              <Form
                name="verifyRegistration"
                layout="vertical"
                onFinish={onFinishVerify}
                size="large"
                requiredMark={false}
                disabled={loading}
              >
                <Form.Item
                  name="code"
                  label={<span className={labelClassName}>Mã xác thực (6 chữ số)</span>}
                  rules={[
                    { required: true, message: 'Vui lòng nhập mã 6 số' },
                    { pattern: /^\d{6}$/, message: 'Mã xác thực gồm đúng 6 chữ số' },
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

                {error && <Alert className="mb-4" type="error" message={error} showIcon />}

                <Button
                  type="primary"
                  htmlType="submit"
                  block
                  loading={loading}
                  className="mt-1 h-11 font-semibold"
                >
                  {loading ? 'Đang xác thực…' : 'Kích hoạt tài khoản'}
                </Button>

                <div className="mt-4 flex items-center justify-between text-xs">
                  <button
                    type="button"
                    onClick={handleResendCode}
                    disabled={resending}
                    className="font-semibold text-[#0F766E] hover:underline disabled:opacity-50 dark:text-[#5EEAD4]"
                  >
                    {resending ? 'Đang gửi lại…' : 'Gửi lại mã xác thực'}
                  </button>
                  <button
                    type="button"
                    onClick={() => {
                      setPendingEmail('');
                      setError('');
                    }}
                    className="text-[#6B7280] hover:underline dark:text-[#9CA3AF]"
                  >
                    Dùng email khác
                  </button>
                </div>
              </Form>
            </>
          )}
        </div>

        <p className="text-center text-xs text-[#9CA3AF] lg:text-left">
          © 2026 SportHub Center · Bảo mật & Phân quyền chuẩn doanh nghiệp
        </p>
      </div>
    </main>
  );
}
