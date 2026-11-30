import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Button, Card, Divider, Form, Input } from 'antd';
import { notify } from '@/utils/notify';
import { Activity, Lock, Mail } from 'lucide-react';
import { useAuth } from '@/contexts/AuthContext';
import { ROLES, ROLE_META } from '@/constants/roles';
import { DEMO_ACCOUNTS } from '@/mocks/mockData';
import { ENV } from '@/config/env';

export default function LoginPage() {
  const { login, switchDemoRole } = useAuth();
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
    notify.success(`Đã đăng nhập nhanh với vai trò ${ROLE_META[role].label}`);
    navigate(ROLE_META[role].homePath);
  };

  return (
    <div className="flex min-h-screen items-center justify-center bg-gradient-to-br from-slate-900 via-slate-800 to-emerald-950 p-4">
      <Card className="w-full max-w-md rounded-2xl border-0 shadow-2xl">
        <div className="mb-6 text-center">
          <div className="mx-auto mb-3 flex h-12 w-12 items-center justify-center rounded-2xl bg-emerald-500 text-white shadow-lg shadow-emerald-500/30">
            <Activity className="h-6 w-6" />
          </div>
          <h1 className="text-2xl font-extrabold text-slate-900">Đăng nhập SportHub</h1>
          <p className="mt-1 text-sm text-slate-500">Hệ thống Quản lý Trung tâm Thể thao</p>
        </div>

        <Form layout="vertical" onFinish={onFinish} size="large">
          <Form.Item
            name="email"
            label="Email"
            rules={[{ required: true, message: 'Vui lòng nhập email' }]}
          >
            <Input prefix={<Mail className="h-4 w-4 text-slate-400" />} placeholder="email@sporthub.vn" />
          </Form.Item>

          <Form.Item
            name="password"
            label="Mật khẩu"
            rules={[{ required: true, message: 'Vui lòng nhập mật khẩu' }]}
          >
            <Input.Password prefix={<Lock className="h-4 w-4 text-slate-400" />} placeholder="••••••••" />
          </Form.Item>

          <Button type="primary" htmlType="submit" block loading={loading} className="h-11 font-semibold">
            Đăng nhập
          </Button>
        </Form>

        {ENV.USE_MOCK && (
          <>
            <Divider className="my-5 text-xs text-slate-400">Đăng nhập nhanh theo vai trò (Mock)</Divider>
            <div className="grid grid-cols-2 gap-2">
              {Object.values(ROLES).map((r) => (
                <Button
                  key={r}
                  onClick={() => handleQuickLogin(r)}
                  className="h-auto py-2 text-left"
                >
                  <div className="text-xs font-bold text-slate-800">{ROLE_META[r].shortLabel}</div>
                  <div className="truncate text-[11px] text-slate-500">{DEMO_ACCOUNTS[r].email}</div>
                </Button>
              ))}
            </div>
          </>
        )}
      </Card>
    </div>
  );
}
