import { purchasedClassLabel, classLabel, termLabel } from '@/utils/plan';
import { useEffect, useMemo, useState } from 'react';
import { Alert, Button, Card, Progress, Tag, Tooltip } from 'antd';
import dayjs from 'dayjs';
import { useNavigate } from 'react-router-dom';
import {
  CalendarDays,
  Check,
  CheckCircle2,
  CreditCard,
  Lock,
  Receipt,
  RefreshCw,
  Sparkles,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import OnlineCheckoutModal from '@/components/payment/OnlineCheckoutModal';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { membershipColors, membershipLabels, membershipName, membershipBlockReason, canUpgrade, matchesPlan, planName } from '@/utils/membership';
import { formatMembershipTime, formatDate, formatVND } from '@/utils/format';

export default function MemberPackagesPage() {
  const { packages, users, getMemberMembership, membershipSnapshot, refreshFromApi } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [checkoutOpen, setCheckoutOpen] = useState(false);
  const [checkoutMode, setCheckoutMode] = useState('register');
  const [selectedPkgId, setSelectedPkgId] = useState(null);

  // A receptionist can upgrade this account while the member tab is in the background.
  useEffect(() => {
    const refresh = () => {
      if (!checkoutOpen) refreshFromApi({ silent: true });
    };
    window.addEventListener('focus', refresh);
    return () => window.removeEventListener('focus', refresh);
  }, [checkoutOpen, refreshFromApi]);

  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const activePackages = useMemo(
    () => packages.filter((p) => p.status === 'Active'),
    [packages]
  );

  const membership = getMemberMembership(currentMember);
  const current = membership.selected;

  const { scheduled } = membership;
  const blocked = membershipBlockReason(membership);
  const hasSubscribedPlan = Boolean(current);
  const history = membership.records.filter((r) => ['Expired', 'Cancelled'].includes(r.status));

  const baseMonthlyPrice = useMemo(() => {
    const monthly = activePackages.find((p) => p.durationDays <= 35);
    return monthly ? monthly.price : 550000;
  }, [activePackages]);

  const daysLeft = current?.endAt
    ? Math.max(0, dayjs(current.endAt).diff(dayjs(), 'day', true))
    : null;
  const duration = current?.startAt && current.endAt
    ? dayjs(current.endAt).diff(dayjs(current.startAt), 'day', true)
    : 0;
  const remainingPct = duration > 0 && daysLeft !== null
    ? Math.min(100, Math.round(100 * daysLeft / duration))
    : 0;
  const isExpired = membership.status === 'Expired';

  const openCheckout = (pkgId = null) => {
    if (blocked || hasSubscribedPlan) return;
    setCheckoutMode('register');
    setSelectedPkgId(pkgId);
    setCheckoutOpen(true);
  };

  const openRenew = (pkgId = null) => {
    if (blocked || !hasSubscribedPlan) return;
    setCheckoutMode('renew');
    setSelectedPkgId(pkgId);
    setCheckoutOpen(true);
  };

  return (
    <div>
      <PageHeader
        title="Gói thành viên & Gia hạn gói tập"
        subtitle="Xem trạng thái gói, so sánh quyền lợi và đăng ký hoặc gia hạn gói tập"
        extra={
          <div className="flex flex-wrap items-center gap-2">
            <Button
              icon={<Receipt className="h-4 w-4" />}
              onClick={() => navigate('/payment/transactions')}
            >
              Lịch sử thanh toán
            </Button>
            {hasSubscribedPlan ? (
              <Button
                type="primary"
                icon={<RefreshCw className="h-4 w-4" />}
                onClick={() => openRenew()}
                disabled={Boolean(blocked) || activePackages.length === 0}
                className="!border-0 !bg-gradient-to-r !from-[#D97706] !to-[#F59E0B] !font-bold !text-white !shadow-sm !shadow-amber-600/25 hover:!from-[#B45309] hover:!to-[#D97706]"
              >
                {blocked || 'Gia hạn hoặc nâng cấp'}
              </Button>
            ) : (
              <Button
                type="primary"
                icon={<CreditCard className="h-4 w-4" />}
                onClick={() => openCheckout()}
                disabled={Boolean(blocked) || activePackages.length === 0}
                className="!border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] !font-bold !text-white !shadow-sm !shadow-teal-700/20 hover:!from-[#115E59] hover:!to-[#0F766E] dark:!from-[#14B8A6] dark:!to-[#2DD4BF] dark:!text-[#042F2E] dark:hover:!from-[#2DD4BF] dark:hover:!to-[#5EEAD4]"
              >
                {blocked || 'Đăng ký gói mới'}
              </Button>
            )}
          </div>
        }
      />

      {isExpired && (
        <Alert
          type="error"
          showIcon
          className="mb-5"
          message="Gói thành viên của bạn đã hết hạn!"
          description="Bạn có thể đăng ký gói mới hoặc liên hệ lễ tân để gia hạn."
        />
      )}

      {membership.unmatchedPayment && (
        <Alert
          className="mb-5" type="warning" showIcon
          message="Đã nhận thanh toán, đang chờ xác nhận gói thành viên"
          description={<>Giao dịch <strong>{membership.unmatchedPayment.id}</strong> chưa có gói tương ứng.
            Vui lòng không chuyển tiền lại. Nếu tình trạng này kéo dài, hãy cung cấp mã giao dịch cho lễ tân để đối soát.</>}
          action={<Button onClick={() => refreshFromApi({ silent: true })}>Tải lại gói</Button>}
        />
      )}

      {membership.status === 'Error' && (
        <Alert className="mb-5" type="error" showIcon message="Không tải được gói tập"
          description={membershipSnapshot?.error} />
      )}

      {/* Current Membership Hero Banner */}
      <div
        className="mb-6 flex flex-col justify-between gap-6 rounded-2xl border border-[#2DD4BF]/35 p-6 text-white md:flex-row md:items-center"
        style={{
          background: 'linear-gradient(125deg, #080B12 0%, #0F3D3E 62%, #0F766E 100%)',
        }}
      >
        <div className="space-y-2">
          <div className="flex flex-wrap items-center gap-2">
            <Tag color={membershipColors[membership.status]}>
              {membership.unmatchedPayment && !current ? 'Đã thanh toán' : membershipLabels[membership.status]}
            </Tag>
            <span className="text-xs text-[#CCFBF1]">
              Hội viên: <strong>{currentMember?.fullName}</strong>
            </span>
          </div>

          <h2 className="text-2xl font-black tracking-tight text-white">
            {membership.unmatchedPayment && !current ? 'Đang chờ đồng bộ gói' : membershipName(membership)}
          </h2>

          {current && <p className="flex flex-wrap items-center gap-4 text-xs text-[#E5E7EB]">
            <span className="inline-flex items-center gap-1.5">
              <CalendarDays className="h-3.5 w-3.5 text-[#5EEAD4]" />
              {current.benefits && <span className="mr-2">{purchasedClassLabel(current)} · </span>}
              Hiệu lực đến: <strong>{formatMembershipTime(current.endAt)}</strong>
            </span>
          </p>}
        </div>

        {membership.status === 'Active' && daysLeft !== null && (
        <div className="min-w-[240px] rounded-xl border border-white/15 bg-[#080B12]/65 p-4">
          <div className="mb-1.5 flex items-center justify-between text-xs">
            <span className="text-[#D1D5DB]">Thời hạn còn lại</span>
            <span className="tabular-nums font-extrabold text-[#2DD4BF]">
              {Math.ceil(daysLeft)} ngày
            </span>
          </div>
          <Progress
            percent={remainingPct}
            showInfo={false}
            strokeColor="#2DD4BF"
            trailColor="rgba(255,255,255,0.18)"
            size="small"
          />
        </div>
        )}
      </div>

      {scheduled && (
        <Alert
          className="mb-5"
          type="info"
          showIcon
          message={<strong>Gói tiếp theo · {planName(scheduled)}</strong>}
          description={
            <div className="space-y-1">
              <p>Chờ kích hoạt từ <strong>{formatMembershipTime(scheduled.startAt)}</strong> đến {formatMembershipTime(scheduled.endAt)}.</p>
              {membership.status === 'Active' && <p>Bạn vẫn sử dụng quyền lợi của {planName(current)} đến khi gói hiện tại hết hạn.</p>}
            </div>
          }
        />
      )}

      {history.length > 0 && (
        <Card size="small" title="Lịch sử gói tập" className="mb-5">
          <ul className="space-y-2">
            {history.map((record) => (
              <li key={record.membershipId} className="flex flex-wrap items-center gap-2">
                <Tag color={membershipColors[record.status]}>{membershipLabels[record.status]}</Tag>
                <span>{record.planName} · {formatDate(record.startAt)} – {formatMembershipTime(record.cancelledAt || record.endAt)}{record.cancellationReason?.startsWith('Upgraded to ') ? ' · Đã nâng cấp' : ''}</span>
              </li>
            ))}
          </ul>
        </Card>
      )}

      {/* Package Comparison Grid */}
      <div className="mb-3 flex items-center justify-between">
        <div>
          <h3 className="text-base font-bold text-[#111827] dark:text-white">
            Danh sách các gói thành viên đang mở bán
          </h3>
          <p className="text-xs text-[#6B7280] dark:text-[#9CA3AF]">
            {hasSubscribedPlan ? 'Bạn có thể nâng cấp lên gói có bậc cao hơn, bất kể giá gói.' : 'So sánh quyền lợi và chọn gói phù hợp để đăng ký gói mới'}
          </p>
        </div>
      </div>

      <div className="grid grid-cols-1 gap-5 md:grid-cols-3">
        {activePackages.map((pkg) => {
          const isCurrent = matchesPlan(current, pkg);
          const isNext = matchesPlan(scheduled, pkg);
          const eligible = canUpgrade(current, pkg);
          const isLockedByOther = blocked || (hasSubscribedPlan && !eligible);
          const months = Math.max(1, Math.round((pkg.durationDays || 30) / 30));
          const perMonth = Math.round(pkg.price / months);
          const savingPct =
            months > 1 && baseMonthlyPrice > 0
              ? Math.max(0, Math.round((1 - perMonth / baseMonthlyPrice) * 100))
              : 0;

          return (
            <Card
              key={pkg.id}
              className={`rounded-xl transition ${
                isCurrent
                  ? 'ring-2 ring-[#0F766E] shadow-md dark:ring-[#2DD4BF]'
                  : isLockedByOther
                    ? 'opacity-80'
                    : 'hover:-translate-y-0.5 hover:shadow-md'
              }`}
              styles={{
                body: {
                  display: 'flex',
                  flexDirection: 'column',
                  height: '100%',
                  justifyContent: 'space-between',
                },
              }}
            >
              <div>
                <div className="flex items-center justify-between gap-2">
                  <h4 className="text-base font-bold text-[#111827] dark:text-white">
                    {pkg.name}
                  </h4>
                  {isCurrent ? (
                    <Tag color="cyan" className="m-0 font-semibold">
                      {membership.status === 'Suspended' ? 'Tạm ngưng' : 'Đang dùng'}
                    </Tag>
                  ) : isNext ? (
                    <Tag color="blue" className="m-0">Chờ kích hoạt</Tag>
                  ) : savingPct > 0 ? (
                    <Tag color="green" className="m-0 font-semibold">
                      Tiết kiệm {savingPct}%
                    </Tag>
                  ) : null}
                </div>

                <div className="mt-4 flex items-baseline gap-1.5">
                  <span className="tabular-nums text-2xl font-black text-[#111827] dark:text-white">
                    {formatVND(pkg.price)}
                  </span>
                  <span className="text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                    / {termLabel(pkg)} · Bậc {pkg.priority ?? 1}
                  </span>
                </div>

                <p className="mt-1 text-xs font-bold text-[#0F766E] dark:text-[#2DD4BF]">
                  Quy đổi ~{formatVND(perMonth)} / tháng
                </p>

                <p className="mt-3 text-xs leading-relaxed text-[#4B5563] dark:text-[#9CA3AF]">
                  {pkg.description}
                </p>

                <ul className="mt-4 space-y-2 border-t border-[#F1F3F5] pt-4 text-xs text-[#374151] dark:border-[#1E2330] dark:text-[#D1D5DB]">
                  <li className="flex items-center gap-2">
                    <Check className="h-4 w-4 shrink-0 text-[#0F766E] dark:text-[#2DD4BF]" />
                    <span>Sử dụng liên tục trong {termLabel(pkg)}</span>
                  </li>
                  <li className="flex items-center gap-2">
                    <Check className="h-4 w-4 shrink-0 text-[#0F766E] dark:text-[#2DD4BF]" />
                    <span>
                      {classLabel(pkg.maxClassesPerWeek, pkg)}
                    </span>
                  </li>
                  <li className="flex items-center gap-2">
                    <Sparkles className="h-4 w-4 shrink-0 text-[#0F766E] dark:text-[#2DD4BF]" />
                    <span>Bao gồm Trợ lý AI SportHub & xuất hóa đơn PDF</span>
                  </li>
                </ul>
              </div>

              <div className="mt-6">
                {blocked ? (
                  <Tooltip title={blocked}>
                    <span className="block">
                      <Button block disabled size="large" icon={<Lock className="h-4 w-4" />}>
                        {isNext ? (isCurrent ? 'Đã gia hạn · Chờ kích hoạt' : 'Đã đăng ký · Chờ kích hoạt') : blocked}
                      </Button>
                    </span>
                  </Tooltip>
                ) : isCurrent ? (
                  <div className="space-y-2.5">
                    <Button
                      block
                      size="large"
                      disabled
                      icon={<CheckCircle2 className="h-4 w-4" />}
                      className="!h-11 !cursor-default !border-0 !bg-gradient-to-r !from-[#059669] !to-[#10B981] !font-extrabold !text-white !opacity-100 !shadow-md !shadow-emerald-600/30 dark:!from-[#10B981] dark:!to-[#34D399] dark:!text-[#022C22]"
                    >
                      Đã đăng ký
                    </Button>
                    <Button
                      block
                      size="large"
                      icon={<RefreshCw className="h-4 w-4" />}
                      className="!h-10 !border-amber-500/70 !bg-amber-50 !font-bold !text-amber-700 hover:!border-amber-600 hover:!bg-amber-100 dark:!border-amber-400/60 dark:!bg-amber-500/15 dark:!text-amber-300 dark:hover:!bg-amber-500/25"
                      onClick={() => openRenew(pkg.id)}
                    >
                      Gia hạn gói này
                    </Button>
                  </div>
                ) : eligible ? (
                  <Button block size="large" type="primary" onClick={() => openRenew(pkg.id)}>
                    Nâng cấp ngay
                  </Button>
                ) : hasSubscribedPlan ? (
                  <Button block disabled size="large">
                    Chỉ nâng cấp lên bậc cao hơn
                  </Button>
                ) : (
                  <Button
                    type="primary"
                    block
                    size="large"
                    icon={<CreditCard className="h-4 w-4" />}
                    className="!h-11 !border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] !font-bold !text-white !shadow-md !shadow-teal-700/20 hover:!from-[#115E59] hover:!to-[#0F766E] dark:!from-[#14B8A6] dark:!to-[#2DD4BF] dark:!text-[#042F2E] dark:hover:!from-[#2DD4BF] dark:hover:!to-[#5EEAD4]"
                    onClick={() => openCheckout(pkg.id)}
                  >
                    Đăng ký gói ngay
                  </Button>
                )}
              </div>
            </Card>
          );
        })}
      </div>

      {/* Reusable Online Checkout Modal (VietQR / Thẻ quốc tế / Thẻ nội địa) */}
      <OnlineCheckoutModal
        purchaseOnly={checkoutMode === 'register'}
        mode={checkoutMode}
        open={checkoutOpen}
        onClose={() => setCheckoutOpen(false)}
        preselectedPackageId={selectedPkgId}
      />
    </div>
  );
}
