import { useMemo, useState } from 'react';
import { Button, Card, Drawer, Empty, Form, Input, Modal, Pagination, Popconfirm, Select, Tabs, Tag } from 'antd';
import { Bell, CheckCheck, CheckCircle2, Headphones, MessageSquare, Plus, Search, Send } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { notify } from '@/utils/notify';

const TYPE_META = {
  schedule: { label: 'Lịch lớp', color: 'blue' },
  coach: { label: 'Huấn luyện', color: 'cyan' },
  membership: { label: 'Gói tập / Thanh toán', color: 'green' },
  system: { label: 'Hệ thống', color: 'default' },
};

const FILTER_OPTIONS = [
  { key: 'ALL', label: 'Tất cả' },
  { key: 'UNREAD', label: 'Chưa đọc' },
  { key: 'schedule', label: 'Lịch lớp' },
  { key: 'coach', label: 'Huấn luyện' },
  { key: 'membership', label: 'Gói tập / Thanh toán' },
  { key: 'system', label: 'Hệ thống' },
];

const SUPPORT_STATUS_META = {
  New: { label: 'Mới gửi', color: 'red' },
  'In Progress': { label: 'Đang xử lý', color: 'gold' },
  Resolved: { label: 'Đã giải quyết', color: 'green' },
  Closed: { label: 'Đã đóng', color: 'default' },
};

const MEMBER_SUPPORT_CATEGORIES = [
  { value: 'Membership', label: 'Gói tập & Bảo lưu' },
  { value: 'Booking', label: 'Lịch lớp học & Đặt chỗ' },
  { value: 'Training', label: 'Huấn luyện & Giáo án' },
  { value: 'Account', label: 'Tài khoản cá nhân' },
  { value: 'Technical', label: 'Tủ đồ / Thiết bị / Kỹ thuật' },
  { value: 'Other', label: 'Phản hồi dịch vụ khác' },
];

