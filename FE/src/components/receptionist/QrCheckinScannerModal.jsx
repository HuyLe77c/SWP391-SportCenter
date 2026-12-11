import { useCallback, useEffect, useRef, useState } from 'react';
import { Alert, Button, Modal, Select, Spin, Tabs, Tag, Upload } from 'antd';
import { Html5Qrcode } from 'html5-qrcode';
import {
  Camera,
  CheckCircle2,
  ImageUp,
  RefreshCw,
  ScanLine,
  Volume2,
  XCircle,
} from 'lucide-react';
import { notify } from '@/utils/notify';

const SCANNER_ELEMENT_ID = 'sporthub-receptionist-qr-reader';

// Phát âm thanh "Ting!" (thành công) hoặc tiếng bíp trầm (lỗi) bằng Web Audio API — không cần file mp3
function playCheckinSound(success = true) {
  try {
    const AudioCtx = window.AudioContext || window.webkitAudioContext;
    if (!AudioCtx) return;
    const ctx = new AudioCtx();
    const now = ctx.currentTime;

    if (success) {
      const notes = [880, 1318.5]; // A5 -> E6
      notes.forEach((freq, idx) => {
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(freq, now + idx * 0.1);
        gain.gain.setValueAtTime(0.18, now + idx * 0.1);
        gain.gain.exponentialRampToValueAtTime(0.001, now + idx * 0.1 + 0.28);
        osc.connect(gain);
        gain.connect(ctx.destination);
        osc.start(now + idx * 0.1);
        osc.stop(now + idx * 0.1 + 0.3);
      });
    } else {
      const osc = ctx.createOscillator();
      const gain = ctx.createGain();
      osc.type = 'triangle';
      osc.frequency.setValueAtTime(280, now);
      gain.gain.setValueAtTime(0.18, now);
      gain.gain.exponentialRampToValueAtTime(0.001, now + 0.28);
      osc.connect(gain);
      gain.connect(ctx.destination);
      osc.start(now);
      osc.stop(now + 0.3);
    }
    setTimeout(() => ctx.close().catch(() => {}), 700);
  } catch {
    // ignore audio autoplay restrictions
  }
}

/**
 * Modal Quét mã QR Check-in tại quầy Lễ tân
 * - Tab 1: Quét trực tiếp bằng Webcam (hỗ trợ chọn camera trước/sau)
 * - Tab 2: Tải ảnh mã QR lên để quét (backup an toàn khi máy chiếu/PC không có webcam)
 * - Gọi thẳng luồng check-in thật (POST /api/v1/check-ins với bookingNumber) hoặc định danh hội viên
 */
