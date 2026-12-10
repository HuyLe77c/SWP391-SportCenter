import { useEffect, useMemo, useRef, useState } from 'react';
import { Alert, Button, Input, Modal } from 'antd';
import dayjs from 'dayjs';
import { Camera, KeyRound, Lock, MailCheck, RotateCcw, Save, ShieldCheck, Trash2 } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useAuth } from '@/contexts/AuthContext';
import { useData } from '@/contexts/DataContext';
import { authApi } from '@/api/authApi';
import { usersApi } from '@/api/usersApi';
import { ENV } from '@/config/env';
import { ROLES, ROLE_META } from '@/constants/roles';
import { notify } from '@/utils/notify';

const GOAL_CHIPS = [
  'Giảm 5kg mỡ',
  'Tăng cơ nạc',
  'Tăng sức bền tim mạch',
  'Phục hồi cột sống',
  'Duy trì vóc dáng',
];

const ROLE_CONFIG = {
  [ROLES.MEMBER]: {
    prefix: 'HV',
    extraKey: 'goal',
    extraLabel: 'Mục tiêu tập luyện cá nhân',
    extraPlaceholder: 'VD: Giảm 5kg mỡ & tăng sức bền tim mạch...',
    defaultExtra: 'Duy trì sức khỏe & thể lực toàn thân',
    defaultColor: '#0F766E',
  },
  [ROLES.COACH]: {
    prefix: 'HLV',
    extraKey: 'specialty',
    extraLabel: 'Chuyên môn huấn luyện & Chứng chỉ',
    extraPlaceholder: 'VD: Gym & CrossFit · Chứng chỉ NSCA-CPT...',
    defaultExtra: 'Huấn luyện thể hình & sức bền',
    defaultColor: '#0F766E',
  },
  [ROLES.MANAGER]: {
    prefix: 'QL',
    extraKey: 'department',
    extraLabel: 'Chi nhánh & Bộ phận phụ trách',
    extraPlaceholder: 'VD: Điều hành tổng thể · Đại học FPT University TP. Hồ Chí Minh...',
    defaultExtra: 'Điều hành tổng thể · Đại học FPT University TP. Hồ Chí Minh',
    defaultColor: '#080B12',
  },
  [ROLES.RECEPTIONIST]: {
    prefix: 'LT',
    extraKey: 'shiftNote',
    extraLabel: 'Quầy trực & Ca làm việc',
    extraPlaceholder: 'VD: Quầy lễ tân chính · Ca sáng (06:00 – 14:00)...',
    defaultExtra: 'Quầy lễ tân chính · Ca sáng (06:00 – 14:00)',
    defaultColor: '#0F766E',
  },
};

function getInitials(name) {
  return (name || 'U')
    .trim()
    .split(/\s+/)
    .slice(-2)
    .map((w) => w[0]?.toUpperCase() || '')
    .join('');
}

// Tự động crop vuông tâm & thu gọn ảnh về 200x200 để hiển thị sắc nét và lưu mượt vào localStorage
function compressAvatarImage(file) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onerror = () => reject(new Error('Không thể đọc tệp ảnh.'));
    reader.onload = () => {
      const img = new Image();
      img.onerror = () => reject(new Error('Tệp ảnh không hợp lệ hoặc bị hỏng.'));
      img.onload = () => {
        const size = 200;
        const canvas = document.createElement('canvas');
        canvas.width = size;
        canvas.height = size;
        const ctx = canvas.getContext('2d');
        const minSide = Math.min(img.width, img.height);
        const sx = (img.width - minSide) / 2;
        const sy = (img.height - minSide) / 2;
        ctx.drawImage(img, sx, sy, minSide, minSide, 0, 0, size, size);
        resolve(canvas.toDataURL('image/jpeg', 0.82));
      };
      img.src = reader.result;
    };
    reader.readAsDataURL(file);
  });
}

