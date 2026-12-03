import { useMemo, useState } from 'react';
import { Alert, Button, Card, Progress, Tag } from 'antd';
import dayjs from 'dayjs';
import { useNavigate } from 'react-router-dom';
import {
  CalendarDays,
  Check,
  CreditCard,
  Receipt,
  ShieldCheck,
  Sparkles,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import OnlineCheckoutModal from '@/components/payment/OnlineCheckoutModal';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { formatDate, formatVND } from '@/utils/format';

export default function MemberPackagesPage() {
  const { packages, users, bookings } = useData();
  const { user } = useAuth();
  const navigate = useNavigate();

  const [checkoutOpen, setCheckoutOpen] = useState(false);
  const [selectedPkgId, setSelectedPkgId] = useState(null);

  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const activePackages = useMemo(
    () => packages.filter((p) => p.status === 'Active'),
    [packages]
  );

  const currentPkgObj = useMemo(
    () => packages.find((p) => p.name === currentMember?.membershipPackage) || null,
    [packages, currentMember]
  );

  const baseMonthlyPrice = useMemo(() => {
    const monthly = activePackages.find((p) => p.durationDays <= 35);
    return monthly ? monthly.price : 550000;
  }, [activePackages]);

  const daysLeft = useMemo(() => {
    if (!currentMember?.membershipExpiry) return -1;
    return dayjs(currentMember.membershipExpiry).diff(dayjs().startOf('day'), 'day');
  }, [currentMember]);

  const isExpired = daysLeft < 0;
  const totalDuration = currentPkgObj?.durationDays || 90;
  const remainingPct = isExpired
    ? 0
    : Math.min(100, Math.max(4, Math.round((daysLeft / totalDuration) * 100)));

  const myWeeklyClassCount = useMemo(
    () =>
      bookings.filter((b) => b.memberId === currentMember?.id && b.status === 'Confirmed')
        .length,
    [bookings, currentMember]
  );

  const openCheckout = (pkgId = null) => {
    setSelectedPkgId(pkgId);
    setCheckoutOpen(true);
  };

  return (
    <div>
      <PageHeader
        title="Gói thành viên & Gia hạn gói tập"
        subtitle="Xem trạng thái gói đang sử dụng, so sánh quyền lợi và đăng ký / gia hạn trực tuyến qua VietQR, VNPay, MoMo"
        extra={
          <div className="flex flex-wrap items-center gap-2">
            <Button
              icon={<Receipt className="h-4 w-4" />}
              onClick={() => navigate('/payment/transactions')}
            >
              Lịch sử thanh toán
            </Button>
            <Button
              type="primary"
              icon={<CreditCard className="h-4 w-4" />}
              onClick={() => openCheckout(currentPkgObj?.id || activePackages[0]?.id || null)}
            >
              Gia hạn gói ngay
            </Button>
          </div>
        }
      />

      {isExpired && (
        <Alert
          type="error"
          showIcon
          className="mb-5"
          message="Gói thành viên của bạn đã hết hạn!"
          description="Hãy chọn một gói tập bên dưới và thanh toán trực tuyến để tiếp tục đặt lớp và check-in tại trung tâm."
        />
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
            <span
              className={`inline-flex items-center gap-1.5 rounded-full px-2.5 py-0.5 text-xs font-bold ${
                isExpired
                  ? 'bg-[#BE123C]/80 text-white'
                  : 'bg-[#2DD4BF]/20 text-[#5EEAD4]'
              }`}
            >
              <span
                className={`h-1.5 w-1.5 rounded-full ${
                  isExpired ? 'bg-white' : 'bg-[#2DD4BF]'
                }`}
              />
              {isExpired ? 'ĐÃ HẾT HẠN' : 'ĐANG HOẠT ĐỘNG'}
            </span>
            <span className="text-xs text-[#CCFBF1]">
              Hội viên: <strong>{currentMember?.fullName}</strong>
            </span>
          </div>

          <h2 className="text-2xl font-black tracking-tight text-white">
            {currentMember?.membershipPackage || 'Chưa đăng ký gói thành viên'}
          </h2>

          <p className="flex flex-wrap items-center gap-4 text-xs text-[#E5E7EB]">
            <span className="inline-flex items-center gap-1.5">
              <CalendarDays className="h-3.5 w-3.5 text-[#5EEAD4]" />
              Hiệu lực đến: <strong>{formatDate(currentMember?.membershipExpiry)}</strong>
            </span>
            <span className="inline-flex items-center gap-1.5">
              <ShieldCheck className="h-3.5 w-3.5 text-[#5EEAD4]" />
              Lớp tuần này:{' '}
              <strong>
                {myWeeklyClassCount} /{' '}
                {currentPkgObj?.maxClassesPerWeek >= 99
                  ? 'Không giới hạn'
                  : `${currentPkgObj?.maxClassesPerWeek || 6} lớp`}
              </strong>
            </span>
          </p>
        </div>

        <div className="min-w-[240px] rounded-xl border border-white/15 bg-[#080B12]/65 p-4">
          <div className="mb-1.5 flex items-center justify-between text-xs">
            <span className="text-[#D1D5DB]">Thời hạn còn lại</span>
            <span className="tabular-nums font-extrabold text-[#2DD4BF]">
              {isExpired ? '0 ngày' : `${daysLeft} ngày`}
            </span>
          </div>
          <Progress
            percent={remainingPct}
            showInfo={false}
            strokeColor={isExpired ? '#FB7185' : '#2DD4BF'}
            trailColor="rgba(255,255,255,0.18)"
            size="small"
          />
          <p className="mt-2 text-[11.5px] text-[#9CA3AF]">
            Gia hạn mới sẽ tự động cộng dồn ngày vào hạn hiện tại của bạn.
          </p>
        </div>
      </div>

      {/* Package Comparison Grid */}
      <div className="mb-3 flex items-center justify-between">
        <div>
          <h3 className="text-base font-bold text-[#111827] dark:text-white">
            Danh sách các gói thành viên đang mở bán
          </h3>
          <p className="text-xs text-[#6B7280] dark:text-[#9CA3AF]">
            So sánh quyền lợi và chọn gói phù hợp để đăng ký hoặc nâng cấp tức thì
          </p>
        </div>
      </div>

      <div className="grid grid-cols-1 gap-5 md:grid-cols-3">
        {activePackages.map((pkg) => {
          const isCurrent = pkg.name === currentMember?.membershipPackage;
          const months = Math.max(1, Math.round((pkg.durationDays || 30) / 30));
          const perMonth = Math.round(pkg.price / months);
          const savingPct =
            months > 1 && baseMonthlyPrice > 0
              ? Math.max(0, Math.round((1 - perMonth / baseMonthlyPrice) * 100))
              : 0;

          return (
            <Card
              key={pkg.id}
              className={`rounded-xl transition hover:-translate-y-0.5 hover:shadow-md ${
                isCurrent ? 'ring-2 ring-[#0F766E] dark:ring-[#2DD4BF]' : ''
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
                      Đang dùng
                    </Tag>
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
                    / {pkg.durationDays} ngày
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
                    <span>Sử dụng liên tục trong {pkg.durationDays} ngày</span>
                  </li>
                  <li className="flex items-center gap-2">
                    <Check className="h-4 w-4 shrink-0 text-[#0F766E] dark:text-[#2DD4BF]" />
                    <span>
                      {pkg.maxClassesPerWeek >= 99
                        ? 'Không giới hạn số lớp nhóm / tuần'
                        : `Tham gia tối đa ${pkg.maxClassesPerWeek} lớp nhóm / tuần`}
                    </span>
                  </li>
                  <li className="flex items-center gap-2">
                    <Sparkles className="h-4 w-4 shrink-0 text-[#0F766E] dark:text-[#2DD4BF]" />
                    <span>Bao gồm Trợ lý AI SportHub & xuất hóa đơn PDF</span>
                  </li>
                </ul>
              </div>

              <div className="mt-6">
                <Button
                  type={isCurrent ? 'primary' : 'default'}
                  block
                  size="large"
                  className="font-semibold"
                  onClick={() => openCheckout(pkg.id)}
                >
                  {isCurrent ? 'Gia hạn thêm gói này' : 'Đăng ký / Nâng cấp gói'}
                </Button>
              </div>
            </Card>
          );
        })}
      </div>

      {/* Reusable Online Checkout Modal (VietQR / VNPay / MoMo / Card) */}
      <OnlineCheckoutModal
        open={checkoutOpen}
        onClose={() => setCheckoutOpen(false)}
        preselectedPackageId={selectedPkgId}
      />
    </div>
  );
}
