import { useState } from 'react';
import { Outlet, useLocation, useNavigate } from 'react-router-dom';
import { Avatar, Badge, Button, Dropdown, Popover, Select, Tooltip } from 'antd';
import {
  BarChart3,
  Bell,
  BookOpen,
  Bot,
  CalendarCheck,
  CalendarDays,
  CheckSquare,
  ChevronRight,
  ClipboardList,
  CreditCard,
  ExternalLink,
  Headphones,
  History,
  LogOut,
  Menu,
  Receipt,
  RotateCcw,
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

const ROLE_SECTION_TITLES = {
  [ROLES.MANAGER]: 'Điều hành trung tâm',
  [ROLES.COACH]: 'Không gian huấn luyện',
  [ROLES.MEMBER]: 'Cổng hội viên',
  [ROLES.RECEPTIONIST]: 'Quầy lễ tân & tiếp đón',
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

  const activeItem = menuItems.find((item) => item.key === location.pathname);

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
    {
      key: 'landing',
      icon: <ExternalLink className="h-4 w-4" />,
      label: 'Xem trang giới thiệu',
      onClick: () => navigate('/'),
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
      <div className="mb-2.5 flex items-center justify-between border-b border-gray-100 pb-2.5">
        <span className="text-sm font-semibold text-gray-900">Thông báo ({unreadCount} mới)</span>
        <button
          type="button"
          className="text-xs font-medium text-[#0F766E] hover:underline"
          onClick={() => navigate('/member/notices')}
        >
          Xem tất cả
        </button>
      </div>
      <div className="max-h-72 space-y-1.5 overflow-y-auto">
        {notifications.map((item) => (
          <div
            key={item.id}
            className={`rounded-lg border p-2.5 text-xs transition ${
              item.read
                ? 'border-transparent bg-gray-50/70'
                : 'border-[#CCFBF1] bg-[#F0FDF9]'
            }`}
          >
            <p className="font-semibold text-gray-900">{item.title}</p>
            <p className="mt-0.5 text-gray-600 leading-relaxed">{item.content}</p>
            <p className="mt-1 text-[11px] text-gray-400">{item.time}</p>
          </div>
        ))}
      </div>
    </div>
  );

  const renderSidebarContent = () => (
    <div className="flex h-full flex-col border-r border-[#E5E7EB] bg-white text-[#111827]">
      {/* Brand Lockup — Architectural Monochrome */}
      <div className="flex h-14 items-center justify-between border-b border-[#E5E7EB] px-4">
        <button
          type="button"
          className="flex items-center gap-2.5 text-left"
          onClick={() => navigate(roleMeta.homePath || '/')}
        >
          <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#111827] text-white">
            <svg viewBox="0 0 24 24" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth="2.4">
              <path d="M5 17L10 7l4 6 5-8" strokeLinecap="round" strokeLinejoin="round" />
            </svg>
          </div>
          <div>
            <p className="text-[13.5px] font-bold tracking-[0.06em] text-[#111827] leading-none">
              SPORTHUB
            </p>
            <p className="mt-0.5 text-[10.5px] font-medium text-[#6B7280]">Enterprise Platform</p>
          </div>
        </button>
        <button
          type="button"
          className="rounded-md p-1 text-gray-400 hover:bg-gray-100 lg:hidden"
          onClick={() => setMobileOpen(false)}
          aria-label="Đóng menu"
        >
          <X className="h-4 w-4" />
        </button>
      </div>

      {/* Navigation Group */}
      <div className="flex-1 overflow-y-auto px-3 py-4">
        <p className="mb-2 px-2.5 text-[11px] font-semibold uppercase tracking-[0.06em] text-[#9CA3AF]">
          {ROLE_SECTION_TITLES[role] || 'Điều hướng'}
        </p>

        <nav className="space-y-0.5">
          {menuItems.map((item) => {
            const IconComponent = ICON_MAP[item.icon] || BarChart3;
            const isActive = location.pathname === item.key;
            return (
              <button
                type="button"
                key={item.key}
                onClick={() => {
                  navigate(item.key);
                  setMobileOpen(false);
                }}
                className={`group relative flex w-full items-center gap-2.5 rounded-lg px-2.5 py-2 text-left text-[13.5px] transition ${
                  isActive
                    ? 'bg-[#F3F4F6] font-semibold text-[#111827]'
                    : 'font-medium text-[#4B5563] hover:bg-[#F9FAFB] hover:text-[#111827]'
                }`}
              >
                {isActive && (
                  <span className="absolute left-0 top-1.5 bottom-1.5 w-[3px] rounded-r-full bg-[#111827]" />
                )}
                <IconComponent
                  className={`h-[17px] w-[17px] shrink-0 transition ${
                    isActive ? 'text-[#111827]' : 'text-[#9CA3AF] group-hover:text-[#4B5563]'
                  }`}
                  strokeWidth={isActive ? 2.1 : 1.75}
                />
                <span className="truncate">{item.label}</span>
              </button>
            );
          })}
        </nav>
      </div>

      {/* Sidebar Footer — Clean Corporate Meta */}
      <div className="border-t border-[#E5E7EB] p-3.5">
        <div className="rounded-lg border border-[#E5E7EB] bg-[#F9FAFB] px-3 py-2.5">
          <div className="flex items-center justify-between text-[11.5px]">
            <span className="font-semibold text-[#374151]">SportHub Flagship</span>
            <span className="inline-flex items-center gap-1.5 font-medium text-[#0F766E]">
              <span className="h-1.5 w-1.5 rounded-full bg-[#0F766E]" />
              {ENV.USE_MOCK ? 'Sandbox' : 'Live'}
            </span>
          </div>
          <p className="mt-0.5 text-[11px] text-[#6B7280]">Chi nhánh Quận 1 · TP.HCM</p>
          {ENV.USE_MOCK && (
            <button
              type="button"
              onClick={resetMockStore}
              className="mt-2 flex w-full items-center justify-center gap-1.5 rounded-md border border-[#E5E7EB] bg-white py-1 text-[11.5px] font-medium text-[#4B5563] transition hover:border-[#D1D5DB] hover:text-[#111827]"
            >
              <RotateCcw className="h-3 w-3" />
              Khôi phục dữ liệu mẫu
            </button>
          )}
        </div>
      </div>
    </div>
  );

  return (
    <div className="flex min-h-screen bg-[#F6F7F9]">
      {/* Desktop Sidebar */}
      <aside className="no-print hidden shrink-0 lg:block" style={{ width: 256 }}>
        <div className="sticky top-0 h-screen">{renderSidebarContent()}</div>
      </aside>

      {/* Mobile Drawer Sidebar */}
      {mobileOpen && (
        <div className="no-print fixed inset-0 z-50 flex lg:hidden">
          <div className="fixed inset-0 bg-black/45 backdrop-blur-[2px]" onClick={() => setMobileOpen(false)} />
          <div className="relative z-10 h-full w-64">{renderSidebarContent()}</div>
        </div>
      )}

      {/* Workspace Container */}
      <div className="flex min-w-0 flex-1 flex-col">
        {/* Top Utility Header */}
        <header className="no-print sticky top-0 z-30 flex h-14 items-center justify-between border-b border-[#E5E7EB] bg-white/95 px-4 backdrop-blur-sm lg:px-7">
          <div className="flex min-w-0 items-center gap-2.5">
            <button
              type="button"
              className="rounded-md p-1.5 text-gray-500 hover:bg-gray-100 lg:hidden"
              onClick={() => setMobileOpen(true)}
              aria-label="Mở menu"
            >
              <Menu className="h-5 w-5" />
            </button>

            {/* Enterprise Breadcrumb */}
            <div className="hidden items-center gap-1.5 text-[13px] sm:flex">
              <span className="font-medium text-[#6B7280]">{roleMeta.label}</span>
              {activeItem && (
                <>
                  <ChevronRight className="h-3.5 w-3.5 text-[#D1D5DB]" />
                  <span className="font-semibold text-[#111827]">{activeItem.label}</span>
                </>
              )}
            </div>
          </div>

          <div className="flex items-center gap-2.5">
            {/* Understated Enterprise Role Switcher (Dev Sandbox) */}
            {ENV.USE_MOCK && (
              <Tooltip title="Chuyển nhanh vai trò trong môi trường dữ liệu mẫu">
                <div className="hidden items-center gap-2 rounded-lg border border-[#E5E7EB] bg-[#F9FAFB] px-2.5 py-1 md:flex">
                  <span className="text-[11.5px] font-medium text-[#6B7280]">Vai trò:</span>
                  <Select
                    size="small"
                    variant="borderless"
                    value={role}
                    onChange={handleRoleSwitch}
                    style={{ width: 168 }}
                    className="font-semibold"
                    options={Object.values(ROLES).map((r) => ({
                      value: r,
                      label: ROLE_META[r].label,
                    }))}
                  />
                </div>
              </Tooltip>
            )}

            <Button
              type="text"
              size="small"
              className="hidden text-xs font-medium text-[#6B7280] hover:text-[#111827] xl:inline-flex"
              icon={<ExternalLink className="h-3.5 w-3.5" />}
              onClick={() => navigate('/')}
            >
              Trang chủ
            </Button>

            <Popover content={notificationContent} trigger="click" placement="bottomRight">
              <button
                type="button"
                className="relative flex h-8 w-8 items-center justify-center rounded-lg text-[#4B5563] transition hover:bg-[#F3F4F6] hover:text-[#111827]"
                aria-label="Thông báo"
              >
                <Badge count={unreadCount} size="small" color="#0F766E">
                  <Bell className="h-[18px] w-[18px] text-[#4B5563]" strokeWidth={1.8} />
                </Badge>
              </button>
            </Popover>

            <div className="h-5 w-px bg-[#E5E7EB]" />

            <Dropdown menu={{ items: userDropdownItems }} trigger={['click']} placement="bottomRight">
              <button
                type="button"
                className="flex items-center gap-2.5 rounded-lg py-1 pl-1 pr-2 transition hover:bg-[#F3F4F6]"
              >
                <Avatar
                  size={30}
                  style={{ backgroundColor: '#111827', fontSize: 12, fontWeight: 600 }}
                >
                  {user?.avatar || user?.fullName?.charAt(0) || 'U'}
                </Avatar>
                <div className="hidden text-left sm:block">
                  <p className="text-[13px] font-semibold leading-tight text-[#111827]">
                    {user?.fullName}
                  </p>
                  <p className="text-[11px] text-[#6B7280]">{roleMeta.shortLabel}</p>
                </div>
              </button>
            </Dropdown>
          </div>
        </header>

        {/* Page Body */}
        <main className="mx-auto w-full max-w-[1360px] flex-1 px-4 py-6 lg:px-7">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