export default function QrCheckinScannerModal({
  open,
  onClose,
  onDecodedCode,
}) {
  const [activeTab, setActiveTab] = useState('camera');
  const [cameras, setCameras] = useState([]);
  const [selectedCameraId, setSelectedCameraId] = useState(null);
  const [cameraState, setCameraState] = useState('idle'); // idle | starting | running | error
  const [cameraError, setCameraError] = useState('');
  const [processing, setProcessing] = useState(false);
  const [scanResult, setScanResult] = useState(null); // { ok, code, title, detail, memberName, className }

  const scannerRef = useRef(null);
  const busyRef = useRef(false);
  const onDecodedRef = useRef(onDecodedCode);
  onDecodedRef.current = onDecodedCode;

  const stopCamera = useCallback(async () => {
    const instance = scannerRef.current;
    if (!instance) return;
    scannerRef.current = null;
    try {
      const state = instance.getState?.();
      if (state === 2 || state === 3) {
        await instance.stop();
      }
    } catch {
      // ignore already stopped
    }
    try {
      await instance.clear();
    } catch {
      // ignore clear error
    }
  }, []);

  const handleQrText = useCallback(
    async (decodedText) => {
      const cleanCode = String(decodedText || '').trim();
      if (!cleanCode || busyRef.current) return;
      busyRef.current = true;
      setProcessing(true);
      await stopCamera();
      setCameraState('idle');

      try {
        const outcome = await onDecodedRef.current?.(cleanCode);
        const ok = Boolean(outcome?.ok);
        playCheckinSound(ok);
        setScanResult({
          ok,
          code: cleanCode,
          title: ok
            ? outcome.title || 'Check-in thành công!'
            : outcome?.title || 'Không thể check-in',
          detail: outcome?.message || '',
          memberName: outcome?.memberName || '',
          className: outcome?.className || '',
        });
      } catch (err) {
        playCheckinSound(false);
        setScanResult({
          ok: false,
          code: cleanCode,
          title: 'Check-in thất bại',
          detail: err?.message || 'Đã xảy ra lỗi khi xử lý mã QR.',
        });
      } finally {
        setProcessing(false);
        busyRef.current = false;
      }
    },
    [stopCamera]
  );

  const startCamera = useCallback(
    async (preferredCameraId = null) => {
      await stopCamera();
      setCameraError('');
      setCameraState('starting');

      try {
        const devices = await Html5Qrcode.getCameras();
        if (!devices || devices.length === 0) {
          setCameraState('error');
          setCameraError(
            'Không tìm thấy Webcam trên thiết bị này. Bạn có thể chuyển sang tab "Quét từ ảnh QR" để test ngay!'
          );
          return;
        }
        setCameras(devices);
        const camId =
          preferredCameraId ||
          devices.find((d) => /back|rear|environment/i.test(d.label || ''))?.id ||
          devices[0].id;
        setSelectedCameraId(camId);

        const container = document.getElementById(SCANNER_ELEMENT_ID);
        if (!container) {
          setCameraState('error');
          setCameraError('Khung camera chưa sẵn sàng. Vui lòng thử bấm bật lại.');
          return;
        }

        const html5QrCode = new Html5Qrcode(SCANNER_ELEMENT_ID);
        scannerRef.current = html5QrCode;
        await html5QrCode.start(
          camId,
          {
            fps: 10,
            qrbox: { width: 230, height: 230 },
            aspectRatio: 1.333,
          },
          (decodedText) => {
            void handleQrText(decodedText);
          },
          () => {
            // Bỏ qua các frame chưa nhận diện được QR
          }
        );
        setCameraState('running');
      } catch (err) {
        await stopCamera();
        setCameraState('error');
        const msg = String(err?.message || err || '');
        if (/permission|denied|notallowed/i.test(msg)) {
          setCameraError(
            'Trình duyệt chưa được cấp quyền truy cập Camera. Vui lòng cho phép quyền Camera trên thanh địa chỉ hoặc dùng tab "Quét từ ảnh QR".'
          );
        } else {
          setCameraError(
            `Không khởi động được Camera (${msg || 'thiết bị đang bận'}). Bạn có thể chuyển sang tab "Quét từ ảnh QR".`
          );
        }
      }
    },
    [stopCamera, handleQrText]
  );

  // Tự động khởi động camera khi mở modal ở tab camera
  useEffect(() => {
    if (!open) {
      void stopCamera();
      setScanResult(null);
      setCameraError('');
      setCameraState('idle');
      return undefined;
    }
    if (activeTab === 'camera' && !scanResult && !processing) {
      const timer = setTimeout(() => {
        void startCamera(selectedCameraId);
      }, 220);
      return () => {
        clearTimeout(timer);
      };
    }
    void stopCamera();
    return undefined;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [open, activeTab, scanResult]);

  // Đảm bảo tắt camera hoàn toàn khi unmount
  useEffect(() => () => {
    void stopCamera();
  }, [stopCamera]);

  const handleScanImageFile = async (file) => {
    if (!file) return false;
    setProcessing(true);
    setScanResult(null);
    const tempId = 'sporthub-qr-file-temp';
    let tempEl = document.getElementById(tempId);
    if (!tempEl) {
      tempEl = document.createElement('div');
      tempEl.id = tempId;
      tempEl.style.display = 'none';
      document.body.appendChild(tempEl);
    }
    try {
      const fileScanner = new Html5Qrcode(tempId);
      const decodedText = await fileScanner.scanFile(file, false);
      try {
        await fileScanner.clear();
      } catch {
        // ignore
      }
      setProcessing(false);
      await handleQrText(decodedText);
    } catch {
      setProcessing(false);
      playCheckinSound(false);
      notify.error('Không đọc được mã QR từ ảnh này. Vui lòng chọn ảnh QR rõ nét hơn.');
    }
    return false;
  };

  const handleScanNext = () => {
    setScanResult(null);
    setCameraError('');
    if (activeTab === 'camera') {
      void startCamera(selectedCameraId);
    }
  };

  const handleClose = async () => {
    await stopCamera();
    onClose?.();
  };

  return (
    <Modal
      open={open}
      onCancel={handleClose}
      footer={null}
      width={540}
      centered
      destroyOnHidden
      title={
        <div className="flex items-center gap-2">
          <ScanLine className="h-5 w-5 text-emerald-600" />
          <span className="font-bold">Quét mã QR Check-in tại quầy</span>
          <Tag color="green" className="ml-1 m-0 flex items-center gap-1 text-[11px]">
            <Volume2 className="h-3 w-3" /> Âm báo tự động
          </Tag>
        </div>
      }
    >
      <div className="mt-2">
        {processing ? (
          <div className="flex flex-col items-center justify-center gap-3 py-12">
            <Spin size="large" />
            <p className="text-sm font-semibold text-slate-700">
              Đang xác thực mã QR & ghi nhận Check-in lên máy chủ...
            </p>
          </div>
        ) : scanResult ? (
          <div className="space-y-4 py-3">
            <div
              className={`rounded-2xl border-2 p-6 text-center ${
                scanResult.ok
                  ? 'border-emerald-400 bg-emerald-50/70 dark:border-emerald-500/50 dark:bg-emerald-500/10'
                  : 'border-rose-300 bg-rose-50/70 dark:border-rose-500/40 dark:bg-rose-500/10'
              }`}
            >
              {scanResult.ok ? (
                <CheckCircle2 className="mx-auto h-14 w-14 text-emerald-600" />
              ) : (
                <XCircle className="mx-auto h-14 w-14 text-rose-600" />
              )}
              <h3
                className={`mt-3 text-xl font-black ${
                  scanResult.ok ? 'text-emerald-800 dark:text-emerald-300' : 'text-rose-800 dark:text-rose-300'
                }`}
              >
                {scanResult.title}
              </h3>
              <Tag className="mt-2 font-mono text-xs font-bold">{scanResult.code}</Tag>
              {scanResult.memberName && (
                <p className="mt-2 text-base font-bold text-slate-900 dark:text-white">
                  Hội viên: {scanResult.memberName}
                </p>
              )}
              {scanResult.className && (
                <p className="text-xs font-semibold text-indigo-700 dark:text-indigo-300">
                  Lớp học: {scanResult.className}
                </p>
              )}
              {scanResult.detail && (
                <p className="mt-2 text-xs leading-relaxed text-slate-600 dark:text-slate-300">
                  {scanResult.detail}
                </p>
              )}
            </div>

            <div className="flex items-center justify-end gap-2">
              <Button onClick={handleClose}>Đóng</Button>
              <Button
                type="primary"
                icon={<RefreshCw className="h-4 w-4" />}
                onClick={handleScanNext}
              >
                Quét lượt tiếp theo
              </Button>
            </div>
          </div>
        ) : (
          <Tabs
            activeKey={activeTab}
            onChange={(key) => {
              setActiveTab(key);
              setCameraError('');
            }}
            items={[
              {
                key: 'camera',
                label: (
                  <span className="inline-flex items-center gap-1.5 font-semibold">
                    <Camera className="h-4 w-4" /> Quét bằng Webcam
                  </span>
                ),
                children: (
                  <div className="space-y-3">
                    {cameras.length > 1 && (
                      <div className="flex items-center gap-2">
                        <span className="text-xs font-semibold text-slate-600">Chọn Camera:</span>
                        <Select
                          size="small"
                          value={selectedCameraId}
                          onChange={(camId) => {
                            setSelectedCameraId(camId);
                            void startCamera(camId);
                          }}
                          className="flex-1"
                          options={cameras.map((c, idx) => ({
                            value: c.id,
                            label: c.label || `Camera ${idx + 1}`,
                          }))}
                        />
                      </div>
                    )}

                    <div className="relative overflow-hidden rounded-2xl border-2 border-slate-200 bg-slate-950">
                      <div id={SCANNER_ELEMENT_ID} className="min-h-[280px] w-full" />
                      {cameraState === 'starting' && (
                        <div className="absolute inset-0 flex flex-col items-center justify-center gap-2 bg-slate-950/80 text-xs text-white">
                          <Spin />
                          <span>Đang khởi động Camera...</span>
                        </div>
                      )}
                    </div>

                    {cameraError ? (
                      <Alert
                        type="warning"
                        showIcon
                        className="rounded-xl"
                        message="Không thể mở Webcam"
                        description={cameraError}
                        action={
                          <Button size="small" onClick={() => void startCamera(selectedCameraId)}>
                            Thử lại
                          </Button>
                        }
                      />
                    ) : (
                      <p className="text-center text-xs text-slate-500">
                        Đưa <strong>Thẻ QR Check-in</strong> của hội viên vào giữa khung hình — hệ thống sẽ tự nhận diện và ghi nhận Check-in ngay lập tức.
                      </p>
                    )}
                  </div>
                ),
              },
              {
                key: 'file',
                label: (
                  <span className="inline-flex items-center gap-1.5 font-semibold">
                    <ImageUp className="h-4 w-4" /> Quét từ ảnh QR
                  </span>
                ),
                children: (
                  <div className="space-y-3 py-2">
                    <Upload.Dragger
                      accept="image/*"
                      multiple={false}
                      showUploadList={false}
                      beforeUpload={handleScanImageFile}
                      className="rounded-2xl"
                    >
                      <div className="py-6">
                        <ImageUp className="mx-auto h-10 w-10 text-emerald-600" />
                        <p className="mt-3 text-sm font-bold text-slate-800">
                          Bấm chọn hoặc kéo thả ảnh mã QR vào đây
                        </p>
                        <p className="mt-1 text-xs text-slate-500">
                          Hỗ trợ ảnh PNG/JPG tải trực tiếp từ Thẻ Hội viên Điện tử (QR Pass)
                        </p>
                      </div>
                    </Upload.Dragger>
                  </div>
                ),
              },
            ]}
          />
        )}
      </div>
    </Modal>
  );
}
