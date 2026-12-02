import {ENV} from '@/config/env';

// values chứa dữ liệu form. Ánh xạ sang DTO tại đây khi có API Contract.
export async function registerMember(_values, {signal, mockError}) {
    if (!ENV.USE_MOCK) {
        throw new Error('Dịch vụ đăng ký tài khoản chưa được kết nối.');
    }

    await new Promise((resolve) => setTimeout(resolve, 1000));
    signal.throwIfAborted();

    if (mockError) {
        throw new Error('Mô phỏng lỗi đăng ký. Vui lòng thử lại.');
    }

    return {message: 'Mô phỏng đăng ký thành công.'};
}
