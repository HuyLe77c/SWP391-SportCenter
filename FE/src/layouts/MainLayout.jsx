import { useState } from 'react';
import { Outlet, useLocation, useNavigate } from 'react-router-dom';
import { Avatar, Badge, Button, Dropdown, Popover, Select, Tag, Tooltip } from 'antd';
import {
  Activity,
  BarChart3,
  Bell,
  BookOpen,
  Bot,
  CalendarCheck,
  CalendarDays,
  CheckSquare,
  ClipboardList,
  CreditCard,
  Headphones,
  History,
  LogOut,
  Menu,
  Receipt,
  ScanLine,
  ShieldCheck,
  Sparkles,
  TrendingUp,
  User,
  UserPlus,
  Users,
  X,
} from 'lucide-react';
import { useAuth } from '@/contexts/AuthContext';
import { useData } from '@/contexts/DataContext';
import { usePermission } from '@/hooks/usePermission';
import { ROLES, ROLE_MENUS, ROLE_META } from '@/constants/roles';
import { ENV } from '@/config/env';

const ROUTE_PERMISSION_MAP = {
  '/payment/transactions': 'payments',
  '/receptionist/members': 'users',
  '/receptionist/booking': 'classes',
  '/member/packages': 'packages',
  '/member/classes': 'classes',
  '/member/schedule': 'classes',
  '/coach/schedule': 'classes',
  '/coach/students': 'users',
};

const ICON_MAP = {
  BarChart3,
  Users,
  CreditCard,
  CalendarDays,
  Receipt,
  ShieldCheck,
  History,
  ClipboardList,
  CheckSquare,
  TrendingUp,
  Sparkles,
  BookOpen,
  Bell,
  Bot,
  UserPlus,
  ScanLine,
  CalendarCheck,
  Headphones,
};

