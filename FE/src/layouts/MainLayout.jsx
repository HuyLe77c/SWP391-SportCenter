import { useEffect, useMemo, useRef, useState } from 'react';
import { Outlet, useLocation, useNavigate } from 'react-router-dom';
import { Avatar, Badge, Button, Drawer, Dropdown, Empty, Popover, Segmented, Select, Tag, Tooltip } from 'antd';
import { notify } from '@/utils/notify';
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
  Moon,
  Receipt,
  RotateCcw,
  ScanLine,
  ShieldCheck,
  Sparkles,
  Sun,
  TrendingUp,
  User,
  UserPlus,
  Users,
  X,
} from 'lucide-react';
import { useAuth } from '@/contexts/AuthContext';
import { useData } from '@/contexts/DataContext';
import { useTheme } from '@/contexts/ThemeContext';
import { usePermission } from '@/hooks/usePermission';
import { ROLES, ROLE_MENUS, ROLE_META } from '@/constants/roles';
import { ENV } from '@/config/env';
import AiAssistantWidget from '@/components/ai/AiAssistantWidget';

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
  const {
    users,
    notifications,
    supportTickets,
    apiLoading,
    refreshFromApi,
    markNotificationRead,
    markAllNotificationsRead,
    resetMockStore,
  } = useData();
  const liveUser =
    users?.find((u) => (user?.id && u.id === user.id) || (user?.email && u.email === user.email)) || null;
  const displayUser = liveUser
    ? { ...user, ...liveUser, avatarUrl: user?.avatarUrl ?? liveUser?.avatarUrl ?? '' }
    : user;
  const { isDark, toggleTheme } = useTheme();
  const { can } = usePermission();
  const navigate = useNavigate();
  const location = useLocation();
  const [mobileOpen, setMobileOpen] = useState(false);
  const [notifPopoverOpen, setNotifPopoverOpen] = useState(false);
  const [notifDrawerOpen, setNotifDrawerOpen] = useState(false);
  const [notifFilter, setNotifFilter] = useState('ALL');

  const isSupportStaff = role === ROLES.RECEPTIONIST || role === ROLES.MANAGER;
  const seenStorageKey = `sporthub_seen_support_ids_${user?.userId || user?.id || role || 'staff'}`;

  const [seenSupportIds, setSeenSupportIds] = useState(() => {
    try {
      const raw = localStorage.getItem(seenStorageKey);
      const arr = raw ? JSON.parse(raw) : [];
      return new Set(Array.isArray(arr) ? arr.map(String) : []);
    } catch {
      return new Set();
    }
  });

  // Đọc lại danh sách phiếu đã xem khi đổi tài khoản / vai trò
  useEffect(() => {
    try {
      const raw = localStorage.getItem(seenStorageKey);
      const arr = raw ? JSON.parse(raw) : [];
      setSeenSupportIds(new Set(Array.isArray(arr) ? arr.map(String) : []));
    } catch {
      setSeenSupportIds(new Set());
    }
  }, [seenStorageKey]);

  // Khi Lễ tân / Manager mở tab Yêu cầu hỗ trợ & Đơn yêu cầu -> reset bộ đếm về 0
  useEffect(() => {
    if (!isSupportStaff || location.pathname !== '/receptionist/support') return;
    const currentIds = (supportTickets || []).map((t) => String(t.supportRequestId || t.id));
    if (currentIds.length === 0) return;
    setSeenSupportIds((prev) => {
      let changed = false;
      const next = new Set(prev);
      currentIds.forEach((id) => {
        if (!next.has(id)) {
          next.add(id);
          changed = true;
        }
      });
      if (changed) {
        try {
          localStorage.setItem(seenStorageKey, JSON.stringify([...next]));
        } catch {
          // ignore storage quota errors
        }
        return next;
      }
      return prev;
    });
  }, [isSupportStaff, location.pathname, supportTickets, seenStorageKey]);

  // Tự động đồng bộ ngầm định kỳ + khi quay lại cửa sổ để Lễ tân nhận thông báo & badge ngay khi Member gửi đơn mới
  useEffect(() => {
    if (ENV.USE_MOCK || !isSupportStaff) return undefined;
    const poll = () => {
      if (document.visibilityState === 'visible') {
        refreshFromApi({ silent: true });
      }
    };
    const timer = window.setInterval(poll, 15000);
    window.addEventListener('focus', poll);
    return () => {
      window.clearInterval(timer);
      window.removeEventListener('focus', poll);
    };
  }, [isSupportStaff, refreshFromApi]);

  // Thông báo nổi khi có yêu cầu mới phát sinh trong phiên làm việc của Lễ tân / Manager
  const knownNewTicketIdsRef = useRef(null);
  useEffect(() => {
    if (!isSupportStaff) {
      knownNewTicketIdsRef.current = null;
      return;
    }
    if (apiLoading && knownNewTicketIdsRef.current === null) return;
    const newTickets = (supportTickets || []).filter((t) => t.status === 'New');
    const currentNewIds = new Set(newTickets.map((t) => String(t.supportRequestId || t.id)));
    if (knownNewTicketIdsRef.current === null) {
      knownNewTicketIdsRef.current = currentNewIds;
      return;
    }
    const arrived = newTickets.filter(
      (t) =>
        !knownNewTicketIdsRef.current.has(String(t.supportRequestId || t.id)) &&
        !seenSupportIds.has(String(t.supportRequestId || t.id))
    );
    knownNewTicketIdsRef.current = currentNewIds;
    if (arrived.length > 0 && location.pathname !== '/receptionist/support') {
      const latest = arrived[0];
      notify.info(
        arrived.length === 1
          ? `Có yêu cầu mới từ ${latest.memberName}: ${latest.title || latest.subject}`
          : `Bạn có ${arrived.length} yêu cầu mới từ hội viên!`
      );
    }
  }, [isSupportStaff, apiLoading, supportTickets, seenSupportIds, location.pathname]);

  const unseenSupportCount = useMemo(() => {
    if (!isSupportStaff || location.pathname === '/receptionist/support') return 0;
    return (supportTickets || []).filter(
      (t) => t.status === 'New' && !seenSupportIds.has(String(t.supportRequestId || t.id))
    ).length;
  }, [isSupportStaff, location.pathname, supportTickets, seenSupportIds]);

  const menuItems = (ROLE_MENUS[role] || []).filter((item) => {
    const mod = ROUTE_PERMISSION_MAP[item.key];
    return mod ? can(mod, 'view') : true;
  });
  const roleMeta = ROLE_META[role] || {};
  const unreadCount = notifications.filter((n) => !n.read).length;

  const activeItem =
    menuItems.find((item) => item.key === location.pathname) ||
    (location.pathname === '/profile' ? { key: '/profile', label: 'Hồ sơ cá nhân' } : null);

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

  const filteredDrawerNotifications =
    notifFilter === 'UNREAD' ? notifications.filter((n) => !n.read) : notifications;

  const notificationContent = (
    <div className="w-80">
      <div className="mb-2.5 flex items-center justify-between border-b border-gray-100 pb-2.5 dark:border-[#242938]">
        <span className="text-sm font-semibold text-gray-900 dark:text-gray-100">
          Thông báo ({unreadCount} mới)
        </span>
        <button
          type="button"
          className="text-xs font-medium text-[#0F766E] hover:underline dark:text-[#2DD4BF]"
          onClick={() => {
            setNotifPopoverOpen(false);
            setNotifDrawerOpen(true);
          }}
        >
          Xem tất cả
        </button>
      </div>
      <div className="max-h-72 space-y-1.5 overflow-y-auto">
        {notifications.map((item) => (
          <button
            type="button"
            key={item.id}
            onClick={() => {
              markNotificationRead(item.id);
              if (
                isSupportStaff &&
                /support|yêu cầu|đăng ký lớp|hủy lớp|hỗ trợ/i.test(`${item.type || ''} ${item.title || ''} ${item.content || ''}`)
              ) {
                setNotifPopoverOpen(false);
                navigate('/receptionist/support');
              }
            }}
            className={`w-full rounded-lg border p-2.5 text-left text-xs transition ${
              item.read
                ? 'border-transparent bg-gray-50/70 dark:bg-[#181C26]'
                : 'border-[#CCFBF1] bg-[#F0FDF9] dark:border-[#134E4A] dark:bg-[#0F766E]/15'
            }`}
          >
            <p className="font-semibold text-gray-900 dark:text-gray-100">{item.title}</p>
            <p className="mt-0.5 leading-relaxed text-gray-600 dark:text-gray-300">{item.content}</p>
            <p className="mt-1 text-[11px] text-gray-400">{item.time}</p>
          </button>
        ))}
      </div>
    </div>
  );

  const renderSidebarContent = () => (
    <div className="flex h-full flex-col border-r border-[#E5E7EB] bg-white text-[#111827] dark:border-white/10 dark:bg-[#080B12] dark:text-[#F3F4F6]">
      {/* Brand Lockup — Đồng bộ với Landing Page & Login Page */}
      <div className="flex h-14 items-center justify-between border-b border-[#E5E7EB] px-4 dark:border-white/10">
        <Tooltip title="Về trang chủ SportHub" placement="right">
          <button
            type="button"
            className="flex items-center gap-2.5 text-left transition hover:opacity-85"
            onClick={() => {
              setMobileOpen(false);
              navigate('/');
            }}
          >
            <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#14B8A6] text-[#080B12]">
              <svg viewBox="0 0 24 24" className="h-4 w-4" fill="none" stroke="currentColor" strokeWidth="2.8">
                <path d="M5 17L10 7l4 6 5-8" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
            </div>
            <div>
              <p className="text-[13.5px] font-black tracking-[0.12em] text-[#111827] leading-none dark:text-white">
                SPORTHUB
              </p>
              <p className="mt-0.5 text-[10.5px] font-semibold text-[#0F766E] dark:text-[#2DD4BF]">
                Enterprise Platform
              </p>
            </div>
          </button>
        </Tooltip>
        <button
          type="button"
          className="rounded-md p-1 text-gray-400 hover:bg-gray-100 dark:hover:bg-[#1B202C] lg:hidden"
          onClick={() => setMobileOpen(false)}
          aria-label="Đóng menu"
        >
          <X className="h-4 w-4" />
        </button>
      </div>

      {/* Navigation Group */}
      <div className="flex-1 overflow-y-auto px-3 py-4">
        <p className="mb-2 px-2.5 text-[11px] font-bold uppercase tracking-[0.08em] text-[#9CA3AF] dark:text-[#6B7280]">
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
                    ? 'bg-[#F0FDF9] font-semibold text-[#0F766E] dark:bg-[#0F766E]/20 dark:text-[#5EEAD4]'
                    : 'font-medium text-[#4B5563] hover:bg-[#F9FAFB] hover:text-[#111827] dark:text-[#9CA3AF] dark:hover:bg-white/5 dark:hover:text-[#F3F4F6]'
                }`}
              >
                {isActive && (
                  <span className="absolute left-0 top-1.5 bottom-1.5 w-[3px] rounded-r-full bg-[#0F766E] dark:bg-[#2DD4BF]" />
                )}
                <IconComponent
                  className={`h-[17px] w-[17px] shrink-0 transition ${
                    isActive
                      ? 'text-[#0F766E] dark:text-[#2DD4BF]'
                      : 'text-[#9CA3AF] group-hover:text-[#0F766E] dark:text-[#6B7280] dark:group-hover:text-[#2DD4BF]'
                  }`}
                  strokeWidth={isActive ? 2.1 : 1.75}
                />
                <span className="min-w-0 flex-1 truncate">{item.label}</span>
                {item.key === '/receptionist/support' && unseenSupportCount > 0 && (
                  <span className="ml-auto inline-flex h-5 min-w-[20px] shrink-0 items-center justify-center rounded-full bg-red-500 px-1.5 text-[11px] font-bold leading-none text-white shadow-sm">
                    {unseenSupportCount > 99 ? '99+' : unseenSupportCount}
                  </span>
                )}
              </button>
            );
          })}
        </nav>
      </div>

      {/* Sidebar Footer */}
      <div className="border-t border-[#E5E7EB] p-3.5 dark:border-white/10">
        <div className="rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] px-3 py-2.5 dark:border-white/10 dark:bg-[#11141B]">
          <div className="flex items-center justify-between text-[11.5px]">
            <span className="font-semibold text-[#374151] dark:text-[#E5E7EB]">SportHub Flagship</span>
            <span className="inline-flex items-center gap-1.5 font-semibold text-[#0F766E] dark:text-[#2DD4BF]">
              <span className="h-1.5 w-1.5 rounded-full bg-[#14B8A6]" />
              {ENV.USE_MOCK ? 'Sandbox' : 'Live'}
            </span>
          </div>
          <p className="mt-0.5 text-[11px] text-[#6B7280] dark:text-[#9CA3AF]">Đại học FPT University TP. Hồ Chí Minh</p>
          {ENV.USE_MOCK && (
            <button
              type="button"
              onClick={resetMockStore}
              className="mt-2 flex w-full items-center justify-center gap-1.5 rounded-md border border-[#E5E7EB] bg-white py-1 text-[11.5px] font-medium text-[#4B5563] transition hover:border-[#0F766E] hover:text-[#0F766E] dark:border-[#2B3142] dark:bg-[#1B202C] dark:text-[#D1D5DB] dark:hover:border-[#2DD4BF] dark:hover:text-[#2DD4BF]"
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
    <div className="flex min-h-screen bg-[#F6F7F9] dark:bg-[#080A0F]">
      {/* Desktop Sidebar */}
      <aside className="no-print hidden shrink-0 lg:block" style={{ width: 256 }}>
        <div className="sticky top-0 h-screen">{renderSidebarContent()}</div>
      </aside>

      {/* Mobile Drawer Sidebar */}
      {mobileOpen && (
        <div className="no-print fixed inset-0 z-50 flex lg:hidden">
          <div className="fixed inset-0 bg-black/55 backdrop-blur-[2px]" onClick={() => setMobileOpen(false)} />
          <div className="relative z-10 h-full w-64">{renderSidebarContent()}</div>
        </div>
      )}

      {/* Workspace Container */}
      <div className="flex min-w-0 flex-1 flex-col">
        {/* Top Utility Header */}
        <header className="no-print sticky top-0 z-30 flex h-14 items-center justify-between border-b border-[#E5E7EB] bg-white/95 px-4 backdrop-blur-sm dark:border-white/10 dark:bg-[#080B12]/95 lg:px-7">
          <div className="flex min-w-0 items-center gap-2.5">
            <button
              type="button"
              className="rounded-md p-1.5 text-gray-500 hover:bg-gray-100 dark:text-gray-400 dark:hover:bg-[#1B202C] lg:hidden"
              onClick={() => setMobileOpen(true)}
              aria-label="Mở menu"
            >
              <Menu className="h-5 w-5" />
            </button>

            {/* Enterprise Breadcrumb */}
            <div className="hidden items-center gap-1.5 text-[13px] sm:flex">
              <span className="font-semibold text-[#0F766E] dark:text-[#2DD4BF]">{roleMeta.label}</span>
              {activeItem && (
                <>
                  <ChevronRight className="h-3.5 w-3.5 text-[#D1D5DB] dark:text-[#4B5563]" />
                  <span className="font-semibold text-[#111827] dark:text-[#F9FAFB]">{activeItem.label}</span>
                </>
              )}
            </div>
          </div>

          <div className="flex items-center gap-2">
            {/* Understated Role Switcher */}
            {ENV.USE_MOCK && (
              <Tooltip title="Chuyển nhanh vai trò trong môi trường dữ liệu mẫu">
                <div className="hidden shrink-0 items-center gap-1.5 whitespace-nowrap rounded-lg border border-[#E5E7EB] bg-[#F9FAFB] px-2.5 py-1 dark:border-[#242938] dark:bg-[#141822] md:flex">
                  <span className="shrink-0 text-[11.5px] font-medium text-[#6B7280] dark:text-[#9CA3AF]">Vai trò:</span>
                  <Select
                    size="small"
                    variant="borderless"
                    value={role}
                    onChange={handleRoleSwitch}
                    style={{ width: 162 }}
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
              className="hidden text-xs font-medium text-[#6B7280] hover:text-[#111827] dark:text-[#9CA3AF] dark:hover:text-white xl:inline-flex"
              icon={<ExternalLink className="h-3.5 w-3.5" />}
              onClick={() => navigate('/')}
            >
              Trang chủ
            </Button>

            {/* Dark Mode Toggle Button */}
            <Tooltip title={isDark ? 'Chuyển sang giao diện Sáng' : 'Chuyển sang giao diện Tối (Dark Mode)'}>
              <button
                type="button"
                onClick={toggleTheme}
                aria-label="Chuyển đổi chế độ Sáng / Tối"
                className="flex h-8 w-8 items-center justify-center rounded-lg border border-transparent text-[#4B5563] transition hover:border-[#E5E7EB] hover:bg-[#F3F4F6] hover:text-[#111827] dark:text-[#9CA3AF] dark:hover:border-[#242938] dark:hover:bg-[#1B202C] dark:hover:text-[#FBBF24]"
              >
                {isDark ? <Sun className="h-[17px] w-[17px]" strokeWidth={1.9} /> : <Moon className="h-[17px] w-[17px]" strokeWidth={1.9} />}
              </button>
            </Tooltip>

            <Popover
              content={notificationContent}
              trigger="click"
              placement="bottomRight"
              open={notifPopoverOpen}
              onOpenChange={setNotifPopoverOpen}
            >
              <button
                type="button"
                className="relative flex h-8 w-8 items-center justify-center rounded-lg text-[#4B5563] transition hover:bg-[#F3F4F6] hover:text-[#111827] dark:text-[#9CA3AF] dark:hover:bg-[#1B202C] dark:hover:text-white"
                aria-label="Thông báo"
              >
                <Badge count={unreadCount} size="small" color={isDark ? '#14B8A6' : '#0F766E'}>
                  <Bell className="h-[18px] w-[18px] text-[#4B5563] dark:text-[#9CA3AF]" strokeWidth={1.8} />
                </Badge>
              </button>
            </Popover>

            <div className="h-5 w-px bg-[#E5E7EB] dark:bg-[#242938]" />

            <Dropdown menu={{ items: userDropdownItems }} trigger={['click']} placement="bottomRight">
              <button
                type="button"
                className="flex items-center gap-2.5 rounded-lg py-1 pl-1 pr-2 transition hover:bg-[#F3F4F6] dark:hover:bg-[#1B202C]"
              >
                <Avatar
                  size={30}
                  src={displayUser?.avatarUrl || undefined}
                  style={{
                    backgroundColor: displayUser?.avatarColor || (isDark ? '#14B8A6' : '#0F766E'),
                    color: displayUser?.avatarColor ? '#FFFFFF' : isDark ? '#080B12' : '#FFFFFF',
                    fontSize: 12,
                    fontWeight: 800,
                  }}
                >
                  {displayUser?.avatar || displayUser?.fullName?.charAt(0) || 'U'}
                </Avatar>
                <div className="hidden text-left sm:block">
                  <p className="text-[13px] font-semibold leading-tight text-[#111827] dark:text-[#F3F4F6]">
                    {displayUser?.fullName}
                  </p>
                  <p className="text-[11px] text-[#6B7280] dark:text-[#9CA3AF]">{roleMeta.shortLabel}</p>
                </div>
              </button>
            </Dropdown>
          </div>
        </header>

        {/* Page Body */}
        <main className="workspace-content mx-auto w-full max-w-[1360px] flex-1 px-4 py-6 lg:px-7">
          <Outlet />
        </main>
      </div>

      {/* Drawer Tất cả thông báo (dùng chung cho cả 4 vai trò — không bị 403) */}
      <Drawer
        open={notifDrawerOpen}
        onClose={() => setNotifDrawerOpen(false)}
        title={
          <div className="flex items-center gap-2">
            <span className="font-bold">Trung tâm thông báo</span>
            {unreadCount > 0 && <Tag color="cyan" className="m-0">{unreadCount} chưa đọc</Tag>}
          </div>
        }
        width={440}
        extra={
          unreadCount > 0 && (
            <Button size="small" onClick={markAllNotificationsRead}>
              Đọc tất cả
            </Button>
          )
        }
      >
        <div className="mb-4 flex items-center justify-between gap-2">
          <Segmented
            value={notifFilter}
            onChange={setNotifFilter}
            options={[
              { value: 'ALL', label: `Tất cả (${notifications.length})` },
              { value: 'UNREAD', label: `Chưa đọc (${unreadCount})` },
            ]}
          />
          {role === ROLES.MEMBER && (
            <Button
              type="link"
              size="small"
              className="px-0"
              onClick={() => {
                setNotifDrawerOpen(false);
                navigate('/member/notices');
              }}
            >
              Mở trang riêng
            </Button>
          )}
        </div>

        {filteredDrawerNotifications.length === 0 ? (
          <Empty description="Không có thông báo nào" className="py-12" />
        ) : (
          <div className="space-y-2.5">
            {filteredDrawerNotifications.map((item) => (
              <button
                type="button"
                key={item.id}
                onClick={() => markNotificationRead(item.id)}
                className={`w-full rounded-xl border p-3.5 text-left transition ${
                  item.read
                    ? 'border-[#E5E7EB] bg-[#F9FAFB] dark:border-[#242938] dark:bg-[#161A24]'
                    : 'border-[#99F6E4] bg-[#F0FDF9] dark:border-[#134E4A] dark:bg-[#0F766E]/15'
                }`}
              >
                <div className="flex items-start justify-between gap-2">
                  <p className="text-sm font-semibold text-[#111827] dark:text-[#F3F4F6]">{item.title}</p>
                  {!item.read && <span className="mt-1.5 h-2 w-2 shrink-0 rounded-full bg-[#0F766E] dark:bg-[#2DD4BF]" />}
                </div>
                <p className="mt-1 text-xs leading-relaxed text-[#4B5563] dark:text-[#9CA3AF]">{item.content}</p>
                <p className="mt-2 text-[11px] text-[#9CA3AF]">{item.time}</p>
              </button>
            ))}
          </div>
        )}
      </Drawer>

      {/* Popup Chat AI nổi góc dưới bên phải */}
      <AiAssistantWidget />
    </div>
  );
}
