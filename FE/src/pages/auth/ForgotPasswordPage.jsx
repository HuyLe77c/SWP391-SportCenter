import {useEffect, useRef, useState} from 'react';
import {Link, useSearchParams} from 'react-router-dom';
import {Alert, Button, Form, Input, Tooltip} from 'antd';
import {ArrowLeft, Mail, Moon, Sun} from 'lucide-react';
import {ENV} from '@/config/env';
import {useTheme} from '@/contexts/ThemeContext';

const mockResults = {
    success: {type: 'success', message: 'Mô phỏng yêu cầu khôi phục thành công.'},
    error: {type: 'error', message: 'Mô phỏng lỗi xử lý yêu cầu. Vui lòng thử lại.'},
    network: {type: 'error', message: 'Mô phỏng lỗi kết nối. Vui lòng thử lại.'},
};

export default function ForgotPasswordPage() {
    const {isDark, toggleTheme} = useTheme();
    const [searchParams] = useSearchParams();
    const [result, setResult] = useState(null);
    const [loading, setLoading] = useState(false);
    const pendingRequest = useRef(null);

    useEffect(() => () => window.clearTimeout(pendingRequest.current), []);

    const onFinish = () => {
        if (!ENV.USE_MOCK || pendingRequest.current !== null) return;

        const scenario = searchParams.get('mock');
        setResult(null);
        setLoading(true);
        pendingRequest.current = window.setTimeout(() => {
            pendingRequest.current = null;
            setResult(Object.hasOwn(mockResults, scenario) ? mockResults[scenario] : mockResults.success);
            setLoading(false);
        }, 1000);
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

            <div className="grid grid-rows-[auto_1fr] px-6 py-8 dark:bg-[#0E1117] sm:px-12 lg:col-span-5 lg:px-14">
                <div className="flex items-center justify-between gap-4">
                    <Link
                        to="/login"
                        className="inline-flex items-center gap-1.5 text-xs font-medium text-[#6B7280] transition hover:text-[#111827] dark:text-[#9CA3AF] dark:hover:text-white"
                    >
                        <ArrowLeft className="h-3.5 w-3.5" aria-hidden="true"/>
                        Quay lại trang đăng nhập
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

                <div className="mx-auto my-10 w-full max-w-sm self-center">
                    <div className="mb-8">
                        <h1 className="text-2xl font-bold tracking-[-0.02em] text-[#111827] dark:text-white">
                            Quên mật khẩu
                        </h1>
                        <p className="mt-1.5 text-sm text-[#6B7280] dark:text-[#9CA3AF]">
                            Nhập email để yêu cầu khôi phục mật khẩu.
                        </p>
                    </div>

                    {ENV.USE_MOCK ? (
                        <p className="mb-4 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                            Chế độ mô phỏng. Không gửi email.
                        </p>
                    ) : (
                        <Alert className="mb-4" type="info" message="Dịch vụ khôi phục mật khẩu chưa được kết nối." showIcon/>
                    )}

                    <Form
                        name="forgotPassword"
                        layout="vertical"
                        onFinish={onFinish}
                        size="large"
                        requiredMark={false}
                        disabled={!ENV.USE_MOCK || loading}
                        aria-busy={loading}
                    >
                        <Form.Item
                            name="email"
                            label={<span className="text-xs font-semibold text-[#374151] dark:text-[#D1D5DB]">Email</span>}
                            rules={[{required: true, whitespace: true, message: 'Vui lòng nhập email'}]}
                        >
                            <Input
                                prefix={<Mail className="h-4 w-4 text-[#9CA3AF]" aria-hidden="true"/>}
                                inputMode="email"
                                autoComplete="email"
                                placeholder="name@sporthub.vn"
                            />
                        </Form.Item>

                        {result && <Alert className="mb-4" type={result.type} message={result.message} showIcon/>}

                        <Button
                            type="primary"
                            htmlType="submit"
                            block
                            loading={loading}
                            disabled={!ENV.USE_MOCK || loading}
                            className="mt-2 h-11 font-semibold"
                        >
                            {loading ? 'Đang xử lý…' : 'Gửi yêu cầu khôi phục'}
                        </Button>
                    </Form>
                </div>
            </div>
        </main>
    );
}
