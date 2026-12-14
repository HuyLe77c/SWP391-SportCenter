import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Alert, Button, Divider, Input, Modal, Radio, Spin, Steps, Tag } from 'antd';
import { notify } from '@/utils/notify';
import dayjs from 'dayjs';
import { CheckCircle2, Clock, CreditCard, Landmark, QrCode, RefreshCw, Sparkles } from 'lucide-react';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { paymentsApi } from '@/api/paymentsApi';
import { mapPaymentDto } from '@/api/mappers';
import { ENV } from '@/config/env';
import UpgradeNotice from './UpgradeNotice';
import { canUpgrade, membershipBlockReason, matchesPlan, planName } from '@/utils/membership';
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
  const {
    packages,
    users,
    createTransaction,
    startOnlineMembershipPayment,
    refreshFromApi,
    getMemberMembership,
  } = useData();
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
  const subscribedRecord = membership.selected;
  const hasSubscribedPlan = Boolean(subscribedRecord);
  const subscribedPlanName = planName(subscribedRecord);
  const subscribedPkg = activePackages.find((pkg) => matchesPlan(subscribedRecord, pkg));
  const isRenew = hasSubscribedPlan && (mode === 'renew' || !purchaseOnly);
  const blockedReason = membershipBlockReason(membership) ||
    (!isRenew && hasSubscribedPlan ? 'Bạn đã có gói thành viên. Vui lòng quản lý gói tại trang Gói thành viên.' : '');
  const blockDuplicateRegister = Boolean(blockedReason);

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
  const [bankError, setBankError] = useState('');
  const [bankRetryKey, setBankRetryKey] = useState(0);
  const [remainingSeconds, setRemainingSeconds] = useState(null);
  const [qrLoadError, setQrLoadError] = useState(false);
  const bankCreateAttemptedRef = useRef(false);
  const prevOpenRef = useRef(false);
  const confirmedUpgrade = useRef(null);
  const onCloseRef = useRef(onClose);
  const onSuccessRef = useRef(onSuccess);
  onCloseRef.current = onClose;
  onSuccessRef.current = onSuccess;

  useEffect(() => {
    if (open && !prevOpenRef.current) {
      const initialPkgId = isRenew
        ? preselectedPackageId || subscribedPkg?.id || null
        : preselectedPackageId || activePackages[0]?.id || null;
      setStep(initialPkgId && preselectedPackageId ? 1 : 0);
      confirmedUpgrade.current = null;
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
      setBankError('');
      setRemainingSeconds(null);
      setQrLoadError(false);
      bankCreateAttemptedRef.current = false;
    }
    prevOpenRef.current = open;
  }, [open, isRenew, preselectedPackageId, subscribedPkg?.id, activePackages]);

  useEffect(() => {
    setBankPayment(null);
    setBankError('');
    setRemainingSeconds(null);
    setQrLoadError(false);
    bankCreateAttemptedRef.current = false;
  }, [selectedPkgId, method]);

  const selectedPkg = useMemo(
    () => activePackages.find((p) => p.id === selectedPkgId) || null,
    [activePackages, selectedPkgId]
  );

  const upgrading = isRenew && canUpgrade(subscribedRecord, selectedPkg);
  const invalidChoice = isRenew && !matchesPlan(subscribedRecord, selectedPkg) && !upgrading;

  // Refs để effect không phụ thuộc vào biến khai báo sau (tránh TDZ khi build production)
  const selectedPkgRef = useRef(selectedPkg);
  const startOnlineRef = useRef(startOnlineMembershipPayment);
  const isRenewRef = useRef(isRenew);
  const currentRecordRef = useRef(subscribedRecord);
  selectedPkgRef.current = selectedPkg;
  startOnlineRef.current = startOnlineMembershipPayment;
  isRenewRef.current = isRenew;
  currentRecordRef.current = subscribedRecord;

  const handleRetryCreateQr = useCallback(() => {
    setBankPayment(null);
    setBankError('');
    setRemainingSeconds(null);
    setQrLoadError(false);
    bankCreateAttemptedRef.current = false;
    setBankRetryKey((k) => k + 1);
  }, []);

  // Tạo đơn thanh toán BankTransfer (SePay) qua POST /memberships/purchase hoặc POST /memberships/{id}/renew-online
  // ngay khi hiển thị bước QR để nhận đúng thông tin thụ hưởng + mã tham chiếu + expiresAt từ backend.
  useEffect(() => {
    if (blockDuplicateRegister || !open || step !== 2 || method !== 'Quét mã VietQR') return undefined;
    const sp = selectedPkgRef.current;
    const renew = isRenewRef.current;
    const targetMembershipId = currentRecordRef.current?.membershipId || null;
    if (ENV.USE_MOCK || !sp || bankPayment || bankLoading) return undefined;
    if (renew && (!targetMembershipId || (confirmedUpgrade.current &&
        (targetMembershipId !== confirmedUpgrade.current.membershipId || sp.id !== confirmedUpgrade.current.planId)))) {
      setBankError('Gói hiện tại đã thay đổi. Vui lòng mở lại cửa sổ thanh toán.');
      return undefined;
    }
    if (bankCreateAttemptedRef.current) return undefined;
    bankCreateAttemptedRef.current = true;
    let cancelled = false;
    setBankLoading(true);
    setBankError('');
    (async () => {
      try {
        const created = await startOnlineRef.current({
          planId: sp.id,
          membershipId: renew ? targetMembershipId : null,
          upgradePrice: confirmedUpgrade.current?.price,
          isRenew: renew && Boolean(targetMembershipId),
          paymentMethod: 'BankTransfer',
        });
        if (cancelled) return;
        if (!created || created.ok === false) {
          const msg = created?.message || 'Không thể khởi tạo mã VietQR (SePay). Vui lòng thử lại.';
          setBankError(msg);
          notify.error(msg);
          return;
        }
        setBankPayment(created);
      } catch (err) {
        if (!cancelled) {
          const msg = err?.message || 'Không thể khởi tạo mã VietQR (SePay). Vui lòng thử lại.';
          setBankError(msg);
          notify.error(msg);
        }
      } finally {
        if (!cancelled) {
          setBankLoading(false);
        }
      }
    })();
    return () => {
      cancelled = true;
      bankCreateAttemptedRef.current = false;
      setBankLoading(false);
    };
  }, [open, step, method, bankPayment, bankRetryKey, blockDuplicateRegister]);

  const bankExpiresAt = bankPayment?.raw?.expiresAt || null;

  // Đếm ngược thời hạn hiệu lực của mã VietQR theo expiresAt do BE trả về
  useEffect(() => {
    if (!open || step !== 2 || ENV.USE_MOCK || !bankExpiresAt) {
      setRemainingSeconds(null);
      return undefined;
    }
    const updateCountdown = () => {
      const diff = Math.max(0, Math.floor(dayjs(bankExpiresAt).diff(dayjs(), 'second')));
      setRemainingSeconds(diff);
    };
    updateCountdown();
    const timer = setInterval(updateCountdown, 1000);
    return () => clearInterval(timer);
  }, [open, step, bankExpiresAt]);

  // Polling GET /payments/{id} mỗi 5s khi đang chờ webhook SePay xác nhận thanh toán
  useEffect(() => {
    if (
      !open ||
      step !== 2 ||
      method !== 'Quét mã VietQR' ||
      ENV.USE_MOCK ||
      !bankPayment?.paymentId ||
      bankPayment.status === 'Paid'
    ) {
      return undefined;
    }
    let cancelled = false;
    let inFlight = false;
    const poll = async () => {
      if (inFlight || cancelled) return;
      inFlight = true;
      try {
        const latest = await paymentsApi.getPaymentById(bankPayment.paymentId);
        if (cancelled || !latest) return;
        if (latest.status === 'Succeeded') {
          const mapped = mapPaymentDto(latest);
          await refreshFromApi();
          if (cancelled) return;
          notify.success(
            confirmedUpgrade.current ? 'Thanh toán thành công. Gói mới đã có hiệu lực.' : isRenewRef.current
              ? `Thanh toán thành công! Gói "${selectedPkgRef.current?.name || ''}" đã được gia hạn.`
              : `Thanh toán thành công! Gói "${selectedPkgRef.current?.name || ''}" đã được kích hoạt.`
          );
          onCloseRef.current?.();
          onSuccessRef.current?.(mapped);
        } else if (['Expired', 'Failed', 'Cancelled'].includes(latest.status)) {
          setBankError(
            latest.status === 'Expired'
              ? 'Mã thanh toán VietQR đã hết hạn. Vui lòng tạo lại mã mới để tiếp tục.'
              : 'Giao dịch đã bị hủy hoặc thất bại. Vui lòng tạo lại giao dịch mới.'
          );
          setBankPayment(null);
        }
      } catch {
        // Bỏ qua lỗi mạng tạm thời trong lúc polling nền
      } finally {
        inFlight = false;
      }
    };
    const interval = setInterval(poll, 5000);
    return () => {
      cancelled = true;
      clearInterval(interval);
    };
  }, [open, step, method, bankPayment?.paymentId, bankPayment?.status, refreshFromApi]);

  const currentExpiryRaw = subscribedRecord?.endAt || currentMember?.membershipExpiry || null;

  const previewExpiry = useMemo(() => {
    if (!selectedPkg) return '—';
    const base =
      !upgrading && currentExpiryRaw && dayjs(currentExpiryRaw).isAfter(dayjs())
        ? dayjs(currentExpiryRaw)
        : dayjs();
    return base.add(selectedPkg.durationDays, 'day').format('DD/MM/YYYY');
  }, [selectedPkg, currentExpiryRaw, upgrading]);

  const isQrExpired = !ENV.USE_MOCK && remainingSeconds === 0;

  const handlePayNow = async () => {
    if (blockDuplicateRegister) {
      notify.error(blockedReason);
      return;
    }
    if (!selectedPkg) {
      notify.warning('Vui lòng chọn gói thành viên trước khi thanh toán.');
      return;
    }
    if (!ENV.USE_MOCK && method === 'Quét mã VietQR') {
      if (bankLoading || !bankPayment?.paymentId) {
        notify.warning('Vui lòng chờ mã VietQR khởi tạo xong trước khi xác nhận.');
        return;
      }
      setProcessing(true);
      try {
        const latest = await paymentsApi.getPaymentById(bankPayment.paymentId);
        await refreshFromApi();
        if (latest?.status === 'Succeeded') {
          const mapped = mapPaymentDto(latest);
          notify.success(
            confirmedUpgrade.current ? 'Nâng cấp thành công. Gói mới đã có hiệu lực.' : isRenew
              ? `Gia hạn thành công! Gói "${selectedPkg.name}" đã được gia hạn đến ${previewExpiry}.`
              : `Thanh toán thành công! Gói "${selectedPkg.name}" đã được kích hoạt.`
          );
          onClose?.();
          onSuccess?.(mapped);
          return;
        }
        if (latest && ['Expired', 'Failed', 'Cancelled'].includes(latest.status)) {
          setBankError('Mã thanh toán đã hết hạn hoặc không còn hiệu lực. Vui lòng tạo lại mã mới.');
          setBankPayment(null);
          return;
        }
        notify.info(
          `Đã ghi nhận đơn ${bankPayment.id}. Hệ thống sẽ tự động ${upgrading ? 'nâng cấp' : isRenew ? 'gia hạn' : 'kích hoạt'} gói ngay khi nhận được xác nhận từ ngân hàng.`
        );
        onClose?.();
        onSuccess?.(bankPayment);
      } catch (err) {
        notify.error(err?.message || 'Không kiểm tra được trạng thái thanh toán. Vui lòng thử lại.');
      } finally {
        setProcessing(false);
      }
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
          `Đã tạo đơn ${isRenew ? 'gia hạn' : 'đăng ký'} gói "${selectedPkg.name}" (${createdTx.id}). Vui lòng hoàn tất thanh toán để kích hoạt gói.`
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
              ? (step === 0 ? 'Gia hạn hoặc nâng cấp' : upgrading ? 'Nâng cấp gói thành viên' : 'Gia hạn gói thành viên')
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

        {blockedReason && <Alert type="warning" showIcon message={blockedReason} />}
        {/* BƯỚC 1: CHỌN GÓI */}
        {step === 0 && (
          <div className="space-y-4">
            {!blockDuplicateRegister && (
              <Alert
                type="info"
                showIcon
                className="rounded-xl"
                message={
                  isRenew
                    ? `Gói hiện tại: ${subscribedPlanName} (Hạn hiện tại: ${formatDate(currentExpiryRaw)})`
                    : purchaseOnly
                      ? 'Chọn gói tập muốn đăng ký.'
                      : `Gói hiện tại của bạn: ${currentMember?.membershipPackage || 'Chưa có'} (Hạn: ${formatDate(currentExpiryRaw)})`
                }
                description={
                  isRenew
                    ? 'Gia hạn cùng gói sẽ nối tiếp kỳ hiện tại. Nâng cấp lên gói có tổng giá cao hơn sẽ thay thế gói cũ ngay khi thanh toán thành công.'
                    : undefined
                }
              />
            )}

            <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
              {activePackages.map((pkg) => {
                const isSelected = pkg.id === selectedPkgId;
                const isCurrent = matchesPlan(subscribedRecord, pkg);
                const disabledCard = blockDuplicateRegister || (isRenew && !isCurrent && !canUpgrade(subscribedRecord, pkg));
                return (
                  <button
                    type="button"
                    key={pkg.id}
                    disabled={disabledCard}
                    onClick={() => !disabledCard && setSelectedPkgId(pkg.id)}
                    className={`rounded-2xl border-2 p-4 text-left transition ${
                      isSelected && !disabledCard
                        ? 'border-emerald-600 bg-emerald-50/70 shadow-sm'
                        : disabledCard
                          ? 'border-slate-200 bg-slate-50 opacity-55 cursor-not-allowed'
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
                disabled={!selectedPkg || blockDuplicateRegister || invalidChoice}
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
                    {upgrading ? 'Gói nâng cấp' : isRenew ? 'Gói cần gia hạn' : 'Gói đã chọn'}
                  </p>
                  <p className="text-base font-bold">{selectedPkg.name}</p>
                  <p className="mt-0.5 text-xs text-emerald-400">
                    {upgrading ? 'Kỳ mới bắt đầu ngay sau khi thanh toán thành công.' : isRenew ? (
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

            {upgrading && <UpgradeNotice current={subscribedRecord} target={selectedPkg} />}
            {invalidChoice && <Alert type="warning" showIcon message="Vui lòng chọn lại gói phù hợp." />}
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
              <Button
                onClick={() => {
                  bankCreateAttemptedRef.current = false;
                  setBankLoading(false);
                  setStep(0);
                }}
                disabled={processing}
              >
                {isRenew ? 'Xem lại gói' : 'Quay lại chọn gói'}
              </Button>
              <Button
                type="primary"
                size="large"
                disabled={blockDuplicateRegister || invalidChoice || !method}
                onClick={() => {
                  confirmedUpgrade.current = upgrading
                    ? { price: selectedPkg.price, membershipId: subscribedRecord.membershipId, planId: selectedPkg.id }
                    : null;
                  setStep(2);
                }}
                className={
                  isRenew
                    ? '!border-0 !bg-gradient-to-r !from-[#D97706] !to-[#F59E0B] px-6 !font-bold !text-white hover:!from-[#B45309] hover:!to-[#D97706]'
                    : '!border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] px-6 !font-bold !text-white hover:!from-[#115E59] hover:!to-[#0F766E]'
                }
              >
                {upgrading ? 'Xác nhận nâng cấp và tạo mã thanh toán' : 'Xác nhận phương thức'}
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
                  {upgrading ? 'Nâng cấp ngay khi thanh toán thành công · Không bảo lưu thời gian cũ' : isRenew ? (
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
              <div className="space-y-3">
                {!ENV.USE_MOCK && bankError ? (
                  <Alert
                    type="error"
                    showIcon
                    className="rounded-2xl"
                    message="Không thể khởi tạo mã chuyển khoản VietQR"
                    description={bankError}
                    action={
                      <Button size="small" type="primary" danger onClick={handleRetryCreateQr}>
                        Thử tạo lại mã
                      </Button>
                    }
                  />
                ) : !ENV.USE_MOCK && bankLoading ? (
                  <div className="flex flex-col items-center justify-center gap-3 rounded-2xl border-2 border-dashed border-emerald-400 bg-emerald-50/40 p-8 text-sm text-slate-600">
                    <Spin />
                    <span>Đang khởi tạo mã chuyển khoản VietQR từ cổng thanh toán...</span>
                  </div>
                ) : !ENV.USE_MOCK && (!bankPayment?.raw?.paymentInstructions || isQrExpired) ? (
                  <Alert
                    type="warning"
                    showIcon
                    className="rounded-2xl"
                    message={isQrExpired ? 'Mã thanh toán VietQR đã hết hạn' : 'Chưa nhận được thông tin chuyển khoản từ máy chủ'}
                    description="Vui lòng bấm tạo lại mã mới để nhận đúng thông tin tài khoản thụ hưởng và mã tham chiếu."
                    action={
                      <Button size="small" type="primary" onClick={handleRetryCreateQr}>
                        Tạo lại mã VietQR
                      </Button>
                    }
                  />
                ) : (
                  <div className="flex flex-col items-center gap-5 rounded-2xl border-2 border-dashed border-emerald-400 bg-emerald-50/40 p-5 sm:flex-row">
                    <div className="flex w-56 shrink-0 flex-col items-center justify-center rounded-2xl border border-slate-200 bg-white p-3 shadow-sm">
                      {!ENV.USE_MOCK && bankPayment?.raw?.paymentInstructions?.qrUrl && !qrLoadError ? (
                        <img
                          src={bankPayment.raw.paymentInstructions.qrUrl}
                          alt="VietQR"
                          onError={() => setQrLoadError(true)}
                          className="h-48 w-48 object-contain"
                        />
                      ) : !ENV.USE_MOCK && qrLoadError ? (
                        <div className="flex h-48 w-48 flex-col items-center justify-center rounded-xl bg-amber-50 p-3 text-center">
                          <QrCode className="mb-2 h-10 w-10 text-amber-600" />
                          <p className="text-xs font-bold text-amber-800">Không tải được ảnh mã QR</p>
                          <p className="mt-1 text-[11px] leading-snug text-amber-700">
                            Vui lòng chuyển khoản thủ công theo đúng STK và nội dung chuyển khoản bên cạnh.
                          </p>
                        </div>
                      ) : (
                        <QrCode className="h-36 w-36 text-slate-900" />
                      )}
                      <span className="mt-2 text-xs font-extrabold text-emerald-600">VietQR 24/7</span>
                    </div>
                    <div className="space-y-1.5 text-sm text-slate-700">
                      <p className="text-base font-bold text-slate-900">Quét mã VietQR để chuyển khoản</p>
                      {ENV.USE_MOCK ? (
                        <>
                          <p>Ngân hàng: <strong>MB Bank (Chế độ mô phỏng)</strong></p>
                          <p>Số tiền: <strong className="text-emerald-600">{formatVND(selectedPkg.price)}</strong></p>
                          <p>
                            Nội dung chuyển khoản:{' '}
                            <strong className="rounded bg-white px-1.5 py-0.5 font-mono text-xs text-slate-900">
                              {`${isRenew ? 'GIAHAN' : 'DANGKY'} ${currentMember?.id} ${selectedPkg.name}`}
                            </strong>
                          </p>
                        </>
                      ) : (
                        (() => {
                          const instr = bankPayment.raw.paymentInstructions;
                          const mm = remainingSeconds != null ? String(Math.floor(remainingSeconds / 60)).padStart(2, '0') : null;
                          const ss = remainingSeconds != null ? String(remainingSeconds % 60).padStart(2, '0') : null;
                          return (
                            <>
                              <p>Ngân hàng: <strong>{instr.bankCode}</strong></p>
                              <p>Số tài khoản: <strong className="font-mono">{instr.accountNumber}</strong></p>
                              <p>Chủ tài khoản: <strong>{instr.accountHolder}</strong></p>
                              <p>Số tiền: <strong className="text-emerald-600">{formatVND(instr.amount ?? selectedPkg.price)}</strong></p>
                              <p>
                                Nội dung chuyển khoản:{' '}
                                <strong className="rounded bg-white px-1.5 py-0.5 font-mono text-xs text-slate-900">
                                  {instr.transferContent}
                                </strong>
                              </p>
                              {bankExpiresAt && (
                                <p className="flex items-center gap-1.5 pt-1 text-xs font-semibold text-amber-700">
                                  <Clock className="h-3.5 w-3.5" />
                                  Hiệu lực đến {dayjs(bankExpiresAt).format('HH:mm DD/MM/YYYY')}
                                  {mm !== null && ` (còn ${mm}:${ss})`}
                                </p>
                              )}
                              <p className="text-xs text-emerald-700">
                                Hệ thống đang tự động kiểm tra trạng thái thanh toán mỗi 5 giây...
                              </p>
                            </>
                          );
                        })()
                      )}
                    </div>
                  </div>
                )}
              </div>
            )}

            <Divider className="my-2" />

            <div className="flex items-center justify-between">
              <Button
                onClick={() => {
                  bankCreateAttemptedRef.current = false;
                  setBankLoading(false);
                  setStep(1);
                }}
                disabled={processing || bankLoading}
              >
                Đổi phương thức
              </Button>
              <Button
                type="primary"
                size="large"
                loading={processing}
                disabled={
                  blockDuplicateRegister ||
                  bankLoading ||
                  (!ENV.USE_MOCK &&
                    method === 'Quét mã VietQR' &&
                    (Boolean(bankError) || !bankPayment?.paymentId || isQrExpired))
                }
                onClick={handlePayNow}
                className={
                  isRenew
                    ? '!border-0 !bg-gradient-to-r !from-[#D97706] !to-[#F59E0B] px-6 !font-bold !text-white hover:!from-[#B45309] hover:!to-[#D97706]'
                    : '!border-0 !bg-gradient-to-r !from-[#0F766E] !to-[#0D9488] px-6 !font-bold !text-white hover:!from-[#115E59] hover:!to-[#0F766E]'
                }
              >
                {processing
                  ? 'Đang kiểm tra...'
                  : method === 'Quét mã VietQR'
                    ? isRenew
                      ? `Tôi đã chuyển khoản — ${upgrading ? 'Nâng cấp' : 'Gia hạn'} (${formatVND(selectedPkg.price)})`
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
