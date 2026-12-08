import { useEffect, useMemo, useState } from 'react';
import { Alert, Button, Divider, Input, Modal, Radio, Steps, Tag } from 'antd';
import { notify } from '@/utils/notify';
import dayjs from 'dayjs';
import { CheckCircle2, CreditCard, QrCode, ShieldCheck, Smartphone, Sparkles } from 'lucide-react';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { formatDate, formatVND } from '@/utils/format';

const PAYMENT_METHODS = [
  {
    value: 'Chuyển khoản QR',
    label: 'Quét mã VietQR (Chuyển khoản 24/7)',
    desc: 'Tự động xác nhận trong vài giây, miễn phí giao dịch',
    icon: QrCode,
  },
  {
    value: 'VNPay',
    label: 'Cổng thanh toán VNPay',
    desc: 'Hỗ trợ ứng dụng Mobile Banking & thẻ nội địa ATM',
    icon: ShieldCheck,
  },
  {
    value: 'Ví MoMo',
    label: 'Ví điện tử MoMo',
    desc: 'Thanh toán một chạm qua ứng dụng MoMo',
    icon: Smartphone,
  },
  {
    value: 'Thẻ tín dụng',
    label: 'Thẻ quốc tế Visa / Mastercard',
    desc: 'Thanh toán trực tuyến bảo mật 3D-Secure',
    icon: CreditCard,
  },
];

/**
 * Component thanh toán online dùng chung cho:
 * - Member tự đăng ký / gia hạn gói trên /payment/transactions (FE1)
 * - Trang xem gói tập /member/packages (FE2 chỉ cần import và truyền preselectedPackageId)
 */
