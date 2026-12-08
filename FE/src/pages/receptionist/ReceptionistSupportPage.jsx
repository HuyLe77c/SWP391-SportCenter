import { useMemo, useRef, useState } from 'react';
import { Button, Card, Drawer, Empty, Form, Input, Modal, Select, Tag } from 'antd';
import {
  CalendarCheck,
  CheckCircle2,
  Clock,
  Headphones,
  MessageSquare,
  Plus,
  Search,
  Send,
  XCircle,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ROLES } from '@/constants/roles';
import { classesApi } from '@/api/classesApi';
import { ENV } from '@/config/env';
import { notify } from '@/utils/notify';

const STATUS_META = {
  New: { label: 'Mới', color: 'red' },
  'In Progress': { label: 'Đang xử lý', color: 'gold' },
  Resolved: { label: 'Đã xong', color: 'green' },
  Closed: { label: 'Đã đóng', color: 'default' },
};

const CATEGORIES = [
  'Bảo lưu gói',
  'Lịch lớp học',
  'Tủ đồ / Thiết bị',
  'Hóa đơn / Thanh toán',
  'Phản hồi dịch vụ',
];

const isClassRegisterTicket = (t) =>
  Boolean(
    (t?.relatedType === 'ClassSession' && t?.relatedId) ||
      t?.title?.startsWith('Yêu cầu đăng ký lớp')
  );

const isClassCancelTicket = (t) =>
  Boolean(
    (t?.relatedType === 'Booking' && t?.relatedId) ||
      t?.title?.startsWith('Yêu cầu hủy lớp')
  );

const getTicketType = (t) => {
  if (isClassRegisterTicket(t)) return 'CLASS_REGISTER';
  if (isClassCancelTicket(t)) return 'CLASS_CANCEL';
  return 'SUPPORT';
};