export default function ProfilePage() {
  const { user, role, updateProfile } = useAuth();
  const { users, classes, bookings, checkins, supportTickets, saveUser, refreshFromApi } = useData();
  const fileInputRef = useRef(null);
  const isLiveMember = !ENV.USE_MOCK && role === ROLES.MEMBER;
  const isLiveReadOnlyStaff =
    !ENV.USE_MOCK && (role === ROLES.COACH || role === ROLES.RECEPTIONIST);

  const roleCfg = ROLE_CONFIG[role] || ROLE_CONFIG[ROLES.MEMBER];
  const roleMeta = ROLE_META[role] || { label: 'Thành viên', shortLabel: 'Member' };

  const [liveMemberDetail, setLiveMemberDetail] = useState(null);

  useEffect(() => {
    if (!isLiveMember || !user?.memberId) return undefined;
    let cancelled = false;
    usersApi
      .getMemberById(user.memberId)
      .then((detail) => {
        if (!cancelled && detail) setLiveMemberDetail(detail);
      })
      .catch(() => {});
    return () => {
      cancelled = true;
    };
  }, [isLiveMember, user?.memberId]);

  // Đồng bộ dữ liệu mới nhất từ DataContext (nếu có bản ghi khớp id/email) + live member detail
  const currentRecord = useMemo(() => {
    const matched = users.find(
      (u) => (user?.id && u.id === user.id) || (user?.email && u.email === user.email)
    );
    return {
      ...(user || {}),
      ...(matched || {}),
      ...(liveMemberDetail
        ? {
            fullName: liveMemberDetail.fullName || matched?.fullName || user?.fullName,
            email: liveMemberDetail.email || matched?.email || user?.email,
            phone: liveMemberDetail.phoneNumber || matched?.phone || user?.phone,
            address: liveMemberDetail.address ?? '',
            memberNumber: liveMemberDetail.memberNumber || matched?.memberNumber || user?.memberNumber,
          }
        : {}),
      avatarUrl: user?.avatarUrl ?? matched?.avatarUrl ?? '',
    };
  }, [users, user, liveMemberDetail]);

  const [fullName, setFullName] = useState('');
  const [phone, setPhone] = useState('');
  const [address, setAddress] = useState('');
  const [extraValue, setExtraValue] = useState('');
  const [avatarUrl, setAvatarUrl] = useState('');
  const [savingProfile, setSavingProfile] = useState(false);

  // Modal đổi Họ tên / Email / SĐT qua OTP cho Member (Live API)
  const [otpModalOpen, setOtpModalOpen] = useState(false);
  const [otpStep, setOtpStep] = useState(0); // 0 = nhập thông tin mới, 1 = nhập mã OTP
  const [otpFullName, setOtpFullName] = useState('');
  const [otpEmail, setOtpEmail] = useState('');
  const [otpPhone, setOtpPhone] = useState('');
  const [otpCode, setOtpCode] = useState('');
  const [otpSubmitting, setOtpSubmitting] = useState(false);

  const syncFormFromRecord = (record) => {
    setFullName(record?.fullName || '');
    setPhone(record?.phone || '');
    setAddress(record?.address ?? record?.raw?.address ?? '');
    setExtraValue(record?.[roleCfg.extraKey] || roleCfg.defaultExtra);
    setAvatarUrl(record?.avatarUrl || '');
  };

  useEffect(() => {
    syncFormFromRecord(currentRecord);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [currentRecord.id, currentRecord.address, currentRecord.fullName, currentRecord.phone, role]);

  const accountCode = useMemo(() => {
    if (currentRecord.memberNumber) return currentRecord.memberNumber;
    if (currentRecord.employeeNumber) return currentRecord.employeeNumber;
    const num = String(currentRecord.id || 1).padStart(3, '0');
    return `${roleCfg.prefix}-${num}`;
  }, [currentRecord.memberNumber, currentRecord.employeeNumber, currentRecord.id, roleCfg.prefix]);

  // Thống kê tóm tắt thích ứng theo 4 vai trò từ dữ liệu live
  const highlights = useMemo(() => {
    if (role === ROLES.MEMBER) {
      const expiryStr = currentRecord.membershipExpiry;
      let expiryText = 'Chưa đăng ký gói';
      if (expiryStr) {
        const diffDays = dayjs(expiryStr).diff(dayjs().startOf('day'), 'day');
        const fmt = dayjs(expiryStr).format('DD/MM/YYYY');
        expiryText = diffDays >= 0 ? `${fmt} (Còn ${diffDays} ngày)` : `${fmt} (Đã hết hạn)`;
      }
      const myConfirmedClasses = bookings.filter(
        (b) => b.memberId === currentRecord.id && b.status === 'Confirmed'
      ).length;

      return [
        ['Gói hiện tại', currentRecord.membershipPackage || 'Chưa có gói'],
        ['Ngày hết hạn', expiryText],
        ['Lớp đã đặt', `${myConfirmedClasses} lớp đang xác nhận`],
      ];
    }

    if (role === ROLES.COACH) {
      const myClasses = classes.filter((c) => c.coachId === currentRecord.id);
      const totalStudents = myClasses.reduce((sum, c) => sum + (c.enrolled || 0), 0);
      return [
        ['Chuyên môn', extraValue || currentRecord.specialty || 'Huấn luyện tổng hợp'],
        ['Lớp phụ trách', `${myClasses.length} lớp đang mở`],
        ['Học viên theo dõi', `${totalStudents} học viên đang tập`],
      ];
    }

    if (role === ROLES.MANAGER) {
      const activeUsers = users.filter((u) => u.status === 'Active').length;
      return [
        ['Phân quyền', 'Toàn quyền Quản trị'],
        ['Chi nhánh', 'ĐH FPT University TP.HCM'],
        ['Tài khoản hoạt động', `${activeUsers} / ${users.length} người dùng`],
      ];
    }

    // Receptionist
    const todayStr = dayjs().format('YYYY-MM-DD');
    const todayCheckins = (checkins || []).filter((c) =>
      (c.checkedInAt || c.time || '').startsWith(todayStr)
    ).length;
    const openTickets = (supportTickets || []).filter((t) => t.status !== 'Resolved').length;
    return [
      ['Khu vực trực', 'Quầy Lễ tân Flagship'],
      ['Check-in hôm nay', `${todayCheckins} lượt đã xác nhận`],
      ['Phiếu hỗ trợ mở', `${openTickets} phiếu đang xử lý`],
    ];
  }, [role, currentRecord, bookings, classes, users, checkins, supportTickets, extraValue]);

  const handlePickGoal = (goal) => {
    const trimmed = extraValue.trim();
    if (!trimmed) {
      setExtraValue(goal);
      return;
    }
    if (!trimmed.includes(goal)) {
      setExtraValue(`${trimmed} · ${goal}`);
    }
  };

  const handleReset = () => {
    syncFormFromRecord(currentRecord);
    notify.info('Đã hoàn tác về thông tin hồ sơ đã lưu.');
  };

  const persistAvatarPatch = (patch) => {
    updateProfile(patch);
    if (isLiveMember || isLiveReadOnlyStaff) return;
    if (currentRecord.id && (currentRecord.memberId || currentRecord.employeeId || typeof currentRecord.id === 'number')) {
      Promise.resolve(
        saveUser(
          {
            ...currentRecord,
            ...patch,
            id: currentRecord.id,
          },
          currentRecord.fullName || fullName.trim() || 'Người dùng'
        )
      ).catch(() => {});
    }
  };

  const handlePickAvatarClick = () => {
    fileInputRef.current?.click();
  };

  const handleAvatarFileChange = async (e) => {
    const file = e.target.files?.[0];
    e.target.value = '';
    if (!file) return;

    if (!file.type.startsWith('image/')) {
      notify.warning('Vui lòng chọn tệp hình ảnh (JPG, PNG, WebP...).');
      return;
    }
    if (file.size > 8 * 1024 * 1024) {
      notify.warning('Ảnh quá lớn (tối đa 8MB). Vui lòng chọn ảnh nhẹ hơn.');
      return;
    }

    try {
      const dataUrl = await compressAvatarImage(file);
      setAvatarUrl(dataUrl);
      persistAvatarPatch({ avatarUrl: dataUrl });
      notify.success('Đã đổi và lưu ảnh đại diện mới!');
    } catch (err) {
      notify.error(err?.message || 'Không thể xử lý ảnh đại diện.');
    }
  };

  const handleRemoveAvatar = () => {
    setAvatarUrl('');
    persistAvatarPatch({ avatarUrl: '' });
    notify.info('Đã gỡ ảnh đại diện và lưu thay đổi.');
  };

  const openOtpProfileModal = () => {
    setOtpFullName(currentRecord.fullName || '');
    setOtpEmail(currentRecord.email || '');
    setOtpPhone(currentRecord.phone || '');
    setOtpCode('');
    setOtpStep(0);
    setOtpModalOpen(true);
  };

  const handleRequestOtpChange = async () => {
    const cleanName = otpFullName.trim();
    const cleanEmail = otpEmail.trim();
    const cleanPhone = otpPhone.trim();
    const payload = {};
    if (cleanName && cleanName !== (currentRecord.fullName || '').trim()) payload.fullName = cleanName;
    if (cleanEmail && cleanEmail !== (currentRecord.email || '').trim()) payload.email = cleanEmail;
    if (cleanPhone && cleanPhone !== (currentRecord.phone || '').trim()) payload.phoneNumber = cleanPhone;

    if (Object.keys(payload).length === 0) {
      notify.warning('Bạn chưa thay đổi thông tin nào so với hồ sơ hiện tại.');
      return;
    }
    if (payload.phoneNumber && !/^[0-9+\-\s]{8,15}$/.test(payload.phoneNumber)) {
      notify.warning('Số điện thoại không hợp lệ (cần 8–15 chữ số).');
      return;
    }
    setOtpSubmitting(true);
    try {
      await usersApi.requestMemberProfileChange(payload);
      setOtpStep(1);
      notify.success('Đã gửi mã xác thực OTP về email của bạn (có hiệu lực 10 phút).');
    } catch (err) {
      notify.error(err?.message || 'Không gửi được yêu cầu xác thực OTP.');
    } finally {
      setOtpSubmitting(false);
    }
  };

  const handleConfirmOtpChange = async () => {
    if (!otpCode.trim()) {
      notify.warning('Vui lòng nhập mã OTP đã được gửi về email.');
      return;
    }
    setOtpSubmitting(true);
    try {
      await usersApi.confirmMemberProfileChange(otpCode.trim());
      if (user?.memberId) {
        const refreshed = await usersApi.getMemberById(user.memberId).catch(() => null);
        if (refreshed) {
          setLiveMemberDetail(refreshed);
          updateProfile({
            fullName: refreshed.fullName,
            email: refreshed.email,
            phone: refreshed.phoneNumber,
          });
        }
      }
      await refreshFromApi();
      notify.success('Đã xác thực OTP và cập nhật thông tin hồ sơ thành công!');
      setOtpModalOpen(false);
    } catch (err) {
      notify.error(err?.message || 'Mã OTP không hợp lệ hoặc đã hết hạn.');
    } finally {
      setOtpSubmitting(false);
    }
  };

  const handleSave = async () => {
    const cleanName = fullName.trim();
    const cleanPhone = phone.trim();
    const cleanAddress = address.trim();
    const cleanExtra = extraValue.trim();

    if (isLiveMember) {
      const targetMemberId = currentRecord.memberId || user?.memberId;
      if (!targetMemberId) {
        notify.error('Không xác định được mã hồ sơ hội viên.');
        return;
      }
      setSavingProfile(true);
      try {
        const updated = await usersApi.updateMember(targetMemberId, { address: cleanAddress });
        setLiveMemberDetail(updated);
        updateProfile({
          avatarUrl,
          address: cleanAddress,
          [roleCfg.extraKey]: cleanExtra || roleCfg.defaultExtra,
        });
        notify.success('Đã cập nhật địa chỉ và thông tin hồ sơ hội viên!');
      } catch (err) {
        notify.error(err?.message || 'Cập nhật địa chỉ thất bại.');
      } finally {
        setSavingProfile(false);
      }
      return;
    }

    if (isLiveReadOnlyStaff) {
      notify.info('Thông tin hồ sơ nhân sự do Quản lý Trung tâm quản lý. Vui lòng liên hệ Center Manager để cập nhật.');
      return;
    }

    if (!cleanName) {
      notify.warning('Vui lòng nhập họ và tên.');
      return;
    }
    if (cleanPhone && !/^[0-9+\-\s]{8,15}$/.test(cleanPhone)) {
      notify.warning('Số điện thoại không hợp lệ (cần 8–15 chữ số).');
      return;
    }

    const patch = {
      fullName: cleanName,
      phone: cleanPhone,
      address: cleanAddress,
      avatarUrl,
      [roleCfg.extraKey]: cleanExtra || roleCfg.defaultExtra,
    };

    // Đồng bộ sang BE API trước (Live Mode) — chỉ cập nhật Header/AuthContext khi API trả về thành công
    if (currentRecord.id) {
      setSavingProfile(true);
      try {
        const res = await saveUser(
          {
            ...currentRecord,
            ...patch,
            id: currentRecord.id,
          },
          cleanName
        );
        if (res && res.ok === false) {
          notify.error(res.message || 'Cập nhật hồ sơ thất bại. Vui lòng thử lại hoặc liên hệ Quản lý.');
          return;
        }
      } finally {
        setSavingProfile(false);
      }
    }

    // Cập nhật AuthContext (đồng bộ Header + localStorage) sau khi lưu thành công
    updateProfile(patch);
    notify.success(`Đã cập nhật hồ sơ cá nhân cho ${cleanName}!`);
  };

  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmNewPassword, setConfirmNewPassword] = useState('');
  const [changingPassword, setChangingPassword] = useState(false);

  const handleChangePassword = async () => {
    if (!currentPassword || !newPassword || !confirmNewPassword) {
      notify.warning('Vui lòng nhập đầy đủ mật khẩu hiện tại và mật khẩu mới.');
      return;
    }
    if (newPassword.length < 8) {
      notify.warning('Mật khẩu mới phải có ít nhất 8 ký tự.');
      return;
    }
    if (newPassword !== confirmNewPassword) {
      notify.warning('Mật khẩu xác nhận không khớp.');
      return;
    }
    setChangingPassword(true);
    try {
      if (ENV.USE_MOCK) {
        await new Promise((r) => setTimeout(r, 300));
        notify.success('Đổi mật khẩu thành công!');
      } else {
        await authApi.changePassword({ currentPassword, newPassword });
        notify.success('Đổi mật khẩu thành công!');
      }
      setCurrentPassword('');
      setNewPassword('');
      setConfirmNewPassword('');
    } catch (err) {
      notify.error(err?.message || 'Đổi mật khẩu thất bại. Vui lòng kiểm tra lại mật khẩu hiện tại.');
    } finally {
      setChangingPassword(false);
    }
  };

  const displayName = fullName.trim() || currentRecord.fullName || 'Người dùng';
  const initials = getInitials(displayName);
  const isActiveAccount = (currentRecord.status || 'Active') === 'Active';

  return (
    <div className="mx-auto max-w-5xl space-y-5">
      <PageHeader
        title="Hồ sơ cá nhân"
        subtitle={`Cập nhật thông tin hiển thị và ảnh đại diện cho vai trò ${roleMeta.label}`}
        actions={
          <span
            className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1 text-xs font-bold ${
              isActiveAccount
                ? 'bg-[#CCFBF1] text-[#0F766E] dark:bg-[#134E4A] dark:text-[#5EEAD4]'
                : 'bg-rose-100 text-rose-700 dark:bg-rose-950/60 dark:text-rose-300'
            }`}
          >
            <span
              className={`h-2 w-2 rounded-full ${isActiveAccount ? 'bg-[#0F766E] dark:bg-[#2DD4BF]' : 'bg-rose-500'}`}
            />
            {isActiveAccount ? 'Tài khoản đang hoạt động' : 'Tài khoản tạm khóa'}
          </span>
        }
      />

      {/* Unified Single Enterprise Profile Card / Table */}
      <div className="overflow-hidden rounded-2xl border border-[#E5E7EB] bg-white shadow-sm dark:border-[#242938] dark:bg-[#11141B]">
        {/* Hidden Local File Input */}
        <input
          ref={fileInputRef}
          type="file"
          accept="image/*"
          onChange={handleAvatarFileChange}
          className="hidden"
        />

        {/* Full-Width Obsidian + Pine Teal Cover Header */}
        <div
          className="relative flex h-24 items-start justify-end gap-2 px-6 pt-4"
          style={{ background: 'linear-gradient(125deg, #080B12 0%, #0F3D3E 58%, #0F766E 100%)' }}
        >
          <span className="rounded-md border border-white/15 bg-white/10 px-2.5 py-0.5 text-xs font-bold text-white backdrop-blur-sm">
            {role}
          </span>
          <span className="rounded-md border border-[#2DD4BF]/35 bg-[#080B12]/70 px-2.5 py-0.5 font-mono text-xs font-bold text-[#5EEAD4]">
            {accountCode}
          </span>
        </div>

        {/* Top-to-Bottom Unified Body inside 1 Card */}
        <div className="divide-y divide-[#E5E7EB] dark:divide-[#1E2330]">
          {/* TOP SECTION: Half-Overlapping Avatar + Name/Email Below + 3-Col Highlights */}
          <div className="bg-[#FAFBFB] px-6 pb-5 dark:bg-[#0D1017]/60">
            {/* Avatar Row — cắt nửa 50/50 với viền dưới header banner */}
            <div className="flex items-end justify-between">
              <button
                type="button"
                onClick={handlePickAvatarClick}
                title="Bấm để chọn ảnh đại diện từ máy tính"
                className="group relative z-10 -mt-11 flex h-[88px] w-[88px] shrink-0 cursor-pointer items-center justify-center overflow-hidden rounded-2xl border-4 border-white bg-[#0F766E] text-2xl font-black text-white shadow-lg transition dark:border-[#11141B]"
              >
                {avatarUrl ? (
                  <img
                    src={avatarUrl}
                    alt={displayName}
                    className="h-full w-full object-cover"
                  />
                ) : (
                  <span>{initials}</span>
                )}
                <span className="absolute inset-0 flex flex-col items-center justify-center bg-[#080B12]/65 text-[10px] font-bold text-white opacity-0 transition-opacity group-hover:opacity-100">
                  <Camera className="mb-0.5 h-4 w-4" />
                  Đổi ảnh
                </span>
              </button>

              {/* Chỉ hiện nút Gỡ ảnh khi đã tải ảnh lên */}
              {avatarUrl && (
                <button
                  type="button"
                  onClick={handleRemoveAvatar}
                  className="inline-flex cursor-pointer items-center gap-1 rounded-lg border border-red-600 bg-red-600 px-2.5 py-1 text-xs font-semibold text-white transition hover:bg-red-700"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                  Gỡ ảnh
                </button>
              )}
            </div>

            {/* Name & Email nằm bên dưới Avatar */}
            <div className="mt-3">
              <h3 className="truncate text-lg font-extrabold leading-tight text-[#111827] dark:text-[#F3F4F6]">
                {displayName}
              </h3>
              <p className="mt-0.5 truncate text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                {currentRecord.email}
              </p>
            </div>

            {/* Role-Specific Highlights (3 Columns Horizontal) */}
            <div className="mt-5 grid grid-cols-1 gap-3 sm:grid-cols-3">
              {highlights.map(([label, value]) => (
                <div
                  key={label}
                  className="rounded-xl border border-[#E5E7EB] bg-white px-4 py-3 dark:border-[#242938] dark:bg-[#11141B]"
                >
                  <p className="text-[11px] font-medium text-[#6B7280] dark:text-[#9CA3AF]">
                    {label}
                  </p>
                  <p className="mt-0.5 truncate text-xs font-bold text-[#111827] dark:text-[#F3F4F6]">
                    {value}
                  </p>
                </div>
              ))}
            </div>
          </div>

          {/* BOTTOM SECTION: Editable Personal Information Form */}
          <div className="p-6">
            <div className="mb-5 flex flex-wrap items-center justify-between gap-2 border-b border-[#E5E7EB] pb-3.5 dark:border-[#1E2330]">
              <div>
                <h3 className="text-sm font-bold text-[#111827] dark:text-[#F3F4F6]">
                  Thông tin cá nhân
                </h3>
                <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                  {isLiveMember
                    ? 'Cập nhật địa chỉ trực tiếp; thay đổi Họ tên / Email / SĐT cần xác thực OTP qua email'
                    : isLiveReadOnlyStaff
                      ? 'Thông tin nhân sự do Quản lý Trung tâm quản lý — bạn có thể đổi mật khẩu ở mục bên dưới'
                      : 'Chỉnh sửa thông tin liên hệ và chi tiết vai trò của bạn'}
                </p>
              </div>
              {isLiveMember ? (
                <Button
                  size="small"
                  type="default"
                  icon={<ShieldCheck className="h-3.5 w-3.5 text-[#0F766E]" />}
                  onClick={openOtpProfileModal}
                >
                  Đổi Họ tên / Email / SĐT (OTP)
                </Button>
              ) : isLiveReadOnlyStaff ? (
                <span className="rounded-full bg-amber-50 px-2.5 py-0.5 text-xs font-semibold text-amber-700 dark:bg-amber-500/15 dark:text-amber-300">
                  Liên hệ Center Manager để cập nhật
                </span>
              ) : (
                <span className="rounded-full bg-[#F3F4F6] px-2.5 py-0.5 text-xs font-semibold text-[#4B5563] dark:bg-white/5 dark:text-[#9CA3AF]">
                  Đồng bộ trực tiếp
                </span>
              )}
            </div>

            {isLiveReadOnlyStaff && (
              <Alert
                type="info"
                showIcon
                className="mb-4 rounded-xl"
                message="Hồ sơ nhân sự chỉ xem trực tiếp"
                description="Vui lòng liên hệ Quản lý Trung tâm (Center Manager) nếu bạn cần thay đổi Họ tên, Số điện thoại hoặc Email. Bạn vẫn có thể tự đổi mật khẩu đăng nhập ở khung bên dưới."
              />
            )}

            <div className="space-y-4">
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <div>
                  <label className="mb-1.5 block text-xs font-bold text-[#111827] dark:text-[#E5E7EB]">
                    Họ và tên <span className="text-rose-500">*</span>
                  </label>
                  <Input
                    value={fullName}
                    disabled={isLiveMember || isLiveReadOnlyStaff}
                    onChange={(e) => setFullName(e.target.value)}
                    placeholder="Nhập họ và tên..."
                  />
                </div>
                <div>
                  <label className="mb-1.5 block text-xs font-bold text-[#111827] dark:text-[#E5E7EB]">
                    Số điện thoại
                  </label>
                  <Input
                    value={phone}
                    disabled={isLiveMember || isLiveReadOnlyStaff}
                    onChange={(e) => setPhone(e.target.value)}
                    placeholder="VD: 0987654321"
                  />
                </div>
              </div>

              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
                <div>
                  <label className="mb-1.5 block text-xs font-bold text-[#111827] dark:text-[#E5E7EB]">
                    Email đăng nhập
                  </label>
                  <Input value={currentRecord.email || ''} disabled />
                </div>
                <div>
                  <label className="mb-1.5 block text-xs font-bold text-[#111827] dark:text-[#E5E7EB]">
                    Vai trò hệ thống
                  </label>
                  <Input value={roleMeta.label} disabled />
                </div>
              </div>

              {role === ROLES.MEMBER && (
                <div>
                  <label className="mb-1.5 block text-xs font-bold text-[#111827] dark:text-[#E5E7EB]">
                    Địa chỉ liên hệ
                  </label>
                  <Input
                    value={address}
                    onChange={(e) => setAddress(e.target.value)}
                    placeholder="VD: 123 Nguyễn Văn Linh, Quận 7, TP. Hồ Chí Minh"
                  />
                </div>
              )}

              <div>
                <label className="mb-1.5 block text-xs font-bold text-[#111827] dark:text-[#E5E7EB]">
                  {roleCfg.extraLabel}
                </label>
                <Input.TextArea
                  rows={3}
                  disabled={isLiveReadOnlyStaff}
                  value={extraValue}
                  onChange={(e) => setExtraValue(e.target.value)}
                  placeholder={roleCfg.extraPlaceholder}
                />
                {role === ROLES.MEMBER && (
                  <div className="mt-2.5 flex flex-wrap gap-1.5">
                    {GOAL_CHIPS.map((goal) => (
                      <button
                        key={goal}
                        type="button"
                        onClick={() => handlePickGoal(goal)}
                        className="cursor-pointer rounded-full border border-[#99F6E4] bg-[#F0FDF9] px-2.5 py-1 text-xs font-medium text-[#0F766E] transition hover:bg-[#CCFBF1] dark:border-[#134E4A] dark:bg-[#0F766E]/15 dark:text-[#5EEAD4] dark:hover:bg-[#0F766E]/30"
                      >
                        + {goal}
                      </button>
                    ))}
                  </div>
                )}
              </div>
            </div>

            {!isLiveReadOnlyStaff && (
              <div className="mt-6 flex flex-col justify-between gap-3 border-t border-[#E5E7EB] pt-4 dark:border-[#1E2330] sm:flex-row sm:items-center">
                <span className="text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                  Thay đổi sẽ cập nhật ngay trên Header và danh sách hệ thống
                </span>
                <div className="flex items-center gap-2">
                  <Button icon={<RotateCcw className="h-3.5 w-3.5" />} onClick={handleReset}>
                    Hoàn tác
                  </Button>
                  <Button
                    type="primary"
                    loading={savingProfile}
                    icon={<Save className="h-3.5 w-3.5" />}
                    onClick={handleSave}
                  >
                    {isLiveMember ? 'Lưu địa chỉ & hồ sơ' : 'Lưu thông tin hồ sơ'}
                  </Button>
                </div>
              </div>
            )}
          </div>

          {/* Đổi mật khẩu tài khoản */}
          <div className="mt-5 rounded-xl border border-[#E5E7EB] bg-white p-5 dark:border-[#1E2330] dark:bg-[#11141B]">
            <div className="mb-4 flex items-center gap-2.5 border-b border-[#E5E7EB] pb-3.5 dark:border-[#1E2330]">
              <KeyRound className="h-4 w-4 text-[#0F766E] dark:text-[#2DD4BF]" />
              <div>
                <h3 className="text-sm font-bold text-[#111827] dark:text-white">
                  Đổi mật khẩu đăng nhập
                </h3>
                <p className="mt-0.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                  Cập nhật mật khẩu định kỳ để bảo vệ tài khoản của bạn (tối thiểu 8 ký tự)
                </p>
              </div>
            </div>

            <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
              <div>
                <label className="mb-1.5 block text-xs font-bold text-[#111827] dark:text-[#E5E7EB]">
                  Mật khẩu hiện tại
                </label>
                <Input.Password
                  prefix={<Lock className="h-3.5 w-3.5 text-[#9CA3AF]" />}
                  value={currentPassword}
                  onChange={(e) => setCurrentPassword(e.target.value)}
                  placeholder="Nhập mật khẩu hiện tại"
                />
              </div>
              <div>
                <label className="mb-1.5 block text-xs font-bold text-[#111827] dark:text-[#E5E7EB]">
                  Mật khẩu mới
                </label>
                <Input.Password
                  prefix={<Lock className="h-3.5 w-3.5 text-[#9CA3AF]" />}
                  value={newPassword}
                  onChange={(e) => setNewPassword(e.target.value)}
                  placeholder="Tối thiểu 8 ký tự"
                />
              </div>
              <div>
                <label className="mb-1.5 block text-xs font-bold text-[#111827] dark:text-[#E5E7EB]">
                  Xác nhận mật khẩu mới
                </label>
                <Input.Password
                  prefix={<Lock className="h-3.5 w-3.5 text-[#9CA3AF]" />}
                  value={confirmNewPassword}
                  onChange={(e) => setConfirmNewPassword(e.target.value)}
                  placeholder="Nhập lại mật khẩu mới"
                />
              </div>
            </div>

            <div className="mt-4 flex justify-end">
              <Button
                type="primary"
                loading={changingPassword}
                icon={<KeyRound className="h-3.5 w-3.5" />}
                onClick={handleChangePassword}
              >
                Đổi mật khẩu
              </Button>
            </div>
          </div>
        </div>
      </div>

      {/* Modal đổi Họ tên / Email / SĐT qua OTP cho Member */}
      <Modal
        open={otpModalOpen}
        onCancel={() => !otpSubmitting && setOtpModalOpen(false)}
        title={
          <div className="flex items-center gap-2">
            <MailCheck className="h-5 w-5 text-[#0F766E]" />
            <span>Thay đổi thông tin định danh (xác thực OTP)</span>
          </div>
        }
        okText={otpStep === 0 ? 'Gửi mã OTP qua Email' : 'Xác nhận mã OTP'}
        cancelText={otpStep === 1 ? 'Quay lại' : 'Hủy'}
        confirmLoading={otpSubmitting}
        onOk={otpStep === 0 ? handleRequestOtpChange : handleConfirmOtpChange}
        cancelButtonProps={{
          onClick: () => {
            if (otpStep === 1) setOtpStep(0);
            else setOtpModalOpen(false);
          },
        }}
      >
        {otpStep === 0 ? (
          <div className="space-y-3.5 pt-2">
            <Alert
              type="info"
              showIcon
              message="Hệ thống sẽ gửi mã xác thực OTP đến email hiện tại để bảo vệ tài khoản của bạn."
            />
            <div>
              <label className="mb-1 block text-xs font-bold text-slate-700">Họ và tên mới</label>
              <Input
                value={otpFullName}
                onChange={(e) => setOtpFullName(e.target.value)}
                placeholder="Nhập họ và tên mới"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold text-slate-700">Email mới</label>
              <Input
                value={otpEmail}
                onChange={(e) => setOtpEmail(e.target.value)}
                placeholder="Nhập email mới"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold text-slate-700">Số điện thoại mới</label>
              <Input
                value={otpPhone}
                onChange={(e) => setOtpPhone(e.target.value)}
                placeholder="Nhập số điện thoại mới"
              />
            </div>
          </div>
        ) : (
          <div className="space-y-3.5 pt-2">
            <Alert
              type="success"
              showIcon
              message="Mã OTP đã được gửi về email của bạn!"
              description="Vui lòng kiểm tra hộp thư và nhập mã xác nhận bên dưới (hiệu lực 10 phút)."
            />
            <div>
              <label className="mb-1 block text-xs font-bold text-slate-700">Mã xác thực OTP</label>
              <Input
                size="large"
                value={otpCode}
                onChange={(e) => setOtpCode(e.target.value)}
                placeholder="Nhập mã OTP..."
              />
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
