import { Button, Result } from 'antd';
import { useNavigate } from 'react-router-dom';
import { useAuth } from '@/contexts/AuthContext';

export function ForbiddenPage() {
  const navigate = useNavigate();
  const { homePath } = useAuth();
  return (
    <div className="flex min-h-screen items-center justify-center bg-slate-50 p-4">
      <Result
        status="403"
        title="403 — Không có quyền truy cập"
        subTitle="Tài khoản hiện tại không có quyền truy cập vào màn hình này."
        extra={
          <Button type="primary" onClick={() => navigate(homePath)}>
            Quay về trang chính
          </Button>
        }
      />
    </div>
  );
}

export function NotFoundPage() {
  const navigate = useNavigate();
  const { homePath } = useAuth();
  return (
    <div className="flex min-h-screen items-center justify-center bg-slate-50 p-4">
      <Result
        status="404"
        title="404 — Không tìm thấy trang"
        subTitle="Đường dẫn bạn vừa truy cập không tồn tại hoặc đã được thay đổi."
        extra={
          <Button type="primary" onClick={() => navigate(homePath)}>
            Quay về trang chính
          </Button>
        }
      />
    </div>
  );
}