export default function MainLayout() {
  const { user, role, logout, switchDemoRole } = useAuth();
  const { notifications, resetMockStore } = useData();
  const { can } = usePermission();
  const navigate = useNavigate();
  const location = useLocation();
  const [mobileOpen, setMobileOpen] = useState(false);

  const menuItems = (ROLE_MENUS[role] || []).filter((item) => {
    const mod = ROUTE_PERMISSION_MAP[item.key];
    return mod ? can(mod, 'view') : true;
  });
  const roleMeta = ROLE_META[role] || {};
  const unreadCount = notifications.filter((n) => !n.read).length;

  const handleRoleSwitch = (nextRole) => {
    switchDemoRole(nextRole);
    navigate(ROLE_META[nextRole].homePath);
    setMobileOpen(false);
  };

  const userDropdownItems = [
    {
      key: 'profile',
      icon: <User className="h-4 w-4" />,
      label: 'Hồ sơ cá nhân',
      onClick: () => navigate('/profile'),
    },
    { type: 'divider' },
    {
      key: 'logout',
      icon: <LogOut className="h-4 w-4" />,
      label: 'Đăng xuất',
      danger: true,
      onClick: () => {
        logout();
        navigate('/login');
      },
    },
  ];

  const notificationContent = (
    <div className="w-80">
      <div className="mb-2 flex items-center justify-between border-b border-slate-100 pb-2">
        <span className="font-semibold text-slate-900">Thông báo mới</span>
        <Button type="link" size="small" onClick={() => navigate('/member/notices')}>
          Xem tất cả
        </Button>
      </div>
      <div className="space-y-2 max-h-72 overflow-y-auto">
        {notifications.map((item) => (
          <div
            key={item.id}
            className={`rounded-xl p-2.5 text-xs ${item.read ? 'bg-slate-50' : 'bg-emerald-50/70'}`}
          >
            <p className="font-semibold text-slate-900">{item.title}</p>
            <p className="mt-0.5 text-slate-600">{item.content}</p>
            <p className="mt-1 text-[11px] text-slate-400">{item.time}</p>
          </div>
        ))}
      </div>
    </div>
  );

  const renderSidebarContent = () => (
    <div className="flex h-full flex-col bg-slate-900 text-slate-100">
      {/* Brand */}
      <div className="flex h-16 items-center justify-between border-b border-slate-800 px-5">
        <div
          className="flex cursor-pointer items-center gap-2.5"
          onClick={() => navigate(roleMeta.homePath || '/')}
        >
          <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-emerald-500 text-white shadow-lg shadow-emerald-500/30">
            <Activity className="h-5 w-5" />
          </div>
          <div>
            <p className="text-base font-extrabold tracking-tight text-white leading-none">SportHub</p>
            <p className="mt-0.5 text-[11px] text-slate-400">Sports Center System</p>
          </div>
        </div>
        <button
          className="rounded-lg p-1 text-slate-400 hover:bg-slate-800 lg:hidden"
          onClick={() => setMobileOpen(false)}
          aria-label="Đóng menu"
        >
          <X className="h-5 w-5" />
        </button>
      </div>

      {/* Role Pill */}
      <div className="px-4 pt-4 pb-2">
        <div className="rounded-xl bg-slate-800/80 px-3 py-2.5">
          <p className="text-[11px] uppercase tracking-wider text-slate-400">Vai trò hiện tại</p>
          <p className="mt-0.5 text-sm font-semibold text-emerald-400">{roleMeta.label}</p>
        </div>
      </div>

      {/* Navigation */}
      <nav className="flex-1 space-y-1 overflow-y-auto px-3 py-2">
        {menuItems.map((item) => {
          const IconComponent = ICON_MAP[item.icon] || Activity;
          const isActive = location.pathname === item.key;
          return (
            <button
              key={item.key}
              onClick={() => {
                navigate(item.key);
                setMobileOpen(false);
              }}
              className={`flex w-full items-center justify-between gap-2 rounded-xl px-3 py-2.5 text-left text-sm font-medium transition ${
                isActive
                  ? 'bg-emerald-500 text-white shadow-md shadow-emerald-500/20'
                  : 'text-slate-300 hover:bg-slate-800 hover:text-white'
              }`}
            >
              <span className="flex min-w-0 items-center gap-2.5">
                <IconComponent className="h-4 w-4 shrink-0" />
                <span className="truncate">{item.label}</span>
              </span>
              {ENV.USE_MOCK && (
                <span
                  className={`shrink-0 rounded px-1.5 py-0.5 text-[10px] font-semibold ${
                    isActive
                      ? 'bg-white/20 text-white'
                      : item.owner === 'FE1'
                      ? 'bg-emerald-500/15 text-emerald-400'
                      : 'bg-amber-500/15 text-amber-300'
                  }`}
                >
                  {item.owner}
                </span>
              )}
            </button>
          );
        })}
      </nav>

      {/* Footer info */}
      <div className="border-t border-slate-800 p-4 text-xs text-slate-400 space-y-2">
        <div className="flex items-center justify-between">
          <span>Chế độ dữ liệu:</span>
          <Tag color={ENV.USE_MOCK ? 'gold' : 'green'} className="m-0 text-[11px]">
            {ENV.USE_MOCK ? 'Mock Dev' : 'API Thật'}
          </Tag>
        </div>
        {ENV.USE_MOCK && (
          <Button
            size="small"
            block
            ghost
            className="border-slate-700 text-slate-300 hover:border-emerald-400 hover:text-emerald-400"
            onClick={resetMockStore}
          >
            Khôi phục dữ liệu mẫu
          </Button>
        )}
      </div>
    </div>
  );

  return (
    <div className="flex min-h-screen bg-slate-50">
      {/* Desktop Sidebar */}
      <aside className="no-print hidden w-68 shrink-0 lg:block" style={{ width: 272 }}>
        <div className="sticky top-0 h-screen">{renderSidebarContent()}</div>
      </aside>

      {/* Mobile Drawer Sidebar */}
      {mobileOpen && (
        <div className="no-print fixed inset-0 z-50 flex lg:hidden">
          <div className="fixed inset-0 bg-slate-950/60" onClick={() => setMobileOpen(false)} />
          <div className="relative z-10 h-full w-72">{renderSidebarContent()}</div>
        </div>
      )}

      {/* Main Content Area */}
      <div className="flex min-w-0 flex-1 flex-col">
        {/* Topbar */}
        <header className="no-print sticky top-0 z-30 flex h-16 items-center justify-between border-b border-slate-200/80 bg-white/90 px-4 backdrop-blur-md lg:px-6">
          <div className="flex items-center gap-3">
            <button
              className="rounded-lg p-2 text-slate-600 hover:bg-slate-100 lg:hidden"
              onClick={() => setMobileOpen(true)}
              aria-label="Mở menu"
            >
              <Menu className="h-5 w-5" />
            </button>
            <Button type="link" className="px-0 text-slate-500 hover:text-emerald-600" onClick={() => navigate('/')}>
              Trang chủ giới thiệu
            </Button>
          </div>

          <div className="flex items-center gap-3">
            {/* Quick Role Switcher trong lúc Dev Mock */}
            {ENV.USE_MOCK && (
              <Tooltip title="Đổi nhanh 4 vai trò để test giao diện trong chế độ Mock">
                <div className="hidden items-center gap-2 rounded-xl border border-amber-200 bg-amber-50 px-2.5 py-1 sm:flex">
                  <span className="text-xs font-semibold text-amber-700">Đổi Role:</span>
                  <Select
                    size="small"
                    value={role}
                    onChange={handleRoleSwitch}
                    style={{ width: 155 }}
                    options={Object.values(ROLES).map((r) => ({
                      value: r,
                      label: ROLE_META[r].label,
                    }))}
                  />
                </div>
              </Tooltip>
            )}

            <Popover content={notificationContent} trigger="click" placement="bottomRight">
              <button className="relative rounded-xl p-2 text-slate-600 hover:bg-slate-100">
                <Badge count={unreadCount} size="small">
                  <Bell className="h-5 w-5 text-slate-600" />
                </Badge>
              </button>
            </Popover>

            <Dropdown menu={{ items: userDropdownItems }} trigger={['click']} placement="bottomRight">
              <button className="flex items-center gap-2.5 rounded-xl py-1 pl-1 pr-2 hover:bg-slate-100">
                <Avatar style={{ backgroundColor: roleMeta.color || '#10b981' }}>
                  {user?.avatar || user?.fullName?.charAt(0) || 'U'}
                </Avatar>
                <div className="hidden text-left sm:block">
                  <p className="text-sm font-semibold leading-tight text-slate-900">{user?.fullName}</p>
                  <p className="text-[11px] text-slate-500">{roleMeta.shortLabel}</p>
                </div>
              </button>
            </Dropdown>
          </div>
        </header>

        {/* Page Body */}
        <main className="mx-auto w-full max-w-7xl flex-1 p-4 lg:p-6">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
