import { useEffect, useMemo, useRef, useState } from 'react';
import { Alert, Button, Divider, Input, Modal, Radio, Steps, Tag } from 'antd';
import { notify } from '@/utils/notify';
import dayjs from 'dayjs';
import { CheckCircle2, CreditCard, Landmark, QrCode, RefreshCw, Sparkles } from 'lucide-react';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import { formatDate, formatVND } from '@/utils/format';

const PAYMENT_METHODS = [
  {
    value: 'Quét mã VietQR',
    label: 'Quét mã VietQR',
    desc: 'Chuyển khoản ngân hàng 24/7, xác nhận nhanh, miễn phí giao dịch',
    icon: QrCode,
  },
  {
    value: 'Thẻ quốc tế / Visa',
    label: 'Thẻ quốc tế (Visa / Mastercard)',
    desc: 'Thanh toán trực tuyến qua thẻ Visa, Mastercard, JCB bảo mật 3D-Secure',
    icon: CreditCard,
  },
  {
    value: 'Thẻ nội địa',
    label: 'Thẻ nội địa (ATM / Napas)',
    desc: 'Thanh toán bằng thẻ ATM nội địa có đăng ký Internet Banking',
    icon: Landmark,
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
  mode = 'register',
}) {
  const { packages, users, createTransaction, createSupportTicket, getMemberMembership } = useData();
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

  const subscribedPkg = useMemo(() => {
    if (!subscribedRecord) return null;
    return (
      activePackages.find(
        (pkg) =>
          subscribedRecord.planId === pkg.id ||
          (subscribedRecord.planName && subscribedRecord.planName === pkg.name) ||
          (subscribedRecord.planNameAtPurchase && subscribedRecord.planNameAtPurchase === pkg.name)
      ) || null
    );
  }, [activePackages, subscribedRecord]);

  const isRenew = mode === 'renew' || (!purchaseOnly && hasSubscribedPlan);
  const blockDuplicateRegister = !isRenew && hasSubscribedPlan;

  const [step, setStep] = useState(0);
  const [selectedPkgId, setSelectedPkgId] = useState(null);
  const [method, setMethod] = useState('Quét mã VietQR');
  const [cardNumber, setCardNumber] = useState('');
  const [cardHolder, setCardHolder] = useState('');
  const [cardExpiry, setCardExpiry] = useState('');
  const [cardCvv, setCardCvv] = useState('');
  const [bankName, setBankName] = useState('');
  const [processing, setProcessing] = useState(false);
  const [bankPayment, setBankPayment] = useState(null);
  const [bankLoading, setBankLoading] = useState(false);
  const bankCreateAttemptedRef = useRef(false);
  const prevOpenRef = useRef(false);

  useEffect(() => {
    if (open && !prevOpenRef.current) {
      const initialPkgId = isRenew
        ? preselectedPackageId || subscribedPkg?.id || activePackages[0]?.id || null
        : preselectedPackageId || activePackages[0]?.id || null;
      setStep(initialPkgId && (preselectedPackageId || isRenew) ? 1 : 0);
      setSelectedPkgId(initialPkgId);
      setMethod('Quét mã VietQR');
      setCardNumber('');
      setCardHolder('');
      setCardExpiry('');
      setCardCvv('');
      setBankName('');
      setProcessing(false);
      setBankPayment(null);
      setBankLoading(false);
      bankCreateAttemptedRef.current = false;
    }
    prevOpenRef.current = open;
  }, [open, preselectedPackageId, activePackages, isRenew, subscribedPkg]);

  useEffect(() => {
    setBankPayment(null);
    bankCreateAttemptedRef.current = false;
  }, [selectedPkgId, method]);

  const selectedPkg = useMemo(
    () => activePackages.find((p) => p.id === selectedPkgId) || null,
    [activePackages, selectedPkgId]
  );

  // Refs để effect không phụ thuộc vào biến khai báo sau (tránh TDZ khi build production)
  const selectedPkgRef = useRef(selectedPkg);
  const currentMemberRef = useRef(currentMember);
  const createTransactionRef = useRef(createTransaction);
  const isRenewRef = useRef(isRenew);
  selectedPkgRef.current = selectedPkg;
  currentMemberRef.current = currentMember;
  createTransactionRef.current = createTransaction;
  isRenewRef.current = isRenew;

  // Tạo đơn thanh toán BankTransfer (SePay) ngay khi hiển thị mã QR để có đúng
  // thông tin thụ hưởng + mã tham chiếu do backend sinh ra.
  useEffect(() => {
    if (!open || step !== 2 || method !== 'Quét mã VietQR') return;
    const sp = selectedPkgRef.current;
    const cm = currentMemberRef.current;
    const renew = isRenewRef.current;
    if (ENV.USE_MOCK || renew || !sp || bankPayment || bankLoading) return;
    if (bankCreateAttemptedRef.current) return;
    bankCreateAttemptedRef.current = true;
    let cancelled = false;
    setBankLoading(true);
    (async () => {
      try {
        const created = await createTransactionRef.current(
          {
            memberId: cm?.id,
            memberName: cm?.fullName,
            packageId: sp.id,
            itemName: `Đăng ký gói online: ${sp.name}`,
            amount: sp.price,
            method: 'Quét mã VietQR',
            status: 'Pending',
          },
          `${cm?.fullName} (Online Checkout)`
        );
        if (cancelled) return;
        if (created && created.ok === false) {
          notify.error(created.message || 'Tạo đơn thanh toán thất bại.');
          bankCreateAttemptedRef.current = false;
          return;
        }
        setBankPayment(created);
      } catch (err) {
        if (!cancelled) {
          notify.error(err?.message || 'Tạo đơn thanh toán thất bại.');
          bankCreateAttemptedRef.current = false;
        }
      } finally {
        if (!cancelled) setBankLoading(false);
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [open, step, method, bankPayment, bankLoading]);

  const currentExpiryRaw = subscribedRecord?.endAt || currentMember?.membershipExpiry || null;

  const previewExpiry = useMemo(() => {
    if (!selectedPkg) return '—';
    const base =
      currentExpiryRaw && dayjs(currentExpiryRaw).isAfter(dayjs())
        ? dayjs(currentExpiryRaw)
        : dayjs();
    return base.add(selectedPkg.durationDays, 'day').format('DD/MM/YYYY');
  }, [selectedPkg, currentExpiryRaw]);

  const handlePayNow = async () => {
    if (blockDuplicateRegister) {
      notify.error(
        `Bạn đang đăng ký gói "${subscribedPlanName}". Mỗi hội viên chỉ được sử dụng 1 gói hoạt động tại một thời điểm.`
      );
      return;
    }
    if (!selectedPkg) {
      notify.warning('Vui lòng chọn gói thành viên trước khi thanh toán.');
      return;
    }
    if (
      (method === 'Thẻ quốc tế / Visa' || method === 'Thẻ nội địa') &&
      (!cardNumber.trim() || !cardHolder.trim())
    ) {
      notify.warning('Vui lòng nhập đầy đủ số thẻ và tên chủ thẻ.');
      return;
    }

    setProcessing(true);
    try {
      // BankTransfer đã được tạo khi hiển thị mã QR -> không tạo lại, chỉ xác nhận chờ webhook.
      if (method === 'Quét mã VietQR' && !ENV.USE_MOCK && !isRenew && bankPayment) {
        notify.success(
          `Đã ghi nhận đơn ${bankPayment.id}. Hệ thống sẽ kích hoạt gói khi nhận được tiền chuyển khoản.`
        );
        onClose?.();
        onSuccess?.(bankPayment);
        return;
      }
      // Luồng gia hạn gói cho Member:
      // - Chế độ live API: BE hiện chỉ cấp quyền POST /memberships/{id}/renew cho Staff (Receptionist/Manager)
      //   và chặn POST /orders khi đang có gói Active, nên gửi yêu cầu gia hạn chính thức qua /support-requests để Lễ tân duyệt & kích hoạt ngay.
      if (isRenew && !ENV.USE_MOCK) {
        const res = await createSupportTicket(
          {
            memberId: currentMember?.memberId || currentMember?.id,
            memberName: currentMember?.fullName,
            category: 'Membership',
            title: `Yêu cầu gia hạn gói: ${selectedPkg.name}`,
            description: `Hội viên ${currentMember?.fullName || ''} yêu cầu gia hạn gói "${selectedPkg.name}" (+${selectedPkg.durationDays} ngày, phí ${formatVND(selectedPkg.price)}) bằng phương thức "${method}". Hạn hiện tại: ${formatDate(currentExpiryRaw)} -> dự kiến sau gia hạn: ${previewExpiry}.`,
            relatedType: subscribedRecord?.membershipId ? 'Membership' : undefined,
            relatedId: subscribedRecord?.membershipId || undefined,
          },
          currentMember?.fullName
        );
        if (!res?.ok) {
          notify.error(res?.message || 'Gửi yêu cầu gia hạn gói thất bại.');
          return;
        }
        notify.success(
          `Đã gửi yêu cầu gia hạn gói "${selectedPkg.name}" (${method}). Lễ tân sẽ xác nhận thanh toán và cộng thêm ${selectedPkg.durationDays} ngày (dự kiến đến ${previewExpiry}).`
        );
        onClose?.();
        onSuccess?.(res.data);
        return;
      }

      const createdTx = await createTransaction(
        {
          memberId: currentMember.id,
          memberName: currentMember.fullName,
          packageId: selectedPkg.id,
          itemName: isRenew
            ? `Gia hạn gói online: ${selectedPkg.name}`
            : `Đăng ký gói online: ${selectedPkg.name}`,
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
          `Đã tạo đơn đăng ký gói "${selectedPkg.name}" (${createdTx.id}) với phương thức ${method}. Vui lòng hoàn tất thanh toán để kích hoạt gói.`
        );
      } else {
        notify.success(
          isRenew
            ? `Gia hạn thành công! Gói "${selectedPkg.name}" được gia hạn đến ${previewExpiry}.`
            : purchaseOnly
              ? 'Đã hoàn tất giao dịch đăng ký gói.'
              : `Thanh toán thành công! Gói "${selectedPkg.name}" đã được kích hoạt đến ${previewExpiry}.`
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
          {isRenew ? (
            <RefreshCw className="h-5 w-5 text-amber-500" />
          ) : (
            <Sparkles className="h-5 w-5 text-emerald-500" />
          )}
          <span className="font-bold text-slate-900">
            {isRenew
              ? 'Gia hạn gói thành viên'
              : purchaseOnly
                ? 'Đăng ký gói tập'
                : 'Đăng ký / Gia hạn gói tập & Thanh toán Online'}
          </span>
        </div>
      }
    >
      <div className="mt-4">
        <Steps
          size="small"
          current={step}
          className="mb-6"
          items={[
            { title: isRenew ? '1. Xác nhận gói' : '1. Chọn gói' },
            { title: '2. Chọn phương thức' },
            { title: '3. Thanh toán' },
          ]}
        />

        {/* BƯỚC 1: CHỌN GÓI */}
        {step === 0 && (
          <div className="space-y-4">
            {blockDuplicateRegister ? (
              <Alert
                type="warning"
                showIcon
                className="rounded-xl"
                message={`Bạn đang đăng ký gói "${subscribedPlanName}".`}
                description="Mỗi hội viên chỉ được đăng ký 1 gói hoạt động tại một thời điểm."
              />
            ) : (
              <Alert
                type="info"
                showIcon
                className="rounded-xl"
                message={
                  isRenew
                    ? `Gia hạn gói hiện tại: ${subscribedPlanName} (Hạn hiện tại: ${formatDate(currentExpiryRaw)})`
                    : purchaseOnly
                      ? 'Chọn gói tập muốn đăng ký.'
                      : `Gói hiện tại của bạn: ${currentMember?.membershipPackage || 'Chưa có'} (Hạn: ${formatDate(currentExpiryRaw)})`
                }
                description={
                  isRenew
                    ? 'Thời hạn gia hạn sẽ được cộng dồn trực tiếp vào ngày hết hạn hiện tại của bạn.'
                    : undefined
                }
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
                const disabledCard = blockDuplicateRegister || (isRenew && subscribedPkg && !isCurrent);
                return (
                  <button
                    type="button"
                    key={pkg.id}
                    disabled={disabledCard}
                    onClick={() => !disabledCard && setSelectedPkgId(pkg.id)}
                    className={`rounded-2xl border-2 p-4 text-left transition ${
                      isCurrent
                        ? 'border-emerald-600 bg-emerald-50/70 shadow-sm'
                        : disabledCard
                          ? 'border-slate-200 bg-slate-50 opacity-55 cursor-not-allowed'
                          : isSelected
                            ? 'border-emerald-500 bg-emerald-50/50 shadow-sm'
                            : 'border-slate-200 bg-white hover:border-slate-300'
                    }`}
                  >
                    <div className="flex items-start justify-between gap-2">
                      <h4 className="font-bold text-slate-900">{pkg.name}</h4>
                      {isCurrent ? (
                        <Tag color="green" className="m-0 font-semibold">Đã đăng ký</Tag>
                      ) : isSelected && !disabledCard ? (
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
                disabled={!selectedPkg || blockDuplicateRegister}
                onClick={() => setStep(1)}
                className={
                  !selectedPkg || blockDuplicateRegister
                    ? ''
                    : '!border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] !font-bold !text-white hover:!from-[#115E59] hover:!to-[#0F766E]'
                }
              >
                Tiếp tục thanh toán
              </Button>
            </div>
          </div>
        )}

        {/* BƯỚC 2: CHỌN PHƯƠNG THỨC THANH TOÁN (CHƯA HIỆN FORM THẺ / QR) */}
        {step === 1 && selectedPkg && (
          <div className="space-y-5">
            {/* Tóm tắt đơn hàng */}
            <div className="rounded-2xl bg-slate-900 p-4 text-white">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div>
                  <p className="text-xs text-slate-400">
                    {isRenew ? 'Gói cần gia hạn' : 'Gói đã chọn'}
                  </p>
                  <p className="text-base font-bold">{selectedPkg.name}</p>
                  <p className="mt-0.5 text-xs text-emerald-400">
                    {isRenew ? (
                      <>
                        Hạn hiện tại: <strong>{formatDate(currentExpiryRaw)}</strong> · Dự kiến sau gia hạn (+{selectedPkg.durationDays} ngày):{' '}
                        <strong>{previewExpiry}</strong>
                      </>
                    ) : purchaseOnly ? (
                      'Thời hạn do hệ thống xác nhận khi kích hoạt gói.'
                    ) : (
                      <>
                        Hạn sử dụng sau khi thanh toán: <strong>{previewExpiry}</strong>
                      </>
                    )}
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
              <p className="mb-2.5 text-sm font-semibold text-slate-800">
                Chọn phương thức thanh toán:
              </p>
              <Radio.Group
                value={method}
                onChange={(e) => setMethod(e.target.value)}
                className="w-full space-y-2.5"
              >
                {PAYMENT_METHODS.filter((pm) => ENV.USE_MOCK || pm.value === 'Quét mã VietQR').map((pm) => {
                  const Icon = pm.icon;
                  const active = method === pm.value;
                  return (
                    <label
                      key={pm.value}
                      className={`flex cursor-pointer items-center justify-between rounded-xl border-2 p-3.5 transition ${
                        active
                          ? 'border-emerald-500 bg-emerald-50/50 shadow-sm'
                          : 'border-slate-200 hover:border-slate-300'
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
                      {active && <CheckCircle2 className="h-4 w-4 shrink-0 text-emerald-600" />}
                    </label>
                  );
                })}
              </Radio.Group>
            </div>

            <Divider className="my-2" />

            <div className="flex items-center justify-between">
              <Button onClick={() => setStep(0)} disabled={processing}>
                {isRenew ? 'Xem lại gói' : 'Quay lại chọn gói'}
              </Button>
              <Button
                type="primary"
                size="large"
                disabled={blockDuplicateRegister || !method}
                onClick={() => setStep(2)}
                className={
                  isRenew
                    ? '!border-0 !bg-gradient-to-r !from-[#D97706] !to-[#F59E0B] px-6 !font-bold !text-white hover:!from-[#B45309] hover:!to-[#D97706]'
                    : '!border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] px-6 !font-bold !text-white hover:!from-[#115E59] hover:!to-[#0F766E]'
                }
              >
                Xác nhận phương thức
              </Button>
            </div>
          </div>
        )}

        {/* BƯỚC 3: HIỂN THỊ MÃ VIETQR HOẶC FORM ĐIỀN THÔNG TIN THẺ SAU KHI XÁC NHẬN PHƯƠNG THỨC */}
        {step === 2 && selectedPkg && (
          <div className="space-y-5">
            {/* Thanh tóm tắt phương thức đã chọn */}
            <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-slate-900 p-4 text-white">
              <div>
                <div className="flex items-center gap-2">
                  <Tag color="cyan" className="m-0 font-semibold">
                    {method}
                  </Tag>
                  <span className="text-xs text-slate-300">{selectedPkg.name}</span>
                </div>
                <p className="mt-1.5 text-xs text-emerald-400">
                  {isRenew ? (
                    <>
                      Gia hạn +{selectedPkg.durationDays} ngày · Dự kiến đến <strong>{previewExpiry}</strong>
                    </>
                  ) : (
                    'Hoàn tất thông tin bên dưới để xác nhận thanh toán.'
                  )}
                </p>
              </div>
              <div className="text-right">
                <p className="text-xs text-slate-400">Số tiền thanh toán</p>
                <p className="text-2xl font-extrabold text-emerald-400">{formatVND(selectedPkg.price)}</p>
              </div>
            </div>

            {/* Chi tiết theo phương thức đã xác nhận */}
            {method === 'Thẻ quốc tế / Visa' ? (
              <div className="grid grid-cols-1 gap-3.5 rounded-2xl border border-slate-200 bg-slate-50 p-5 sm:grid-cols-2">
                <div className="sm:col-span-2 flex items-center gap-2 border-b border-slate-200 pb-2.5">
                  <CreditCard className="h-5 w-5 text-emerald-600" />
                  <span className="text-sm font-bold text-slate-900">
                    Thông tin Thẻ quốc tế (Visa / Mastercard)
                  </span>
                </div>
                <div className="sm:col-span-2">
                  <label className="mb-1 block text-xs font-semibold text-slate-600">
                    Số thẻ Visa / Mastercard <span className="text-red-500">*</span>
                  </label>
                  <Input
                    size="large"
                    value={cardNumber}
                    onChange={(e) => setCardNumber(e.target.value)}
                    placeholder="4123 4567 8910 1112"
                    maxLength={19}
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-600">
                    Tên chủ thẻ (in trên thẻ) <span className="text-red-500">*</span>
                  </label>
                  <Input
                    size="large"
                    value={cardHolder}
                    onChange={(e) => setCardHolder(e.target.value)}
                    placeholder="NGUYEN VAN A"
                  />
                </div>
                <div className="grid grid-cols-2 gap-2">
                  <div>
                    <label className="mb-1 block text-xs font-semibold text-slate-600">Hết hạn</label>
                    <Input
                      size="large"
                      value={cardExpiry}
                      onChange={(e) => setCardExpiry(e.target.value)}
                      placeholder="12/28"
                      maxLength={5}
                    />
                  </div>
                  <div>
                    <label className="mb-1 block text-xs font-semibold text-slate-600">CVV</label>
                    <Input.Password
                      size="large"
                      value={cardCvv}
                      onChange={(e) => setCardCvv(e.target.value)}
                      placeholder="123"
                      maxLength={4}
                    />
                  </div>
                </div>
              </div>
            ) : method === 'Thẻ nội địa' ? (
              <div className="grid grid-cols-1 gap-3.5 rounded-2xl border border-slate-200 bg-slate-50 p-5 sm:grid-cols-2">
                <div className="sm:col-span-2 flex items-center gap-2 border-b border-slate-200 pb-2.5">
                  <Landmark className="h-5 w-5 text-emerald-600" />
                  <span className="text-sm font-bold text-slate-900">
                    Thông tin Thẻ nội địa (ATM / Napas)
                  </span>
                </div>
                <div className="sm:col-span-2">
                  <label className="mb-1 block text-xs font-semibold text-slate-600">
                    Số thẻ ATM nội địa (Napas) <span className="text-red-500">*</span>
                  </label>
                  <Input
                    size="large"
                    value={cardNumber}
                    onChange={(e) => setCardNumber(e.target.value)}
                    placeholder="9704 1234 5678 9012"
                    maxLength={19}
                  />
                </div>
                <div>
                  <label className="mb-1 block text-xs font-semibold text-slate-600">
                    Tên chủ thẻ <span className="text-red-500">*</span>
                  </label>
                  <Input
                    size="large"
                    value={cardHolder}
                    onChange={(e) => setCardHolder(e.target.value)}
                    placeholder="NGUYEN VAN A"
                  />
                </div>
                <div className="grid grid-cols-2 gap-2">
                  <div>
                    <label className="mb-1 block text-xs font-semibold text-slate-600">Ngân hàng</label>
                    <Input
                      size="large"
                      value={bankName}
                      onChange={(e) => setBankName(e.target.value)}
                      placeholder="Vietcombank"
                    />
                  </div>
                  <div>
                    <label className="mb-1 block text-xs font-semibold text-slate-600">Ngày phát hành</label>
                    <Input
                      size="large"
                      value={cardExpiry}
                      onChange={(e) => setCardExpiry(e.target.value)}
                      placeholder="05/24"
                      maxLength={5}
                    />
                  </div>
                </div>
              </div>
            ) : (
              <div className="flex flex-col items-center gap-5 rounded-2xl border-2 border-dashed border-emerald-400 bg-emerald-50/40 p-5 sm:flex-row">
                {bankLoading ? (
                  <div className="flex h-36 w-36 shrink-0 items-center justify-center rounded-2xl border border-slate-200 bg-white p-3 shadow-sm text-xs text-slate-500">
                    Đang tạo mã...
                  </div>
                ) : (
                  <div className="flex h-36 w-36 shrink-0 flex-col items-center justify-center rounded-2xl border border-slate-200 bg-white p-3 shadow-sm">
                    {(() => {
                      const instr = !ENV.USE_MOCK ? bankPayment?.raw?.paymentInstructions : null;
                      const qrUrl = instr?.qrUrl;
                      return qrUrl ? (
                        <img src={qrUrl} alt="VietQR" className="h-24 w-24" />
                      ) : (
                        <QrCode className="h-24 w-24 text-slate-900" />
                      );
                    })()}
                    <span className="mt-1 text-xs font-extrabold text-emerald-600">VietQR 24/7</span>
                  </div>
                )}
                <div className="space-y-1.5 text-sm text-slate-700">
                  <p className="text-base font-bold text-slate-900">Quét mã VietQR để chuyển khoản</p>
                  {(() => {
                    const instr = !ENV.USE_MOCK ? bankPayment?.raw?.paymentInstructions : null;
                    const bankCode = instr?.bankCode || 'MB';
                    const accountNumber = instr?.accountNumber || '0967145402';
                    const accountHolder = instr?.accountHolder || 'SportHub Pay';
                    const amount = instr?.amount ?? selectedPkg.price;
                    const transferContent =
                      instr?.transferContent ||
                      `${isRenew ? 'GIAHAN' : 'DANGKY'} ${currentMember?.id} ${selectedPkg.name}`;
                    return (
                      <>
                        <p>Ngân hàng: <strong>{bankCode}</strong></p>
                        <p>Số tài khoản: <strong>{accountNumber}</strong></p>
                        <p>Chủ tài khoản: <strong>{accountHolder}</strong></p>
                        <p>Số tiền: <strong className="text-emerald-600">{formatVND(amount)}</strong></p>
                        <p>
                          Nội dung chuyển khoản:{' '}
                          <strong className="rounded bg-white px-1.5 py-0.5 font-mono text-xs text-slate-900">
                            {transferContent}
                          </strong>
                        </p>
                      </>
                    );
                  })()}
                </div>
              </div>
            )}

            <Divider className="my-2" />

            <div className="flex items-center justify-between">
              <Button onClick={() => setStep(1)} disabled={processing}>
                Đổi phương thức
              </Button>
              <Button
                type="primary"
                size="large"
                loading={processing}
                disabled={blockDuplicateRegister}
                onClick={handlePayNow}
                className={
                  isRenew
                    ? '!border-0 !bg-gradient-to-r !from-[#D97706] !to-[#F59E0B] px-6 !font-bold !text-white hover:!from-[#B45309] hover:!to-[#D97706]'
                    : '!border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] px-6 !font-bold !text-white hover:!from-[#115E59] hover:!to-[#0F766E]'
                }
              >
                {processing
                  ? 'Đang xử lý...'
                  : method === 'Quét mã VietQR'
                    ? isRenew
                      ? `Tôi đã chuyển khoản — Gia hạn (${formatVND(selectedPkg.price)})`
                      : `Tôi đã chuyển khoản (${formatVND(selectedPkg.price)})`
                    : isRenew
                      ? `Xác nhận gia hạn (${formatVND(selectedPkg.price)})`
                      : `Thanh toán ${formatVND(selectedPkg.price)}`}
              </Button>
            </div>
          </div>
        )}
      </div>
    </Modal>
  );
}
