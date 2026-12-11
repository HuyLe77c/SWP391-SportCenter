import { useEffect, useMemo, useRef, useState } from 'react';
import { Alert, Avatar, Button, Descriptions, Form, Input, List, Modal, Space, Spin, Typography } from 'antd';
import dayjs from 'dayjs';
import { Camera } from 'lucide-react';
import AccountSettingsLayout from './AccountSettingsLayout';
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

const NOT_UPDATED = 'Chưa cập nhật';

const ROLE_CONFIG = {
  [ROLES.MEMBER]: {
    extraKey: 'goal',
    extraLabel: 'Mục tiêu tập luyện cá nhân',
    extraPlaceholder: 'VD: Giảm 5kg mỡ & tăng sức bền tim mạch...',
  },
  [ROLES.COACH]: {
    extraKey: 'specialty',
    extraLabel: 'Chuyên môn huấn luyện & Chứng chỉ',
    extraPlaceholder: 'VD: Gym & CrossFit · Chứng chỉ NSCA-CPT...',
  },
  [ROLES.MANAGER]: {
    extraKey: 'department',
    extraLabel: 'Chi nhánh & Bộ phận phụ trách',
    extraPlaceholder: 'VD: Điều hành tổng thể · Đại học FPT University TP. Hồ Chí Minh...',
  },
  [ROLES.RECEPTIONIST]: {
    extraKey: 'shiftNote',
    extraLabel: 'Quầy trực & Ca làm việc',
    extraPlaceholder: 'VD: Quầy lễ tân chính · Ca sáng (06:00 – 14:00)...',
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
  const { user, role } = useAuth();
  return <ProfileSettings key={user?.id ?? role} />;
}

function ProfileSettings() {
  const { user, role, updateProfile } = useAuth();
  const {
    users, classes, bookings, checkins, supportTickets, checkinDayState,
    membershipSnapshot, saveUser, refreshFromApi,
  } = useData();
  const fileInputRef = useRef(null);
  const isLiveMember = !ENV.USE_MOCK && role === ROLES.MEMBER;
  const isLiveReadOnlyStaff =
    !ENV.USE_MOCK && (role === ROLES.COACH || role === ROLES.RECEPTIONIST);

  const roleCfg = ROLE_CONFIG[role] || ROLE_CONFIG[ROLES.MEMBER];
  const roleMeta = ROLE_META[role] || { label: 'Thành viên', shortLabel: 'Member' };

  const [liveMemberDetail, setLiveMemberDetail] = useState(null);
  const [memberLoadStatus, setMemberLoadStatus] = useState('loading');

  useEffect(() => {
    if (!isLiveMember || !user?.memberId) return undefined;
    let cancelled = false;
    usersApi
      .getMemberById(user.memberId)
      .then((detail) => {
        if (cancelled) return;
        setLiveMemberDetail(detail);
        setMemberLoadStatus(detail ? 'ready' : 'error');
      })
      .catch(() => {
        if (!cancelled) setMemberLoadStatus('error');
      });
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
            goal: user?.goal ?? matched?.goal ?? liveMemberDetail.notes ?? '',
          }
        : {}),
      avatarUrl: user?.avatarUrl ?? matched?.avatarUrl ?? '',
    };
  }, [users, user, liveMemberDetail]);

  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [address, setAddress] = useState('');
  const [extraValue, setExtraValue] = useState('');
  const [avatarUrl, setAvatarUrl] = useState('');
  const [savingProfile, setSavingProfile] = useState(false);

  // Modal đổi Họ tên / Email / SĐT qua OTP cho Member (Live API)
  const [pendingIdentity, setPendingIdentity] = useState(null);
  const [otpCode, setOtpCode] = useState('');
  const [otpSubmitting, setOtpSubmitting] = useState(false);

  const savedName = currentRecord.fullName || '';
  const savedEmail = currentRecord.email || '';
  const savedPhone = currentRecord.phone || '';
  const savedAddress = currentRecord.address ?? currentRecord.raw?.address ?? '';
  const savedExtra = currentRecord[roleCfg.extraKey] ?? '';
  const savedAvatar = currentRecord.avatarUrl || '';

  const syncFormFromRecord = () => {
    setFullName(savedName);
    setEmail(savedEmail);
    setPhone(savedPhone);
    setAddress(savedAddress);
    setExtraValue(savedExtra);
    setAvatarUrl(savedAvatar);
  };

  useEffect(() => setFullName(savedName), [savedName]);
  useEffect(() => setEmail(savedEmail), [savedEmail]);
  useEffect(() => setPhone(savedPhone), [savedPhone]);
  useEffect(() => setAddress(savedAddress), [savedAddress]);
  useEffect(() => setExtraValue(savedExtra), [savedExtra]);
  useEffect(() => setAvatarUrl(savedAvatar), [savedAvatar]);

  const accountCode = currentRecord.memberNumber || currentRecord.employeeNumber;

  // Thống kê tóm tắt thích ứng theo 4 vai trò từ dữ liệu live
  const highlights = useMemo(() => {
    if (role === ROLES.MEMBER) {
      const expiryStr = currentRecord.membershipExpiry;
      let expiryText = NOT_UPDATED;
      if (expiryStr) {
        const diffDays = dayjs(expiryStr).diff(dayjs().startOf('day'), 'day');
        const fmt = dayjs(expiryStr).format('DD/MM/YYYY');
        expiryText = diffDays >= 0 ? `${fmt} (Còn ${diffDays} ngày)` : `${fmt} (Đã hết hạn)`;
      }
      const myConfirmedClasses = bookings.filter(
        (b) => b.memberId === currentRecord.id && b.status === 'Confirmed'
      ).length;

      const membershipStatus = !isLiveMember || membershipSnapshot?.status === 'Ready'
        ? null
        : membershipSnapshot?.status === 'Error' ? 'Không tải được dữ liệu gói tập' : 'Đang tải';
      return [
        ['Gói hiện tại', membershipStatus || currentRecord.membershipPackage || 'Chưa có gói'],
        ['Ngày hết hạn', membershipStatus || expiryText],
        ['Lớp đã đặt', `${myConfirmedClasses} lớp đang xác nhận`],
      ];
    }

    if (role === ROLES.COACH) {
      const myClasses = classes.filter((c) => c.coachId === currentRecord.id);
      const totalStudents = myClasses.reduce((sum, c) => sum + (c.enrolled || 0), 0);
      return [
        ['Chuyên môn', currentRecord.specialty],
        ['Lớp phụ trách', `${myClasses.length} lớp đang mở`],
        ['Học viên theo dõi', `${totalStudents} học viên đang tập`],
      ];
    }

    if (role === ROLES.MANAGER) {
      const activeUsers = users.filter((u) => u.status === 'Active').length;
      return [
        ['Phân quyền', currentRecord.roles?.join(', ') || roleMeta.label],
        ['Chi nhánh & bộ phận', currentRecord.department],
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
      ['Khu vực trực', currentRecord.shiftNote],
      ['Check-in hôm nay', ENV.USE_MOCK || checkinDayState === 'loaded'
        ? `${todayCheckins} lượt đã xác nhận`
        : checkinDayState === 'error' ? 'Không tải được dữ liệu check-in' : NOT_UPDATED],
      ['Phiếu hỗ trợ mở', `${openTickets} phiếu đang xử lý`],
    ];
  }, [
    role, currentRecord, bookings, classes, users, checkins, supportTickets,
    roleMeta.label, isLiveMember, membershipSnapshot?.status, checkinDayState,
  ]);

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
    syncFormFromRecord();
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

  const saveMemberDetails = async (memberId, cleanAddress, cleanExtra, identity) => {
    let savedIdentity = null;
    if (identity) {
      const refreshed = await usersApi.getMemberById(memberId).catch(() => null);
      setLiveMemberDetail(refreshed || { ...liveMemberDetail, address: savedAddress, ...identity });
      savedIdentity = {
        fullName: refreshed?.fullName ?? identity.fullName ?? savedName,
        email: refreshed?.email ?? identity.email ?? savedEmail,
        phone: refreshed?.phoneNumber ?? identity.phoneNumber ?? savedPhone,
      };
    }

    try {
      if (cleanAddress !== savedAddress.trim()) {
        const detail = await usersApi.updateMember(memberId, { address: cleanAddress });
        if (detail) setLiveMemberDetail(detail);
      }
    } catch (err) {
      if (savedIdentity) updateProfile(savedIdentity);
      notify.error(savedIdentity
        ? 'Đã lưu thông tin xác thực OTP, nhưng cập nhật địa chỉ thất bại. Vui lòng lưu địa chỉ lại.'
        : err?.message || 'Cập nhật địa chỉ thất bại.');
      return;
    }

    updateProfile({ ...savedIdentity, avatarUrl, address: cleanAddress, [roleCfg.extraKey]: cleanExtra });
    notify.success(identity
      ? 'Đã xác thực OTP và cập nhật thông tin hồ sơ thành công!'
      : 'Đã cập nhật địa chỉ và thông tin hồ sơ hội viên!');
  };

  const handleConfirmOtpChange = async () => {
    if (otpSubmitting || !pendingIdentity) return;
    if (!otpCode.trim()) {
      notify.warning('Vui lòng nhập mã OTP đã được gửi về email.');
      return;
    }

    setOtpSubmitting(true);
    try {
      await usersApi.confirmMemberProfileChange(otpCode.trim());
      await saveMemberDetails(
        pendingIdentity.memberId, pendingIdentity.address, pendingIdentity.goal, pendingIdentity.changes
      );
      setPendingIdentity(null);
      await refreshFromApi();
    } catch (err) {
      notify.error(err?.message || 'Mã OTP không hợp lệ hoặc đã hết hạn.');
    } finally {
      setOtpSubmitting(false);
    }
  };

  const handleSave = async () => {
    if (savingProfile || otpSubmitting || pendingIdentity) return;

    const cleanName = fullName.trim();
    const cleanPhone = phone.trim();
    const cleanAddress = address.trim();
    const cleanExtra = extraValue.trim();

    if (isLiveMember) {
      const memberId = currentRecord.memberId || user?.memberId;
      if (!memberId) {
        notify.error('Không xác định được mã hồ sơ hội viên.');
        return;
      }

      const cleanEmail = email.trim();
      const changes = {};
      if (cleanName !== savedName.trim()) {
        if (!cleanName) {
          notify.warning('Vui lòng nhập họ và tên.');
          return;
        }
        changes.fullName = cleanName;
      }
      if (cleanEmail !== savedEmail.trim()) {
        if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(cleanEmail)) {
          notify.warning('Email không hợp lệ.');
          return;
        }
        changes.email = cleanEmail;
      }
      if (cleanPhone !== savedPhone.trim()) {
        if (!/^[0-9+\-\s]{8,15}$/.test(cleanPhone)) {
          notify.warning('Số điện thoại không hợp lệ (cần 8–15 chữ số).');
          return;
        }
        changes.phoneNumber = cleanPhone;
      }

      setSavingProfile(true);
      try {
        if (Object.keys(changes).length > 0) {
          await usersApi.requestMemberProfileChange(changes);
          setOtpCode('');
          setPendingIdentity({ memberId, changes, address: cleanAddress, goal: cleanExtra });
          notify.success('Đã gửi mã xác thực OTP về email hiện tại.');
        } else {
          await saveMemberDetails(memberId, cleanAddress, cleanExtra);
        }
      } catch (err) {
        notify.error(err?.message || 'Không gửi được yêu cầu xác thực OTP.');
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
      [roleCfg.extraKey]: cleanExtra,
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
  const [passwordModalOpen, setPasswordModalOpen] = useState(false);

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
      setPasswordModalOpen(false);
    } catch (err) {
      notify.error(err?.message || 'Đổi mật khẩu thất bại. Vui lòng kiểm tra lại mật khẩu hiện tại.');
    } finally {
      setChangingPassword(false);
    }
  };


  const memberLoading = isLiveMember && user?.memberId && memberLoadStatus === 'loading';
  const memberLoadFailed = isLiveMember && (!user?.memberId || memberLoadStatus === 'error');
  const accountDetails = [
    ['Vai trò hệ thống', roleMeta.label],
    ...(accountCode ? [[role === ROLES.MEMBER ? 'Mã hội viên' : 'Mã nhân viên', accountCode]] : []),
    ...(currentRecord.status
      ? [['Trạng thái', currentRecord.status === 'Active' ? 'Đang hoạt động' : 'Tạm khóa']]
      : []),
    ...highlights,
  ];

  const basic = (
    <div className="account-settings__basic">
      <Form layout="vertical" requiredMark={false} onFinish={handleSave}>
        {isLiveReadOnlyStaff && (
          <Typography.Paragraph type="secondary">
            Thông tin nhân sự do Quản lý Trung tâm quản lý.
          </Typography.Paragraph>
        )}
        {memberLoadFailed && (
          <Alert className="mb-4" type="error" showIcon message="Không tải được chi tiết hồ sơ hội viên." />
        )}
        {memberLoading && (
          <Space className="mb-4" role="status"><Spin size="small" /> Đang tải hồ sơ hội viên</Space>
        )}
        <Form.Item label="Họ và tên" htmlFor="profile-name">
          <Input id="profile-name"
            value={fullName}
            readOnly={isLiveReadOnlyStaff}
            className={isLiveReadOnlyStaff ? 'account-settings__readonly' : undefined}
            onChange={(e) => setFullName(e.target.value)}
          />
        </Form.Item>
        <Form.Item label="Email đăng nhập" htmlFor="profile-email">
          <Input
            id="profile-email"
            value={email}
            readOnly={!isLiveMember}
            className={!isLiveMember ? 'account-settings__readonly' : undefined}
            onChange={(e) => setEmail(e.target.value)}
          />
        </Form.Item>
        <Form.Item label="Số điện thoại" htmlFor="profile-phone">
          <Input id="profile-phone"
            value={phone}
            readOnly={isLiveReadOnlyStaff}
            className={isLiveReadOnlyStaff ? 'account-settings__readonly' : undefined}
            onChange={(e) => setPhone(e.target.value)}
          />
        </Form.Item>
        <Form.Item label="Vai trò hệ thống" htmlFor="profile-role">
          <Input id="profile-role" readOnly className="account-settings__readonly" value={roleMeta.label} />
        </Form.Item>
        {role === ROLES.MEMBER && (
          <Form.Item label="Địa chỉ liên hệ" htmlFor="profile-address">
            <Input id="profile-address" value={address} onChange={(e) => setAddress(e.target.value)} disabled={memberLoading} />
          </Form.Item>
        )}
        <Form.Item label={roleCfg.extraLabel} htmlFor="profile-extra">
          <Input.TextArea id="profile-extra"
            rows={3}
            readOnly={isLiveReadOnlyStaff}
            className={isLiveReadOnlyStaff ? 'account-settings__readonly' : undefined}
            value={extraValue}
            onChange={(e) => setExtraValue(e.target.value)}
            placeholder={isLiveReadOnlyStaff ? undefined : roleCfg.extraPlaceholder}
          />
        </Form.Item>
        {role === ROLES.COACH && currentRecord.certification && (
          <Form.Item label="Chứng chỉ" htmlFor="profile-certificate">
            <Input id="profile-certificate" readOnly className="account-settings__readonly" value={currentRecord.certification} />
          </Form.Item>
        )}
        {role === ROLES.MEMBER && (
          <Space wrap size={[6, 8]} className="mb-6">
            {GOAL_CHIPS.map((goal) => (
              <Button key={goal} size="small" shape="round" onClick={() => handlePickGoal(goal)}>
                + {goal}
              </Button>
            ))}
          </Space>
        )}
        {!isLiveReadOnlyStaff && (
          <div>
            <Space wrap>
              <Button type="primary" htmlType="submit" loading={savingProfile} disabled={memberLoading || otpSubmitting}>
                Lưu hồ sơ
              </Button>
              <Button onClick={handleReset}>Hoàn tác</Button>
            </Space>
          </div>
        )}
      </Form>
      <div className="account-settings__avatar">
        <Typography.Text>Ảnh đại diện</Typography.Text>
        <Avatar size={120} src={avatarUrl || undefined}>
          {getInitials(fullName.trim() || currentRecord.fullName)}
        </Avatar>
        <input ref={fileInputRef} type="file" accept="image/*" onChange={handleAvatarFileChange} hidden />
        <Button icon={<Camera size={16} />} onClick={handlePickAvatarClick}>Đổi ảnh đại diện</Button>
        {avatarUrl && <Button danger type="link" onClick={handleRemoveAvatar}>Gỡ ảnh</Button>}
      </div>
    </div>
  );

  return (
    <>
      <AccountSettingsLayout
        basic={basic}
        security={
          <List className="account-settings__security">
            <List.Item actions={[
              <Button key="change" type="link" onClick={() => setPasswordModalOpen(true)}>Thay đổi</Button>,
            ]}>
              <List.Item.Meta title="Mật khẩu đăng nhập" description="Mật khẩu mới cần ít nhất 8 ký tự." />
            </List.Item>
          </List>
        }
        account={
          <Descriptions layout="vertical" column={{ xs: 1, sm: 1, md: 2, lg: 2, xl: 2, xxl: 2 }}>
            {accountDetails.map(([label, value]) => (
              <Descriptions.Item key={label} label={label}>
                {value || (role === ROLES.MANAGER ? '—' : NOT_UPDATED)}
              </Descriptions.Item>
            ))}
          </Descriptions>
        }
      />

      <Modal
        title="Đổi mật khẩu đăng nhập"
        open={passwordModalOpen}
        onCancel={() => !changingPassword && setPasswordModalOpen(false)}
        onOk={handleChangePassword}
        confirmLoading={changingPassword}
        okText="Đổi mật khẩu"
        cancelText="Hủy"
      >
        <Form layout="vertical" onFinish={handleChangePassword}>
          <Form.Item label="Mật khẩu hiện tại" htmlFor="profile-current-password">
            <Input.Password id="profile-current-password" autoComplete="current-password" value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} />
          </Form.Item>
          <Form.Item label="Mật khẩu mới" htmlFor="profile-new-password">
            <Input.Password id="profile-new-password" autoComplete="new-password" value={newPassword} onChange={(e) => setNewPassword(e.target.value)} />
          </Form.Item>
          <Form.Item label="Xác nhận mật khẩu mới" htmlFor="profile-confirm-password">
            <Input.Password id="profile-confirm-password" autoComplete="new-password" value={confirmNewPassword} onChange={(e) => setConfirmNewPassword(e.target.value)} />
          </Form.Item>
        </Form>
      </Modal>

      <Modal
        title="Xác nhận thay đổi hồ sơ"
        open={Boolean(pendingIdentity)}
        onCancel={() => !otpSubmitting && setPendingIdentity(null)}
        okText="Xác thực và lưu"
        cancelText="Hủy"
        confirmLoading={otpSubmitting}
        cancelButtonProps={{ disabled: otpSubmitting }}
        onOk={handleConfirmOtpChange}
      >
        <Form layout="vertical" onFinish={handleConfirmOtpChange}>
          <Typography.Paragraph>
            Nhập mã OTP đã gửi đến email hiện tại để lưu hồ sơ. Mã có hiệu lực trong 10 phút.
          </Typography.Paragraph>
          <Form.Item label="Mã xác thực OTP" htmlFor="profile-otp-code">
            <Input
              id="profile-otp-code"
              inputMode="numeric"
              autoComplete="one-time-code"
              value={otpCode}
              onChange={(e) => setOtpCode(e.target.value)}
            />
          </Form.Item>
        </Form>
      </Modal>
    </>
  );
}