export default function ReceptionistSupportPage() {
  const {
    users,
    supportTickets,
    createSupportTicket,
    updateSupportTicketStatus,
    replySupportTicket,
    getSupportTicketDetail,
    bookClass,
    cancelBookingFromSupport,
  } = useData();
  const { user: staff } = useAuth();
  const actorName = `${staff?.fullName || 'Lễ tân'} (${staff?.role || 'Receptionist'})`;

  const [typeFilter, setTypeFilter] = useState('ALL');
  const [statusFilter, setStatusFilter] = useState('ALL');
  const [keyword, setKeyword] = useState('');
  const [createOpen, setCreateOpen] = useState(false);
  const [activeTicket, setActiveTicket] = useState(null);
  const [replyText, setReplyText] = useState('');
  const [sendingReply, setSendingReply] = useState(false);
  const [actionBusyId, setActionBusyId] = useState(null);
  const decisionBusy = useRef(false);
  const [rejectModalTicket, setRejectModalTicket] = useState(null);
  const [rejectReason, setRejectReason] = useState('');
  const [form] = Form.useForm();

  const members = useMemo(
    () => users.filter((u) => u.role === ROLES.MEMBER && u.status === 'Active'),
    [users]
  );

  const tickets = useMemo(() => supportTickets || [], [supportTickets]);

  const typeCounts = useMemo(() => {
    const reg = tickets.filter((t) => getTicketType(t) === 'CLASS_REGISTER');
    const cancel = tickets.filter((t) => getTicketType(t) === 'CLASS_CANCEL');
    const support = tickets.filter((t) => getTicketType(t) === 'SUPPORT');
    return {
      ALL: { total: tickets.length, newCount: tickets.filter((t) => t.status === 'New').length },
      CLASS_REGISTER: { total: reg.length, newCount: reg.filter((t) => t.status === 'New').length },
      CLASS_CANCEL: { total: cancel.length, newCount: cancel.filter((t) => t.status === 'New').length },
      SUPPORT: { total: support.length, newCount: support.filter((t) => t.status === 'New').length },
    };
  }, [tickets]);

  const scopedByType = useMemo(() => {
    if (typeFilter === 'ALL') return tickets;
    return tickets.filter((t) => getTicketType(t) === typeFilter);
  }, [tickets, typeFilter]);

  const counts = useMemo(
    () => ({
      new: scopedByType.filter((t) => t.status === 'New').length,
      inProgress: scopedByType.filter((t) => t.status === 'In Progress').length,
      resolved: scopedByType.filter((t) => t.status === 'Resolved').length,
    }),
    [scopedByType]
  );

  const filteredTickets = useMemo(() => {
    return scopedByType.filter((t) => {
      if (statusFilter !== 'ALL' && t.status !== statusFilter) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          t.id?.toLowerCase().includes(q) ||
          t.memberName?.toLowerCase().includes(q) ||
          t.title?.toLowerCase().includes(q) ||
          t.category?.toLowerCase().includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [scopedByType, statusFilter, keyword]);

  const openCreateModal = () => {
    form.resetFields();
    form.setFieldsValue({
      memberId: members[0]?.id,
      category: CATEGORIES[0],
      priority: 'Trung bình',
    });
    setCreateOpen(true);
  };

  const handleCreate = async () => {
    try {
      const values = await form.validateFields();
      const member = members.find((m) => m.id === values.memberId);
      const res = await createSupportTicket(
        {
          memberId: member?.id,
          memberName: member?.fullName || 'Hội viên',
          phone: member?.phone || '',
          category: values.category,
          priority: values.priority,
          title: values.title.trim(),
          description: values.description?.trim() || '',
        },
        actorName
      );
      if (res && res.ok === false) {
        notify.error(res.message || 'Tạo phiếu hỗ trợ thất bại.');
        return;
      }
      const created = res?.data || res;
      notify.success(`Đã tạo phiếu hỗ trợ ${created?.id || ''} thành công!`);
      setCreateOpen(false);
    } catch {
      // validation
    }
  };

  const handleAdvanceStatus = async (ticketId, nextStatus) => {
    const res = await updateSupportTicketStatus(ticketId, nextStatus, actorName);
    if (res && res.ok === false) {
      notify.error(res.message || 'Cập nhật trạng thái phiếu thất bại.');
      return;
    }
    notify.success(
      `Đã cập nhật phiếu ${ticketId} → ${STATUS_META[nextStatus]?.label || nextStatus}`
    );
  };

  const processClassDecision = async (ticket, decision, reason) => {
    if (!ticket || decisionBusy.current) return;
    decisionBusy.current = true;
    setActionBusyId(ticket.id);
    const id = ticket.supportRequestId || ticket.id;
    let progress = '';
    try {
      const detail = await getSupportTicketDetail(id);
      if (!detail?.ok || !detail.data) {
        throw new Error(detail?.message || 'Không xác minh được phiếu hỗ trợ.');
      }
      const current = detail.data;
      if ((!ENV.USE_MOCK && current.supportRequestId !== id) ||
          (current.status !== 'New' && current.status !== 'In Progress')) {
        throw new Error('Phiếu đã đổi trạng thái. Hãy kiểm tra lại phiếu.');
      }
      const register = isClassRegisterTicket(current);
      const expectedType = register ? 'ClassSession' : 'Booking';
      if (!current.memberId || !current.relatedId || (!ENV.USE_MOCK && current.relatedType !== expectedType)) {
        throw new Error('Phiếu thiếu liên kết hợp lệ với hội viên và lượt đặt lớp hoặc buổi học.');
      }

      const approval = register
        ? 'Đã duyệt yêu cầu và xếp lớp thành công cho hội viên'
        : 'Đã duyệt yêu cầu và hủy đăng ký lớp thành công cho hội viên';
      const rejection = 'Yêu cầu chưa được duyệt. Lý do: ';
      const previousDecision = current.replies?.find((reply) =>
        reply.senderKind === 'Staff' &&
        (reply.body.startsWith(approval) || reply.body.startsWith(rejection))
      );
      if (previousDecision && previousDecision.body.startsWith(approval) !== (decision === 'approve')) {
        throw new Error('Phiếu đã có phản hồi với quyết định khác. Hãy kiểm tra lịch sử trước khi tiếp tục.');
      }

      if (decision === 'approve') {
        let alreadyApplied = false;
        if (!ENV.USE_MOCK && register) {
          const bookings = await classesApi.getMemberBookings(current.memberId);
          alreadyApplied = bookings.some((row) => row.sessionId === current.relatedId);
        } else if (!ENV.USE_MOCK) {
          const booking = await classesApi.getBooking(current.relatedId);
          if (booking?.bookingId !== current.relatedId || booking.memberId !== current.memberId || !booking.sessionId) {
            throw new Error('Lượt đặt lớp không khớp với hội viên hoặc buổi học của phiếu.');
          }
          alreadyApplied = booking.status === 'Cancelled';
        }

        if (!alreadyApplied && previousDecision && !ENV.USE_MOCK) {
          throw new Error('Phiếu đã có phản hồi duyệt nhưng trạng thái đặt lớp hiện tại không khớp. Hãy kiểm tra lại.');
        }
        if (!alreadyApplied) {
          const bookingResult = register
            ? await bookClass(current.memberId, current.relatedId)
            : await cancelBookingFromSupport(current.relatedId, `Hủy theo yêu cầu phiếu ${ticket.id} (${actorName})`);
          if (!bookingResult?.ok) {
            throw new Error(bookingResult?.message || 'Chưa xác nhận được kết quả cập nhật lượt đặt lớp.');
          }
        }
        progress = register ? 'Lượt đặt lớp đã được xác nhận. ' : 'Lượt đặt lớp đã được hủy. ';
      }

      if (!previousDecision) {
        const message = decision === 'approve' ? `${approval} (${actorName}).` : `${rejection}${reason}`;
        const reply = await replySupportTicket(id, message, actorName);
        if (!reply?.ok) throw new Error(reply?.message || 'Chưa xác nhận được phản hồi trên phiếu.');
      }
      progress += 'Phiếu đã có phản hồi. ';
      const result = await updateSupportTicketStatus(id, 'Resolved', actorName);
      if (!result?.ok) throw new Error(result?.message || 'Chưa xác nhận được trạng thái phiếu.');

      notify.success(decision === 'approve' ? 'Đã duyệt và hoàn tất phiếu.' : 'Đã từ chối và hoàn tất phiếu.');
      setRejectModalTicket(null);
      setRejectReason('');
    } catch (error) {
      notify.error(`${progress}${error.message || 'Chưa hoàn tất xử lý phiếu.'}`);
    } finally {
      decisionBusy.current = false;
      setActionBusyId(null);
    }
  };

  const handleConfirmReject = () => processClassDecision(
    rejectModalTicket,
    'reject',
    rejectReason.trim() || 'Không đáp ứng điều kiện tại thời điểm xử lý.',
  );

  const handleOpenThread = async (ticket) => {
    setActiveTicket(ticket);
    setReplyText('');
    const res = await getSupportTicketDetail(ticket.supportRequestId || ticket.id);
    if (res?.ok && res.data) {
      setActiveTicket(res.data);
    }
  };

  const handleSendReply = async () => {
    if (!activeTicket || !replyText.trim()) return;
    setSendingReply(true);
    try {
      const res = await replySupportTicket(
        activeTicket.supportRequestId || activeTicket.id,
        replyText.trim(),
        actorName
      );
      if (res && res.ok === false) {
        notify.error(res.message || 'Gửi phản hồi thất bại.');
        return;
      }
      setReplyText('');
      const refreshed = await getSupportTicketDetail(activeTicket.supportRequestId || activeTicket.id);
      if (refreshed?.ok && refreshed.data) {
        setActiveTicket(refreshed.data);
      }
      notify.success('Đã gửi phản hồi cho hội viên!');
    } finally {
      setSendingReply(false);
    }
  };

  return (
    <div>
      <PageHeader
        title="Đơn Yêu Cầu Hỗ Trợ"
        subtitle="Tiếp nhận yêu cầu hỗ trợ, duyệt đơn đăng ký/hủy lớp và gia hạn gói của hội viên"
        extra={
          <Button
            type="primary"
            size="large"
            icon={<Plus className="h-4 w-4" />}
            onClick={openCreateModal}
          >
            Tạo phiếu hỗ trợ mới
          </Button>
        }
      />

      <div className="mb-6 grid grid-cols-1 gap-4 sm:grid-cols-3">
        <StatCard
          title="Mới tiếp nhận"
          value={counts.new}
          subtitle="Cần lễ tân tiếp nhận xử lý"
          icon={Headphones}
          accent="rose"
        />
        <StatCard
          title="Đang xử lý"
          value={counts.inProgress}
          subtitle="Đang phối hợp các bộ phận"
          icon={Clock}
          accent="amber"
        />
        <StatCard
          title="Đã hoàn tất"
          value={counts.resolved}
          subtitle="Đã phản hồi xong cho hội viên"
          icon={CheckCircle2}
          accent="emerald"
        />
      </div>

      {/* Phân loại theo loại đơn: Yêu cầu hỗ trợ / Duyệt đăng ký lớp / Duyệt hủy lớp */}
      <div className="mb-4 flex flex-wrap items-center gap-2">
        {[
          { key: 'ALL', label: 'Tất cả đơn', activeCls: 'border-[#0F766E] bg-[#0F766E] text-white dark:border-[#2DD4BF] dark:bg-[#2DD4BF] dark:text-[#080B12]' },
          { key: 'CLASS_REGISTER', label: 'Đơn duyệt đăng ký lớp', activeCls: 'border-purple-600 bg-purple-600 text-white' },
          { key: 'CLASS_CANCEL', label: 'Đơn duyệt hủy lớp', activeCls: 'border-orange-600 bg-orange-600 text-white' },
          { key: 'SUPPORT', label: 'Yêu cầu hỗ trợ khác', activeCls: 'border-sky-600 bg-sky-600 text-white' },
        ].map((tab) => {
          const stat = typeCounts[tab.key];
          const isActive = typeFilter === tab.key;
          return (
            <button
              key={tab.key}
              type="button"
              onClick={() => setTypeFilter(tab.key)}
              className={`inline-flex items-center gap-2 rounded-xl border px-3.5 py-2 text-xs font-bold transition ${
                isActive
                  ? `${tab.activeCls} shadow-sm`
                  : 'border-[#E5E7EB] bg-white text-[#374151] hover:border-[#0F766E] dark:border-[#242938] dark:bg-[#141822] dark:text-[#D1D5DB]'
              }`}
            >
              <span>{tab.label}</span>
              <span
                className={`rounded-full px-1.5 py-0.5 text-[11px] leading-none ${
                  isActive
                    ? 'bg-white/20 text-current'
                    : 'bg-slate-100 text-slate-600 dark:bg-white/10 dark:text-slate-300'
                }`}
              >
                {stat.total}
              </span>
              {stat.newCount > 0 && (
                <span className="inline-flex h-4 min-w-[16px] items-center justify-center rounded-full bg-red-500 px-1 text-[10px] font-extrabold leading-none text-white">
                  {stat.newCount} mới
                </span>
              )}
            </button>
          );
        })}
      </div>

      <Card className="mb-5 rounded-xl">
        <div className="flex flex-col gap-3 md:flex-row md:items-center">
          <Input
            allowClear
            prefix={<Search className="h-4 w-4 text-[#9CA3AF]" />}
            placeholder="Tìm theo mã phiếu SUP-..., tên hội viên hoặc nội dung..."
            value={keyword}
            onChange={(e) => setKeyword(e.target.value)}
            className="flex-1"
          />
          <div className="flex flex-wrap gap-2">
            {[
              { k: 'ALL', label: `Tất cả (${scopedByType.length})` },
              { k: 'New', label: `Mới (${counts.new})` },
              { k: 'In Progress', label: `Đang xử lý (${counts.inProgress})` },
              { k: 'Resolved', label: `Đã xong (${counts.resolved})` },
            ].map((opt) => (
              <button
                key={opt.k}
                type="button"
                onClick={() => setStatusFilter(opt.k)}
                className={`rounded-lg border px-3 py-1.5 text-xs font-semibold transition ${
                  statusFilter === opt.k
                    ? 'border-[#0F766E] bg-[#0F766E] text-white dark:border-[#2DD4BF] dark:bg-[#2DD4BF] dark:text-[#080B12]'
                    : 'border-[#E5E7EB] bg-white text-[#4B5563] hover:border-[#0F766E] dark:border-[#242938] dark:bg-[#141822] dark:text-[#9CA3AF]'
                }`}
              >
                {opt.label}
              </button>
            ))}
          </div>
        </div>
      </Card>

      {filteredTickets.length === 0 ? (
        <Card className="rounded-xl py-10">
          <Empty description="Không có phiếu yêu cầu hỗ trợ nào phù hợp." />
        </Card>
      ) : (
        <div className="space-y-3">
          {filteredTickets.map((ticket) => {
            const meta = STATUS_META[ticket.status] || STATUS_META.New;
            const isOpenTicket = ticket.status === 'New' || ticket.status === 'In Progress';
            const isRegReq = isClassRegisterTicket(ticket);
            const isCancelReq = isClassCancelTicket(ticket);
            const isBusy = actionBusyId === ticket.id;
            return (
              <Card key={ticket.id} className="rounded-xl">
                <div className="flex flex-col justify-between gap-4 sm:flex-row sm:items-start">
                  <div className="min-w-0 flex-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="font-mono text-xs font-bold text-[#0F766E] dark:text-[#2DD4BF]">
                        {ticket.id}
                      </span>
                      <Tag color={meta.color} className="m-0 font-semibold">
                        {meta.label}
                      </Tag>
                      {isRegReq ? (
                        <Tag color="purple" className="m-0 font-semibold">
                          Đơn duyệt đăng ký lớp
                        </Tag>
                      ) : isCancelReq ? (
                        <Tag color="volcano" className="m-0 font-semibold">
                          Đơn duyệt hủy lớp
                        </Tag>
                      ) : (
                        <Tag color="geekblue" className="m-0 font-semibold">
                          Yêu cầu hỗ trợ
                        </Tag>
                      )}
                      <Tag className="m-0">{ticket.category}</Tag>
                      <Tag
                        color={
                          ticket.priority === 'Cao'
                            ? 'volcano'
                            : ticket.priority === 'Trung bình'
                            ? 'blue'
                            : 'default'
                        }
                        className="m-0"
                      >
                        Ưu tiên: {ticket.priority}
                      </Tag>
                    </div>

                    <h4 className="mt-2 text-base font-bold text-[#111827] dark:text-white">
                      {ticket.title || ticket.subject}
                    </h4>

                    {(ticket.description || ticket.detail) && (
                      <p className="mt-1 text-xs leading-relaxed text-[#4B5563] dark:text-[#D1D5DB]">
                        {ticket.description || ticket.detail}
                      </p>
                    )}

                    <p className="mt-2.5 text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                      Hội viên: <strong>{ticket.memberName}</strong>
                      {ticket.phone ? ` (${ticket.phone})` : ''} · Tạo lúc {ticket.createdAt} · Phụ trách:{' '}
                      {ticket.handledBy || ticket.updatedBy || 'Lễ tân'}
                    </p>
                  </div>

                  <div className="flex shrink-0 flex-wrap items-center gap-2">
                    <Button
                      size="small"
                      icon={<MessageSquare className="h-3.5 w-3.5" />}
                      onClick={() => handleOpenThread(ticket)}
                    >
                      Phản hồi ({ticket.replyCount || ticket.replies?.length || 0})
                    </Button>
                    {isOpenTicket && isRegReq && ticket.relatedId && (
                      <>
                        <Button
                          size="small"
                          type="primary"
                          loading={isBusy}
                          icon={<CalendarCheck className="h-3.5 w-3.5" />}
                          onClick={() => processClassDecision(ticket, 'approve')}
                          className="!border-0 !bg-emerald-600 !font-semibold !text-white hover:!bg-emerald-700"
                        >
                          Duyệt & Xếp lớp
                        </Button>
                        <Button
                          size="small"
                          danger
                          disabled={isBusy}
                          icon={<XCircle className="h-3.5 w-3.5" />}
                          onClick={() => {
                            setRejectReason('');
                            setRejectModalTicket(ticket);
                          }}
                        >
                          Từ chối
                        </Button>
                      </>
                    )}
                    {isOpenTicket && isCancelReq && ticket.relatedId && (
                      <>
                        <Button
                          size="small"
                          danger
                          type="primary"
                          loading={isBusy}
                          icon={<CheckCircle2 className="h-3.5 w-3.5" />}
                          onClick={() => processClassDecision(ticket, 'approve')}
                        >
                          Duyệt hủy lớp
                        </Button>
                        <Button
                          size="small"
                          disabled={isBusy}
                          icon={<XCircle className="h-3.5 w-3.5" />}
                          onClick={() => {
                            setRejectReason('');
                            setRejectModalTicket(ticket);
                          }}
                        >
                          Từ chối
                        </Button>
                      </>
                    )}
                    {ticket.status === 'New' && !isRegReq && !isCancelReq && (
                      <Button
                        size="small"
                        type="primary"
                        ghost
                        onClick={() => handleAdvanceStatus(ticket.id, 'In Progress')}
                      >
                        Tiếp nhận xử lý
                      </Button>
                    )}
                    {ticket.status !== 'Resolved' && ticket.status !== 'Closed' && !isRegReq && !isCancelReq ? (
                      <Button
                        size="small"
                        type="primary"
                        icon={<CheckCircle2 className="h-3.5 w-3.5" />}
                        onClick={() => handleAdvanceStatus(ticket.id, 'Resolved')}
                      >
                        Đánh dấu Đã xong
                      </Button>
                    ) : null}
                  </div>
                </div>
              </Card>
            );
          })}
        </div>
      )}

      {/* Reply / Conversation Thread Drawer */}
      <Drawer
        open={Boolean(activeTicket)}
        onClose={() => setActiveTicket(null)}
        title={activeTicket ? `Hội thoại phiếu ${activeTicket.id}` : 'Chi tiết phiếu hỗ trợ'}
        width={480}
      >
        {activeTicket && (
          <div className="flex h-full flex-col justify-between gap-4">
            <div className="space-y-3 overflow-y-auto">
              <div className="rounded-xl border border-[#E5E7EB] bg-[#F9FAFB] p-3.5 dark:border-[#242938] dark:bg-[#141822]">
                <p className="text-sm font-bold text-[#111827] dark:text-white">
                  {activeTicket.title || activeTicket.subject}
                </p>
                <p className="mt-1 text-xs leading-relaxed text-[#4B5563] dark:text-[#D1D5DB]">
                  {activeTicket.description || activeTicket.detail}
                </p>
                <p className="mt-2 text-[11px] text-[#6B7280] dark:text-[#9CA3AF]">
                  Hội viên: <strong>{activeTicket.memberName}</strong> · {activeTicket.createdAt}
                </p>
              </div>

              <div className="space-y-2.5">
                {(activeTicket.replies || []).length === 0 ? (
                  <p className="py-4 text-center text-xs text-[#9CA3AF]">
                    Chưa có phản hồi nào cho phiếu này.
                  </p>
                ) : (
                  (activeTicket.replies || []).map((rp) => (
                    <div
                      key={rp.id}
                      className={`rounded-xl border p-3 text-xs ${
                        rp.senderKind === 'Member'
                          ? 'border-[#E5E7EB] bg-white dark:border-[#242938] dark:bg-[#11141B]'
                          : 'border-[#99F6E4] bg-[#F0FDF9] dark:border-[#134E4A] dark:bg-[#0F766E]/15'
                      }`}
                    >
                      <div className="flex items-center justify-between gap-2">
                        <span className="font-bold text-[#111827] dark:text-white">
                          {rp.senderName}
                        </span>
                        <span className="text-[11px] text-[#6B7280] dark:text-[#9CA3AF]">
                          {rp.createdAt}
                        </span>
                      </div>
                      <p className="mt-1 leading-relaxed text-[#374151] dark:text-[#E5E7EB]">
                        {rp.body}
                      </p>
                    </div>
                  ))
                )}
              </div>
            </div>

            {activeTicket.status !== 'Closed' && (
              <div className="border-t border-[#E5E7EB] pt-3 dark:border-[#242938]">
                <Input.TextArea
                  rows={3}
                  value={replyText}
                  onChange={(e) => setReplyText(e.target.value)}
                  placeholder="Nhập nội dung phản hồi cho hội viên..."
                />
                <div className="mt-2.5 flex justify-end">
                  <Button
                    type="primary"
                    loading={sendingReply}
                    disabled={!replyText.trim()}
                    icon={<Send className="h-3.5 w-3.5" />}
                    onClick={handleSendReply}
                  >
                    Gửi phản hồi
                  </Button>
                </div>
              </div>
            )}
          </div>
        )}
      </Drawer>

      {/* Reject Class Request Modal */}
      <Modal
        open={Boolean(rejectModalTicket)}
        onCancel={() => !actionBusyId && setRejectModalTicket(null)}
        onOk={handleConfirmReject}
        confirmLoading={Boolean(actionBusyId)}
        title={`Từ chối yêu cầu ${rejectModalTicket?.id || ''}`}
        okText="Xác nhận từ chối"
        okButtonProps={{ danger: true }}
        cancelText="Hủy"
      >
        <div className="space-y-3 pt-2">
          <p className="text-xs text-slate-600">
            Hội viên: <strong>{rejectModalTicket?.memberName}</strong> —{' '}
            {rejectModalTicket?.title}
          </p>
          <Input.TextArea
            rows={3}
            value={rejectReason}
            onChange={(e) => setRejectReason(e.target.value)}
            placeholder="Nhập lý do từ chối gửi lại cho hội viên (VD: Lớp đã đủ sĩ số, khung giờ bị trùng...)"
          />
        </div>
      </Modal>

      {/* Create Support Ticket Modal */}
      <Modal
        open={createOpen}
        onCancel={() => setCreateOpen(false)}
        onOk={handleCreate}
        title="Tạo phiếu yêu cầu hỗ trợ mới"
        okText="Lưu phiếu hỗ trợ"
        cancelText="Hủy"
      >
        <Form form={form} layout="vertical" requiredMark={false}>
          <Form.Item
            name="memberId"
            label="Chọn hội viên"
            rules={[{ required: true, message: 'Vui lòng chọn hội viên' }]}
          >
            <Select
              showSearch
              optionFilterProp="label"
              options={members.map((m) => ({
                value: m.id,
                label: `${m.fullName} (${m.phone})`,
              }))}
            />
          </Form.Item>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Form.Item name="category" label="Phân loại yêu cầu">
              <Select options={CATEGORIES.map((c) => ({ value: c, label: c }))} />
            </Form.Item>
            <Form.Item name="priority" label="Mức độ ưu tiên">
              <Select
                options={[
                  { value: 'Cao', label: 'Cao (Cần xử lý gấp)' },
                  { value: 'Trung bình', label: 'Trung bình' },
                  { value: 'Thấp', label: 'Thấp' },
                ]}
              />
            </Form.Item>
          </div>
          <Form.Item
            name="title"
            label="Tiêu đề yêu cầu"
            rules={[{ required: true, message: 'Vui lòng nhập tiêu đề yêu cầu' }]}
          >
            <Input placeholder="VD: Xin bảo lưu gói tập 7 ngày / Hỗ trợ tủ đồ..." />
          </Form.Item>
          <Form.Item name="description" label="Mô tả chi tiết / Ghi chú xử lý">
            <Input.TextArea rows={3} placeholder="Ghi chú thêm thông tin cần hỗ trợ..." />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  );
}
