import { ENV } from '@/config/env';
import { authApi } from './authApi';

/**
 * Đăng ký tài khoản hội viên mới -> POST /api/v1/auth/register
 * Khi VITE_USE_MOCK=false sẽ ghi trực tiếp vào bảng Users + Members trên SQL Server.
 */
export async function registerMember(values, { signal, mockError } = {}) {
  if (ENV.USE_MOCK) {
    await new Promise((resolve) => setTimeout(resolve, 600));
    signal?.throwIfAborted?.();

    if (mockError) {
      throw new Error('Mô phỏng lỗi đăng ký. Vui lòng thử lại.');
    }

    return {
      requiresEmailVerification: false,
      email: values.email,
      message: 'Mô phỏng đăng ký thành công.',
    };
  }

  const payload = {
    fullName: (values.fullName || '').trim(),
    email: (values.email || '').trim().toLowerCase(),
    phoneNumber: (values.phoneNumber || '').trim(),
    password: values.password,
  };

  const data = await authApi.register(payload, { signal });
  return {
    ...data,
    message: data?.requiresEmailVerification
      ? 'Đăng ký thành công! Vui lòng nhập mã xác thực 6 số đã gửi tới email để kích hoạt tài khoản.'
      : 'Đăng ký tài khoản thành công.',
  };
}

export async function verifyMemberRegistration({ email, code }) {
  if (ENV.USE_MOCK) {
    return { message: 'Mô phỏng xác thực thành công.' };
  }
  await authApi.verifyRegistration({
    email: (email || '').trim().toLowerCase(),
    code: (code || '').trim(),
  });
  return { message: 'Xác thực email thành công! Tài khoản đã được kích hoạt, bạn có thể đăng nhập ngay.' };
}

export async function resendMemberVerificationCode(email) {
  if (ENV.USE_MOCK) {
    return { message: 'Đã gửi lại mã xác thực (mô phỏng).' };
  }
  await authApi.resendRegistrationCode((email || '').trim().toLowerCase());
  return { message: 'Đã gửi lại mã xác thực 6 số mới.' };
}
