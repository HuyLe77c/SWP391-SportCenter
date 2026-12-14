import { useMemo, useState } from 'react';
import { Button, Card, Drawer, Empty, Form, Input, Modal, Pagination, Select, Tag } from 'antd';
import {
  CheckCircle2,
  Clock,
  Headphones,
  MessageSquare,
  Plus,
  Search,
  Send,
} from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import StatCard from '@/components/common/StatCard';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ENV } from '@/config/env';
import { ROLES } from '@/constants/roles';
import { formatVND } from '@/utils/format';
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

export default function ReceptionistSupportPage() {
  const {
    users,
    transactions,
    supportTickets,
    createSupportTicket,
    updateSupportTicketStatus,
    replySupportTicket,
    getSupportTicketDetail,
  } = useData();
  const { user: staff } = useAuth();
  const actorName = `${staff?.fullName || 'Lễ tân'} (${staff?.role || 'Receptionist'})`;

  const [statusFilter, setStatusFilter] = useState('ALL');
  const [keyword, setKeyword] = useState('');
  const [page, setPage] = useState(1);
  const [createOpen, setCreateOpen] = useState(false);
  const [activeTicket, setActiveTicket] = useState(null);
  const [replyText, setReplyText] = useState('');
  const [sendingReply, setSendingReply] = useState(false);
  const [form] = Form.useForm();
  const selectedMemberId = Form.useWatch('memberId', form);
  const selectedCategory = Form.useWatch('category', form);

  const members = useMemo(
    () => users.filter((u) => u.role === ROLES.MEMBER && u.status === 'Active'),
    [users]
  );

  const memberPaymentOptions = useMemo(() => {
    if (!selectedMemberId) return [];
    const targetMember = members.find((m) => m.id === selectedMemberId);
    const targetKey = targetMember?.memberId || selectedMemberId;
    return (transactions || [])
      .filter((tx) => tx.memberId === targetKey && (tx.paymentId || tx.id))
      .map((tx) => ({
        value: tx.paymentId || tx.id,
        label: `${tx.id} — ${formatVND(tx.amount)} (${tx.status})`,
      }));
  }, [transactions, members, selectedMemberId]);

  const tickets = useMemo(() => supportTickets || [], [supportTickets]);

  const counts = useMemo(
    () => ({
      new: tickets.filter((t) => t.status === 'New').length,
      inProgress: tickets.filter((t) => t.status === 'In Progress').length,
      resolved: tickets.filter((t) => t.status === 'Resolved').length,
    }),
    [tickets]
  );

  const filteredTickets = useMemo(() => {
    return tickets.filter((t) => {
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
  }, [tickets, statusFilter, keyword]);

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
      const isPaymentCat = !ENV.USE_MOCK && values.category === 'Hóa đơn / Thanh toán';
      const res = await createSupportTicket(
        {
          memberId: member?.memberId || member?.id,
          memberName: member?.fullName || 'Hội viên',
          phone: member?.phone || '',
          category: values.category,
          priority: values.priority,
          title: values.title.trim(),
          description: values.description?.trim() || '',
          ...(isPaymentCat && values.relatedPaymentId
            ? { relatedType: 'Payment', relatedId: values.relatedPaymentId }
            : {}),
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
        subtitle="Ghi nhận phản hồi, phân loại mức ưu tiên và cập nhật tiến độ xử lý (Mới → Đang xử lý → Đã xong)"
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
              { k: 'ALL', label: `Tất cả (${tickets.length})` },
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
        <>
          <div className="space-y-3">
            {filteredTickets
              .slice(
                (Math.min(page, Math.max(1, Math.ceil(filteredTickets.length / 6))) - 1) * 6,
                Math.min(page, Math.max(1, Math.ceil(filteredTickets.length / 6))) * 6
              )
              .map((ticket) => {
            const meta = STATUS_META[ticket.status] || STATUS_META.New;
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
                    {ticket.status === 'New' && (
                      <Button
                        size="small"
                        type="primary"
                        ghost
                        onClick={() => handleAdvanceStatus(ticket.id, 'In Progress')}
                      >
                        Tiếp nhận xử lý
                      </Button>
                    )}
                    {ticket.status !== 'Resolved' && ticket.status !== 'Closed' ? (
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
          <Pagination
            simple
            current={Math.min(page, Math.max(1, Math.ceil(filteredTickets.length / 6)))}
            pageSize={6}
            total={filteredTickets.length}
            showSizeChanger={false}
            onChange={setPage}
          />
        </>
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
              onChange={() => form.setFieldValue('relatedPaymentId', undefined)}
              options={members.map((m) => ({
                value: m.id,
                label: `${m.fullName} (${m.phone})`,
              }))}
            />
          </Form.Item>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <Form.Item name="category" label="Phân loại yêu cầu">
              <Select
                options={CATEGORIES.map((c) => ({ value: c, label: c }))}
                onChange={() => form.setFieldValue('relatedPaymentId', undefined)}
              />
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
          {!ENV.USE_MOCK && selectedCategory === 'Hóa đơn / Thanh toán' && (
            <Form.Item
              name="relatedPaymentId"
              label="Giao dịch thanh toán liên quan"
              rules={[
                {
                  required: true,
                  message: 'Vui lòng chọn giao dịch thanh toán cần hỗ trợ (hoặc chọn danh mục khác nếu chưa có giao dịch).',
                },
              ]}
            >
              <Select
                showSearch
                optionFilterProp="label"
                placeholder={
                  memberPaymentOptions.length > 0
                    ? 'Chọn giao dịch của hội viên...'
                    : 'Hội viên này chưa có giao dịch thanh toán nào'
                }
                options={memberPaymentOptions}
              />
            </Form.Item>
          )}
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