export default function MemberNoticesPage() {
  const {
    notifications,
    supportTickets,
    markNotificationRead,
    markAllNotificationsRead,
    createSupportTicket,
    updateSupportTicketStatus,
    replySupportTicket,
    getSupportTicketDetail,
  } = useData();
  const { user } = useAuth();

  const [filterType, setFilterType] = useState('ALL');
  const [keyword, setKeyword] = useState('');
  const [noticePage, setNoticePage] = useState(1);
  const [ticketPage, setTicketPage] = useState(1);
  const [supportModalOpen, setSupportModalOpen] = useState(false);
  const [submittingSupport, setSubmittingSupport] = useState(false);
  const [activeTicket, setActiveTicket] = useState(null);
  const [replyText, setReplyText] = useState('');
  const [sendingReply, setSendingReply] = useState(false);
  const [closingTicketId, setClosingTicketId] = useState(null);
  const [supportForm] = Form.useForm();

  const unreadCount = useMemo(
    () => (notifications || []).filter((n) => !n.read).length,
    [notifications]
  );

  const filteredNotices = useMemo(() => {
    return (notifications || []).filter((n) => {
      if (filterType === 'UNREAD' && n.read) return false;
      if (filterType !== 'ALL' && filterType !== 'UNREAD' && n.type !== filterType) return false;
      if (keyword.trim()) {
        const q = keyword.trim().toLowerCase();
        const hit =
          n.title?.toLowerCase().includes(q) || n.content?.toLowerCase().includes(q);
        if (!hit) return false;
      }
      return true;
    });
  }, [notifications, filterType, keyword]);

  const myTickets = useMemo(() => {
    return (supportTickets || []).filter(
      (t) => !t.memberId || t.memberId === user?.memberId || t.memberId === user?.id
    );
  }, [supportTickets, user]);

  const handleMarkAll = async () => {
    if (await markAllNotificationsRead() === false) return;
    notify.success('Đã đánh dấu toàn bộ thông báo là đã đọc.');
  };

  const handleCreateSupport = async () => {
    try {
      const values = await supportForm.validateFields();
      setSubmittingSupport(true);
      const res = await createSupportTicket(
        {
          memberId: user?.memberId || user?.id,
          memberName: user?.fullName || 'Hội viên',
          phone: user?.phone || '',
          category: values.category,
          title: values.title.trim(),
          description: values.description.trim(),
        },
        user?.fullName || 'Hội viên'
      );
      if (res && res.ok === false) {
        notify.error(res.message || 'Gửi yêu cầu hỗ trợ thất bại.');
        return;
      }
      notify.success('Đã gửi yêu cầu hỗ trợ đến quầy Lễ tân thành công!');
      supportForm.resetFields();
      setSupportModalOpen(false);
    } catch {
      // form validation
    } finally {
      setSubmittingSupport(false);
    }
  };

  const handleOpenThread = async (ticket) => {
    setActiveTicket(ticket);
    setReplyText('');
    const res = await getSupportTicketDetail(ticket.supportRequestId || ticket.id);
    if (res?.ok && res.data) {
      setActiveTicket(res.data);
    }
  };

  const handleCloseTicket = async (ticket) => {
    const ticketId = ticket.supportRequestId || ticket.id;
    setClosingTicketId(ticketId);
    try {
      const res = await updateSupportTicketStatus(ticketId, 'Closed', user?.fullName || 'Hội viên');
      if (res && res.ok === false) {
        notify.error(res.message || 'Đóng phiếu hỗ trợ thất bại.');
        return;
      }
      notify.success(`Đã xác nhận đóng phiếu ${ticket.id}.`);
      if (activeTicket && (activeTicket.supportRequestId === ticketId || activeTicket.id === ticket.id)) {
        setActiveTicket((prev) => (prev ? { ...prev, status: 'Closed' } : prev));
      }
    } finally {
      setClosingTicketId(null);
    }
  };

  const handleSendReply = async () => {
    if (!activeTicket || !replyText.trim()) return;
    setSendingReply(true);
    try {
      const res = await replySupportTicket(
        activeTicket.supportRequestId || activeTicket.id,
        replyText.trim(),
        user?.fullName || 'Hội viên'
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
      notify.success('Đã gửi phản hồi!');
    } finally {
      setSendingReply(false);
    }
  };

  return (
    <div>
      <PageHeader
        title="Thông Báo & Hỗ Trợ"
        subtitle={`Cập nhật lịch học, bài tập từ HLV và gửi yêu cầu hỗ trợ trực tiếp tới Lễ tân (${unreadCount} thông báo chưa đọc)`}
        extra={
          <div className="flex flex-wrap items-center gap-2">
            <Button
              icon={<Plus className="h-4 w-4" />}
              onClick={() => {
                supportForm.resetFields();
                supportForm.setFieldsValue({ category: 'Membership' });
                setSupportModalOpen(true);
              }}
            >
              Gửi yêu cầu hỗ trợ
            </Button>
            <Button
              type="primary"
              icon={<CheckCheck className="h-4 w-4" />}
              disabled={unreadCount === 0}
              onClick={handleMarkAll}
            >
              Đánh dấu tất cả đã đọc
            </Button>
          </div>
        }
      />

      <Tabs
        defaultActiveKey="notices"
        items={[
          {
            key: 'notices',
            label: (
              <span className="inline-flex items-center gap-1.5 font-semibold">
                <Bell className="h-4 w-4" /> Thông báo ({unreadCount} mới)
              </span>
            ),
            children: (
              <>
                <Card className="mb-5 rounded-xl">
                  <div className="flex flex-col gap-3">
                    <Input
                      allowClear
                      prefix={<Search className="h-4 w-4 text-[#9CA3AF]" />}
                      placeholder="Tìm theo tiêu đề hoặc nội dung thông báo..."
                      value={keyword}
                      onChange={(e) => setKeyword(e.target.value)}
                    />
                    <div className="flex flex-wrap gap-2">
                      {FILTER_OPTIONS.map((opt) => {
                        const active = filterType === opt.key;
                        return (
                          <button
                            key={opt.key}
                            type="button"
                            onClick={() => setFilterType(opt.key)}
                            className={`rounded-lg border px-3 py-1.5 text-xs font-semibold transition ${
                              active
                                ? 'border-[#0F766E] bg-[#0F766E] text-white dark:border-[#2DD4BF] dark:bg-[#2DD4BF] dark:text-[#080B12]'
                                : 'border-[#E5E7EB] bg-white text-[#4B5563] hover:border-[#0F766E] dark:border-[#242938] dark:bg-[#141822] dark:text-[#9CA3AF] dark:hover:border-[#2DD4BF]'
                            }`}
                          >
                            {opt.label}
                            {opt.key === 'UNREAD' ? ` (${unreadCount})` : ''}
                          </button>
                        );
                      })}
                    </div>
                  </div>
                </Card>

                {filteredNotices.length === 0 ? (
                  <Card className="rounded-xl py-10">
                    <Empty description="Không có thông báo nào phù hợp bộ lọc." />
                  </Card>
                ) : (
                  <>
                    <div className="space-y-3">
                      {filteredNotices
                        .slice(
                          (Math.min(noticePage, Math.max(1, Math.ceil(filteredNotices.length / 6))) - 1) * 6,
                          Math.min(noticePage, Math.max(1, Math.ceil(filteredNotices.length / 6))) * 6
                        )
                        .map((item) => {
                      const meta = TYPE_META[item.type] || TYPE_META.system;
                      return (
                        <div
                          key={item.id}
                          role="button"
                          tabIndex={0}
                          onClick={() => !item.read && markNotificationRead(item.id)}
                          onKeyDown={(e) => {
                            if ((e.key === 'Enter' || e.key === ' ') && !item.read) {
                              e.preventDefault();
                              markNotificationRead(item.id);
                            }
                          }}
                          className={`flex flex-col justify-between gap-3 rounded-xl border p-4 transition sm:flex-row sm:items-start ${
                            item.read
                              ? 'border-[#E5E7EB] bg-white dark:border-[#242938] dark:bg-[#11141B]'
                              : 'cursor-pointer border-[#99F6E4] bg-[#F0FDF9] hover:border-[#0F766E] dark:border-[#134E4A] dark:bg-[#0F766E]/15'
                          }`}
                        >
                          <div className="min-w-0 flex-1">
                            <div className="flex flex-wrap items-center gap-2">
                              {!item.read && (
                                <span className="h-2 w-2 rounded-full bg-[#0F766E] dark:bg-[#2DD4BF]" />
                              )}
                              <Tag color={meta.color} className="m-0 font-semibold">
                                {meta.label}
                              </Tag>
                              <span className="text-xs text-[#6B7280] dark:text-[#9CA3AF]">
                                {item.time}
                              </span>
                            </div>
                            <h4 className="mt-2 text-sm font-bold text-[#111827] dark:text-white">
                              {item.title}
                            </h4>
                            <p className="mt-1 text-xs leading-relaxed text-[#4B5563] dark:text-[#D1D5DB]">
                              {item.content}
                            </p>
                          </div>

                          <div className="flex shrink-0 items-center gap-2">
                            {item.read ? (
                              <span className="inline-flex items-center gap-1 text-xs text-[#9CA3AF]">
                                <Bell className="h-3.5 w-3.5" /> Đã đọc
                              </span>
                            ) : (
                              <Button
                                size="small"
                                type="primary"
                                ghost
                                onClick={(e) => {
                                  e.stopPropagation();
                                  markNotificationRead(item.id);
                                }}
                              >
                                Đánh dấu đã đọc
                              </Button>
                            )}
                          </div>
                        </div>
                      );
                    })}
                    </div>
                    <Pagination
                      simple
                      current={Math.min(noticePage, Math.max(1, Math.ceil(filteredNotices.length / 6)))}
                      pageSize={6}
                      total={filteredNotices.length}
                      showSizeChanger={false}
                      onChange={setNoticePage}
                    />
                  </>
                )}
              </>
            ),
          },
          {
            key: 'support',
            label: (
              <span className="inline-flex items-center gap-1.5 font-semibold">
                <Headphones className="h-4 w-4" /> Yêu cầu hỗ trợ của tôi ({myTickets.length})
              </span>
            ),
            children:
              myTickets.length === 0 ? (
                <Card className="rounded-xl py-10">
                  <Empty description="Bạn chưa gửi yêu cầu hỗ trợ nào.">
                    <Button
                      type="primary"
                      icon={<Plus className="h-4 w-4" />}
                      onClick={() => {
                        supportForm.resetFields();
                        supportForm.setFieldsValue({ category: 'Membership' });
                        setSupportModalOpen(true);
                      }}
                    >
                      Gửi yêu cầu đầu tiên
                    </Button>
                  </Empty>
                </Card>
              ) : (
                <>
                  <div className="space-y-3">
                    {myTickets
                      .slice(
                        (Math.min(ticketPage, Math.max(1, Math.ceil(myTickets.length / 6))) - 1) * 6,
                        Math.min(ticketPage, Math.max(1, Math.ceil(myTickets.length / 6))) * 6
                      )
                      .map((ticket) => {
                    const meta = SUPPORT_STATUS_META[ticket.status] || SUPPORT_STATUS_META.New;
                    return (
                      <Card key={ticket.id} className="rounded-xl">
                        <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-start">
                          <div className="min-w-0 flex-1">
                            <div className="flex flex-wrap items-center gap-2">
                              <span className="font-mono text-xs font-bold text-[#0F766E] dark:text-[#2DD4BF]">
                                {ticket.id}
                              </span>
                              <Tag color={meta.color} className="m-0 font-semibold">
                                {meta.label}
                              </Tag>
                              <Tag className="m-0">{ticket.category}</Tag>
                            </div>
                            <h4 className="mt-2 text-sm font-bold text-[#111827] dark:text-white">
                              {ticket.title || ticket.subject}
                            </h4>
                            <p className="mt-1 text-xs leading-relaxed text-[#4B5563] dark:text-[#D1D5DB]">
                              {ticket.description || ticket.detail}
                            </p>
                            <p className="mt-2 text-[11px] text-[#6B7280] dark:text-[#9CA3AF]">
                              Gửi lúc {ticket.createdAt} · Phụ trách: {ticket.handledBy || 'Lễ tân'}
                            </p>
                          </div>
                          <div className="flex shrink-0 flex-wrap items-center gap-2">
                            <Button
                              size="small"
                              icon={<MessageSquare className="h-3.5 w-3.5" />}
                              onClick={() => handleOpenThread(ticket)}
                            >
                              Hội thoại ({ticket.replyCount || ticket.replies?.length || 0})
                            </Button>
                            {ticket.status === 'Resolved' && (
                              <Popconfirm
                                title="Xác nhận đã hài lòng và đóng phiếu hỗ trợ này?"
                                onConfirm={() => handleCloseTicket(ticket)}
                                okText="Đóng phiếu"
                                cancelText="Hủy"
                              >
                                <Button
                                  size="small"
                                  type="primary"
                                  loading={closingTicketId === (ticket.supportRequestId || ticket.id)}
                                  icon={<CheckCircle2 className="h-3.5 w-3.5" />}
                                >
                                  Xác nhận đóng phiếu
                                </Button>
                              </Popconfirm>
                            )}
                          </div>
                        </div>
                      </Card>
                    );
                  })}
                  </div>
                  <Pagination
                    simple
                    current={Math.min(ticketPage, Math.max(1, Math.ceil(myTickets.length / 6)))}
                    pageSize={6}
                    total={myTickets.length}
                    showSizeChanger={false}
                    onChange={setTicketPage}
                  />
                </>
              ),
          },
        ]}
      />

      {/* Modal Member gửi yêu cầu hỗ trợ lên BE */}
      <Modal
        open={supportModalOpen}
        onCancel={() => setSupportModalOpen(false)}
        onOk={handleCreateSupport}
        confirmLoading={submittingSupport}
        title="Gửi yêu cầu hỗ trợ tới Lễ tân"
        okText="Gửi yêu cầu"
        cancelText="Hủy"
      >
        <Form form={supportForm} layout="vertical" requiredMark={false}>
          <Form.Item
            name="category"
            label="Danh mục hỗ trợ"
            rules={[{ required: true, message: 'Vui lòng chọn danh mục' }]}
          >
            <Select options={MEMBER_SUPPORT_CATEGORIES} />
          </Form.Item>
          <Form.Item
            name="title"
            label="Tiêu đề (tối thiểu 5 ký tự)"
            rules={[
              { required: true, message: 'Vui lòng nhập tiêu đề' },
              { min: 5, message: 'Tiêu đề cần tối thiểu 5 ký tự' },
            ]}
          >
            <Input placeholder="VD: Hỗ trợ đổi khung giờ lớp Yoga sáng..." />
          </Form.Item>
          <Form.Item
            name="description"
            label="Nội dung chi tiết (tối thiểu 10 ký tự)"
            rules={[
              { required: true, message: 'Vui lòng nhập nội dung chi tiết' },
              { min: 10, message: 'Nội dung cần tối thiểu 10 ký tự' },
            ]}
          >
            <Input.TextArea rows={4} placeholder="Mô tả chi tiết vấn đề bạn cần trung tâm hỗ trợ..." />
          </Form.Item>
        </Form>
      </Modal>

      {/* Drawer xem & phản hồi hội thoại */}
      <Drawer
        open={Boolean(activeTicket)}
        onClose={() => setActiveTicket(null)}
        title={activeTicket ? `Hội thoại phiếu ${activeTicket.id}` : 'Chi tiết yêu cầu'}
        width={460}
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
                  Gửi lúc {activeTicket.createdAt}
                </p>
              </div>
              <div className="space-y-2.5">
                {(activeTicket.replies || []).length === 0 ? (
                  <p className="py-4 text-center text-xs text-[#9CA3AF]">
                    Lễ tân sẽ phản hồi yêu cầu của bạn sớm nhất có thể.
                  </p>
                ) : (
                  (activeTicket.replies || []).map((rp) => (
                    <div
                      key={rp.id}
                      className={`rounded-xl border p-3 text-xs ${
                        rp.senderKind === 'Member'
                          ? 'border-[#99F6E4] bg-[#F0FDF9] dark:border-[#134E4A] dark:bg-[#0F766E]/15'
                          : 'border-[#E5E7EB] bg-white dark:border-[#242938] dark:bg-[#11141B]'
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
                  placeholder="Nhập thêm thông tin phản hồi tới Lễ tân..."
                />
                <div className="mt-2.5 flex flex-wrap items-center justify-between gap-2">
                  {activeTicket.status === 'Resolved' ? (
                    <Popconfirm
                      title="Xác nhận đóng phiếu hỗ trợ này?"
                      onConfirm={() => handleCloseTicket(activeTicket)}
                      okText="Đóng phiếu"
                      cancelText="Hủy"
                    >
                      <Button
                        loading={closingTicketId === (activeTicket.supportRequestId || activeTicket.id)}
                        icon={<CheckCircle2 className="h-3.5 w-3.5" />}
                      >
                        Xác nhận đóng phiếu
                      </Button>
                    </Popconfirm>
                  ) : (
                    <span />
                  )}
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
    </div>
  );
}