export default function OnlineCheckoutModal({
  open,
  onClose,
  preselectedPackageId = null,
  onSuccess,
  purchaseOnly = false,
}) {
  const { packages, users, createTransaction, getMemberMembership } = useData();
  const { user } = useAuth();

  const activePackages = useMemo(
    () => packages.filter((p) => p.status === 'Active'),
    [packages]
  );

  const currentMember = useMemo(
    () => users.find((u) => u.id === user?.id) || user,
    [users, user]
  );

  const membership = getMemberMembership(currentMember);
  const subscribedRecord = useMemo(() => {
    const activeOrHeld = (membership.records || []).find((r) =>
      ['Active', 'Suspended', 'Scheduled'].includes(r.status)
    );
    if (activeOrHeld) return activeOrHeld;
    if (membership.selected && ['Active', 'Suspended', 'Scheduled'].includes(membership.selected.status)) {
      return membership.selected;
    }
    return null;
  }, [membership.records, membership.selected]);
  const hasSubscribedPlan = Boolean(subscribedRecord);
  const subscribedPlanName =
    subscribedRecord?.planNameAtPurchase ||
    subscribedRecord?.planName ||
    currentMember?.membershipPackage ||
    'gói hiện tại';

  const [step, setStep] = useState(0);
  const [selectedPkgId, setSelectedPkgId] = useState(null);
  const [method, setMethod] = useState('Chuyển khoản QR');
  const [cardNumber, setCardNumber] = useState('');
  const [cardHolder, setCardHolder] = useState('');
  const [processing, setProcessing] = useState(false);

  useEffect(() => {
    if (open) {
      setStep(preselectedPackageId ? 1 : 0);
      setSelectedPkgId(preselectedPackageId || activePackages[0]?.id || null);
      setMethod('Chuyển khoản QR');
      setProcessing(false);
    }
  }, [open, preselectedPackageId, activePackages]);

  const selectedPkg = useMemo(
    () => activePackages.find((p) => p.id === selectedPkgId) || null,
    [activePackages, selectedPkgId]
  );

  const previewExpiry = useMemo(() => {
    if (!selectedPkg) return '—';
    const base =
      currentMember?.membershipExpiry && dayjs(currentMember.membershipExpiry).isAfter(dayjs())
        ? dayjs(currentMember.membershipExpiry)
        : dayjs();
    return base.add(selectedPkg.durationDays, 'day').format('DD/MM/YYYY');
  }, [selectedPkg, currentMember]);

  const handlePayNow = async () => {
    if (hasSubscribedPlan) {
      notify.error(
        `Bạn đang đăng ký gói "${subscribedPlanName}". Mỗi hội viên chỉ được sử dụng 1 gói hoạt động tại một thời điểm.`
      );
      return;
    }
    if (!selectedPkg) {
      notify.warning('Vui lòng chọn gói thành viên trước khi thanh toán.');
      return;
    }
    if (method === 'Thẻ tín dụng' && (!cardNumber.trim() || !cardHolder.trim())) {
      notify.warning('Vui lòng nhập số thẻ và tên chủ thẻ.');
      return;
    }

    setProcessing(true);
    try {
      const createdTx = await createTransaction(
        {
          memberId: currentMember.id,
          memberName: currentMember.fullName,
          packageId: selectedPkg.id,
          itemName: `Đăng ký / Gia hạn online: ${selectedPkg.name}`,
          amount: selectedPkg.price,
          method,
          status: 'Paid',
        },
        `${currentMember.fullName} (Online Checkout)`
      );

      if (createdTx && createdTx.ok === false) {
        notify.error(createdTx.message || 'Tạo đơn thanh toán thất bại.');
        return;
      }

      if (createdTx?.status === 'Pending') {
        notify.success(
          `Đã tạo đơn đăng ký gói "${selectedPkg.name}" (${createdTx.id}). Vui lòng hoàn tất thanh toán tại quầy để kích hoạt gói.`
        );
      } else {
        notify.success(
          purchaseOnly ? 'Đã hoàn tất giao dịch đăng ký gói.' : `Thanh toán thành công! Gói "${selectedPkg.name}" đã được kích hoạt đến ${previewExpiry}.`
        );
      }
      onClose?.();
      onSuccess?.(createdTx);
    } finally {
      setProcessing(false);
    }
  };

  return (
    <Modal
      open={open}
      onCancel={processing ? undefined : onClose}
      footer={null}
      width={680}
      title={
        <div className="flex items-center gap-2">
          <Sparkles className="h-5 w-5 text-emerald-500" />
          <span className="font-bold text-slate-900">{purchaseOnly ? 'Đăng ký gói tập' : 'Đăng ký / Gia hạn gói tập & Thanh toán Online'}</span>
        </div>
      }
    >
      <div className="mt-4">
        <Steps
          size="small"
          current={step}
          className="mb-6"
          items={[
            { title: '1. Chọn gói thành viên' },
            { title: '2. Thanh toán trực tuyến' },
          ]}
        />

        {/* BƯỚC 1: CHỌN GÓI */}
        {step === 0 && (
          <div className="space-y-4">
            {hasSubscribedPlan ? (
              <Alert
                type="warning"
                showIcon
                className="rounded-xl"
                message={`Bạn đang đăng ký gói "${subscribedPlanName}".`}
                description="Mỗi hội viên chỉ được đăng ký 1 gói hoạt động tại một thời điểm. Vui lòng liên hệ lễ tân nếu cần gia hạn."
              />
            ) : (
              <Alert
                type="info"
                showIcon
                className="rounded-xl"
                message={purchaseOnly ? 'Chọn gói tập muốn đăng ký.' : `Gói hiện tại của bạn: ${currentMember?.membershipPackage || 'Chưa có'} (Hạn: ${formatDate(currentMember?.membershipExpiry)})`}
                description={purchaseOnly ? undefined : "Khi gia hạn trực tuyến, thời hạn gói mới sẽ được cộng dồn tự động vào ngày hết hạn hiện tại."}
              />
            )}

            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
              {activePackages.map((pkg) => {
                const isSelected = pkg.id === selectedPkgId;
                const isCurrent =
                  hasSubscribedPlan &&
                  (subscribedRecord?.planId === pkg.id ||
                    subscribedRecord?.planName === pkg.name ||
                    subscribedRecord?.planNameAtPurchase === pkg.name);
                return (
                  <button
                    type="button"
                    key={pkg.id}
                    disabled={hasSubscribedPlan}
                    onClick={() => !hasSubscribedPlan && setSelectedPkgId(pkg.id)}
                    className={`rounded-2xl border-2 p-4 text-left transition ${
                      isCurrent
                        ? 'border-teal-600 bg-teal-50/70 shadow-sm cursor-default'
                        : hasSubscribedPlan
                          ? 'border-slate-200 bg-slate-50 opacity-60 cursor-not-allowed'
                          : isSelected
                            ? 'border-emerald-500 bg-emerald-50/50 shadow-sm'
                            : 'border-slate-200 bg-white hover:border-slate-300'
                    }`}
                  >
                    <div className="flex items-start justify-between gap-2">
                      <h4 className="font-bold text-slate-900">{pkg.name}</h4>
                      {isCurrent ? (
                        <Tag color="cyan" className="m-0 font-semibold">Đã đăng ký</Tag>
                      ) : isSelected && !hasSubscribedPlan ? (
                        <CheckCircle2 className="h-5 w-5 shrink-0 text-emerald-500" />
                      ) : null}
                    </div>
                    <p className="mt-1.5 text-xl font-extrabold text-emerald-600">{formatVND(pkg.price)}</p>
                    <Tag color="blue" className="mt-1.5 text-xs">
                      Thời hạn {pkg.durationDays} ngày ·{' '}
                      {pkg.maxClassesPerWeek >= 99 ? 'Không giới hạn lớp' : `${pkg.maxClassesPerWeek} lớp/tuần`}
                    </Tag>
                    <p className="mt-2 line-clamp-2 text-xs text-slate-500">{pkg.description}</p>
                  </button>
                );
              })}
            </div>

            <div className="flex justify-end gap-2 pt-2">
              <Button onClick={onClose}>Hủy</Button>
              <Button
                type="primary"
                size="large"
                disabled={!selectedPkg || hasSubscribedPlan}
                onClick={() => setStep(1)}
                className={
                  !selectedPkg || hasSubscribedPlan
                    ? ''
                    : '!border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] !font-bold !text-white hover:!from-[#115E59] hover:!to-[#0F766E]'
                }
              >
                Tiếp tục thanh toán
              </Button>
            </div>
          </div>
        )}

        {/* BƯỚC 2: THANH TOÁN ONLINE */}
        {step === 1 && selectedPkg && (
          <div className="space-y-5">
            {/* Tóm tắt đơn hàng */}
            <div className="rounded-2xl bg-slate-900 p-4 text-white">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div>
                  <p className="text-xs text-slate-400">Gói đã chọn</p>
                  <p className="text-base font-bold">{selectedPkg.name}</p>
                  <p className="mt-0.5 text-xs text-emerald-400">
                    {purchaseOnly ? 'Thời hạn do hệ thống xác nhận khi kích hoạt gói.' : <>Hạn sử dụng sau khi thanh toán: <strong>{previewExpiry}</strong></>}
                  </p>
                </div>
                <div className="text-right">
                  <p className="text-xs text-slate-400">Tổng thanh toán</p>
                  <p className="text-2xl font-extrabold text-emerald-400">{formatVND(selectedPkg.price)}</p>
                </div>
              </div>
            </div>

            {/* Chọn phương thức thanh toán */}
            <div>
              <p className="mb-2.5 text-sm font-semibold text-slate-800">Chọn phương thức thanh toán online:</p>
              <Radio.Group
                value={method}
                onChange={(e) => setMethod(e.target.value)}
                className="w-full space-y-2"
              >
                {PAYMENT_METHODS.map((pm) => {
                  const Icon = pm.icon;
                  const active = method === pm.value;
                  return (
                    <label
                      key={pm.value}
                      className={`flex cursor-pointer items-center justify-between rounded-xl border p-3 transition ${
                        active ? 'border-emerald-500 bg-emerald-50/40' : 'border-slate-200 hover:border-slate-300'
                      }`}
                    >
                      <div className="flex items-center gap-3">
                        <Radio value={pm.value} />
                        <Icon className="h-5 w-5 text-emerald-600" />
                        <div>
                          <p className="text-sm font-semibold text-slate-900">{pm.label}</p>
                          <p className="text-xs text-slate-500">{pm.desc}</p>
                        </div>
                      </div>
                    </label>
                  );
                })}
              </Radio.Group>
            </div>

            {/* Chi tiết theo phương thức */}
            {method === 'Thẻ tín dụng' ? (
              <div className="grid grid-cols-1 gap-3 rounded-xl border border-slate-200 bg-slate-50 p-4 sm:grid-cols-2">
                <div className="sm:col-span-2">
                  <label className="mb-1 block text-xs font-semibold text-slate-600">Số thẻ</label>
                  <Input
                    value={cardNumber}
                    onChange={(e) => setCardNumber(e.target.value)}
                    placeholder="4123 4567 8910 1112"
                    maxLength={19}
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-600">Tên chủ thẻ</label>
                  <Input
                    value={cardHolder}
                    onChange={(e) => setCardHolder(e.target.value)}
                    placeholder="LE THI THU HA"
                  />
                </div>
                <div className="grid grid-cols-2 gap-2">
                  <div>
                    <label className="mb-1 block text-xs font-semibold text-slate-600">Hết hạn</label>
                    <Input placeholder="12/28" maxLength={5} />
                  </div>
                  <div>
                    <label className="mb-1 block text-xs font-semibold text-slate-600">CVV</label>
                    <Input.Password placeholder="123" maxLength={4} />
                  </div>
                </div>
              </div>
            ) : (
              <div className="flex flex-col items-center gap-4 rounded-xl border border-dashed border-emerald-300 bg-emerald-50/30 p-4 sm:flex-row">
                {/* Khối QR minh họa sắc nét */}
                <div className="flex h-28 w-28 shrink-0 flex-col items-center justify-center rounded-xl border border-slate-200 bg-white p-2 shadow-sm">
                  <QrCode className="h-16 w-16 text-slate-900" />
                  <span className="mt-1 text-[10px] font-bold text-emerald-600">{method}</span>
                </div>
                <div className="space-y-1 text-xs text-slate-700">
                  <p className="text-sm font-bold text-slate-900">Quét mã để thanh toán tức thì</p>
                  <p>Đơn vị thụ hưởng: <strong>SPORTHUB SPORTS CENTER</strong></p>
                  <p>Số tài khoản: <strong>1029 8888 9999</strong> (Vietcombank)</p>
                  <p>Số tiền: <strong className="text-emerald-600">{formatVND(selectedPkg.price)}</strong></p>
                  <p>Nội dung: <strong>SPORTHUB HV{currentMember?.id} PKG{selectedPkg.id}</strong></p>
                </div>
              </div>
            )}

            <Divider className="my-2" />

            <div className="flex items-center justify-between">
              <Button onClick={() => setStep(0)} disabled={processing}>
                Quay lại chọn gói
              </Button>
              <Button
                type="primary"
                size="large"
                loading={processing}
                disabled={hasSubscribedPlan}
                onClick={handlePayNow}
                className="!border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] px-6 !font-bold !text-white hover:!from-[#115E59] hover:!to-[#0F766E]"
              >
                {processing ? 'Đang xác nhận giao dịch...' : `Thanh toán ${formatVND(selectedPkg.price)}`}
              </Button>
            </div>
          </div>
        )}
      </div>
    </Modal>
  );
}
