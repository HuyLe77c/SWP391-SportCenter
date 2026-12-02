import {useEffect, useRef, useState} from 'react';
import {Link, useNavigate, useSearchParams} from 'react-router-dom';
import {Alert, Button, Form, Input, Tooltip} from 'antd';
import {ArrowLeft, Eye, EyeOff, Lock, Mail, Moon, Sun, User} from 'lucide-react';
import {registerMember} from '@/api/registrationService';
import {ENV} from '@/config/env';
import {useTheme} from '@/contexts/ThemeContext';
import {notify} from '@/utils/notify';

const labelClassName = 'text-xs font-semibold text-[#374151] dark:text-[#D1D5DB]';

function renderPasswordIcon(fieldLabel, disabled) {
    return (visible) => (
        <button
            type="button"
            disabled={disabled}
            aria-label={`${visible ? 'Ẩn' : 'Hiện'} ${fieldLabel}`}
        >
            {visible ? <EyeOff className="h-4 w-4"/> : <Eye className="h-4 w-4"/>}
        </button>
    );
}

export default function RegisterPage() {
    const {isDark, toggleTheme} = useTheme();
    const navigate = useNavigate();
    const [searchParams] = useSearchParams();
    const [loading, setLoading] = useState(false);
    const [error, setError] = useState('');
    const pendingRequest = useRef(null);

    useEffect(() => () => pendingRequest.current?.abort(), []);

    const onFinish = async (values) => {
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

            notify.success(result.message || 'Đăng ký tài khoản thành công.');
            navigate('/login', {replace: true});
        } catch (err) {
            if (!request.signal.aborted) {
                setError(err.message || 'Đăng ký tài khoản thất bại. Vui lòng thử lại.');
            }
        } finally {
            pendingRequest.current = null;
            if (!request.signal.aborted) setLoading(false);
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
                <div className="absolute inset-0 bg-gradient-to-t from-[#090D16] via-[#090D16]/45 to-transparent"/>
                <div className="relative flex items-center gap-2.5 p-12 text-white">
                    <div className="flex h-9 w-9 items-center justify-center rounded-lg bg-white text-[#111827]">
                        <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor"
                             strokeWidth="2.4" aria-hidden="true">
                            <path d="M5 17L10 7l4 6 5-8" strokeLinecap="round" strokeLinejoin="round"/>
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
                        <ArrowLeft className="h-3.5 w-3.5"/>
                        Quay về trang đăng nhập
                    </Link>
                    <Tooltip title={isDark ? 'Chuyển sang chế độ Sáng' : 'Chuyển sang chế độ Tối'}>
                        <button
                            type="button"
                            onClick={toggleTheme}
                            aria-label={isDark ? 'Chuyển sang chế độ Sáng' : 'Chuyển sang chế độ Tối'}
                            className="flex h-8 w-8 items-center justify-center rounded-lg border border-[#E5E7EB] text-[#4B5563] transition hover:bg-[#F3F4F6] dark:border-[#242938] dark:text-[#9CA3AF] dark:hover:bg-[#1B202C] dark:hover:text-[#FBBF24]"
                        >
                            {isDark ? <Sun className="h-4 w-4"/> : <Moon className="h-4 w-4"/>}
                        </button>
                    </Tooltip>
                </div>

                <div className="mx-auto my-10 w-full max-w-sm">
                    <div className="mb-8">
                        <h1 className="text-2xl font-bold tracking-[-0.02em] text-[#111827] dark:text-white">
                            Đăng ký tài khoản hội viên
                        </h1>
                        {ENV.USE_MOCK && (
                            <p className="mt-1.5 text-sm text-[#6B7280] dark:text-[#9CA3AF]">
                                Chế độ mô phỏng đăng ký.
                            </p>
                        )}
                    </div>

                    <Form
                        name="registration"
                        layout="vertical"
                        onFinish={onFinish}
                        size="large"
                        requiredMark={false}
                        disabled={loading}
                        aria-busy={loading}
                    >
                        <Form.Item
                            name="fullName"
                            label={<span className={labelClassName}>Họ và tên</span>}
                            rules={[{required: true, message: 'Vui lòng nhập họ và tên'}]}
                        >
                            <Input prefix={<User className="h-4 w-4 text-[#9CA3AF]"/>} autoComplete="name"/>
                        </Form.Item>

                        <Form.Item
                            name="email"
                            label={<span className={labelClassName}>Email</span>}
                            rules={[{required: true, message: 'Vui lòng nhập email'}]}
                        >
                            <Input
                                prefix={<Mail className="h-4 w-4 text-[#9CA3AF]"/>}
                                inputMode="email"
                                autoComplete="email"
                                placeholder="name@sporthub.vn"
                            />
                        </Form.Item>

                        <Form.Item
                            name="password"
                            label={<span className={labelClassName}>Mật khẩu</span>}
                            rules={[{required: true, message: 'Vui lòng nhập mật khẩu'}]}
                        >
                            <Input.Password
                                prefix={<Lock className="h-4 w-4 text-[#9CA3AF]"/>}
                                autoComplete="new-password"
                                iconRender={renderPasswordIcon('mật khẩu', loading)}
                            />
                        </Form.Item>

                        <Form.Item
                            name="confirmPassword"
                            label={<span className={labelClassName}>Xác nhận mật khẩu</span>}
                            rules={[{required: true, message: 'Vui lòng nhập xác nhận mật khẩu'}]}
                        >
                            <Input.Password
                                prefix={<Lock className="h-4 w-4 text-[#9CA3AF]"/>}
                                autoComplete="new-password"
                                iconRender={renderPasswordIcon('mật khẩu xác nhận', loading)}
                            />
                        </Form.Item>

                        {error && <Alert className="mb-4" type="error" message={error} showIcon/>}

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
                </div>

                <p className="text-center text-xs text-[#9CA3AF] lg:text-left">
                    © 2026 SportHub Center · Bảo mật & Phân quyền chuẩn doanh nghiệp
                </p>
            </div>
        </main>
    );
}
