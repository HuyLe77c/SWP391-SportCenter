import { useEffect, useState } from 'react';
import { Alert, Button, Card, Checkbox, Space, Table, Tabs, Tag } from 'antd';
import { RotateCcw, Save, ShieldCheck } from 'lucide-react';
import PageHeader from '@/components/common/PageHeader';
import { useData } from '@/contexts/DataContext';
import { useAuth } from '@/contexts/AuthContext';
import { ROLES, ROLE_META } from '@/constants/roles';
import { notify } from '@/utils/notify';

const MODULES = [
  { key: 'users', name: 'Quản lý Thành viên & Nhân sự', desc: 'Xem, tạo, cập nhật và khóa tài khoản' },
  { key: 'packages', name: 'Gói thành viên & Học phí', desc: 'Quản lý gói tập, đăng ký & gia hạn gói cho hội viên' },
  { key: 'classes', name: 'Lớp học, Phòng tập & Lịch', desc: 'Quản lý bộ môn, lớp học, buổi học và phân công HLV' },
  { key: 'operations', name: 'Vận hành Đặt lớp, Check-in & Hỗ trợ', desc: 'Đặt/hủy lớp, check-in tại quầy, điểm danh và hỗ trợ hội viên' },
  { key: 'coach', name: 'Không gian Huấn luyện viên', desc: 'Quản lý giáo án tập luyện, đánh giá và kết quả buổi tập' },
  { key: 'payments', name: 'Thanh toán & Hóa đơn', desc: 'Ghi nhận thanh toán, xác nhận thu tiền và in hóa đơn' },
  { key: 'reports', name: 'Báo cáo & Thống kê', desc: 'Xem doanh thu, tăng trưởng hội viên, xuất CSV' },
  { key: 'roles', name: 'Phân quyền hệ thống', desc: 'Chỉnh sửa ma trận phân quyền vai trò' },
  { key: 'audit', name: 'Lịch sử thao tác (Audit Logs)', desc: 'Theo dõi nhật ký hoạt động hệ thống' },
];

export default function ManagerRolesPage() {
  const { rolePermissions, saveRolePermissions, resetRolePermissions } = useData();
  const { user } = useAuth();

  // Mở mặc định tab đầu tiên (Manager) để thanh tab luôn căn trái gọn gàng
  const [selectedRole, setSelectedRole] = useState(ROLES.MANAGER);
  const [draft, setDraft] = useState(rolePermissions);
  const [dirty, setDirty] = useState(false);

  useEffect(() => {
    setDraft(rolePermissions);
  }, [rolePermissions]);

  const isManagerLocked = selectedRole === ROLES.MANAGER;

  const togglePerm = (moduleKey, action) => {
    if (isManagerLocked) return;
    setDraft((prev) => ({
      ...prev,
      [selectedRole]: {
        ...prev[selectedRole],
        [moduleKey]: {
          ...prev[selectedRole]?.[moduleKey],
          [action]: !prev[selectedRole]?.[moduleKey]?.[action],
        },
      },
    }));
    setDirty(true);
  };

  const handleSave = async () => {
    const res = await saveRolePermissions(draft, `${user?.fullName} (${user?.role})`, selectedRole);
    if (res && !res.ok) {
      notify.error(res.message || 'Lưu phân quyền thất bại.');
      return;
    }
    setDirty(false);
    notify.success(`Đã lưu cấu hình phân quyền cho vai trò ${ROLE_META[selectedRole].label}!`);
  };

  const handleReset = async () => {
    const res = await resetRolePermissions(`${user?.fullName} (${user?.role})`);
    if (res && !res.ok) {
      notify.error(res.message || 'Khôi phục phân quyền mặc định thất bại.');
      return;
    }
    setDirty(false);
    notify.info('Đã khôi phục cấu hình phân quyền mặc định.');
  };

  const roleData = MODULES.map((m) => ({
    ...m,
    ...(draft[selectedRole]?.[m.key] || { view: false, create: false, edit: false, delete: false }),
  }));

  const makeCheckCol = (title, field) => ({
    title,
    dataIndex: field,
    key: field,
    align: 'center',
    width: 105,
    render: (checked, record) => (
      <Checkbox
        checked={Boolean(checked)}
        disabled={isManagerLocked}
        onChange={() => togglePerm(record.key, field)}
      />
    ),
  });

  const columns = [
    {
      title: 'Phân hệ chức năng',
      dataIndex: 'name',
      key: 'name',
      render: (name, record) => (
        <div>
          <p className="font-semibold text-slate-900">{name}</p>
          <p className="text-xs text-slate-500">{record.desc}</p>
        </div>
      ),
    },
    makeCheckCol('Xem', 'view'),
    makeCheckCol('Thêm mới', 'create'),
    makeCheckCol('Chỉnh sửa', 'edit'),
    makeCheckCol('Xóa / Hủy', 'delete'),
  ];

  return (
    <div>
      <PageHeader
        title="Phân quyền truy cập hệ thống"
        subtitle="Thiết lập chi tiết quyền hạn cho từng vai trò — thay đổi có hiệu lực trực tiếp lên menu vai trò tương ứng"
        extra={
          <Space>
            <Button icon={<RotateCcw className="h-4 w-4" />} onClick={handleReset}>
              Khôi phục mặc định
            </Button>
            <Button
              type="primary"
              icon={<Save className="h-4 w-4" />}
              disabled={!dirty}
              onClick={handleSave}
            >
              Lưu phân quyền
            </Button>
          </Space>
        }
      />

      <Card className="rounded-2xl border-slate-200/80 shadow-sm">
        <Tabs
          activeKey={selectedRole}
          onChange={setSelectedRole}
          items={Object.values(ROLES).map((r) => ({
            key: r,
            label: (
              <span className="flex items-center gap-1.5 font-medium">
                <ShieldCheck className="h-4 w-4" />
                {ROLE_META[r].label}
                {r === ROLES.MANAGER && <Tag color="geekblue" className="mr-0">Toàn quyền</Tag>}
              </span>
            ),
          }))}
        />

        {isManagerLocked ? (
          <Alert
            type="info"
            showIcon
            className="mb-4 rounded-xl"
            message="Vai trò Quản lý Trung tâm (Manager) được bảo vệ mặc định toàn quyền để tránh khóa quyền quản trị hệ thống."
          />
        ) : (
          <Alert
            type="success"
            showIcon
            className="mb-4 rounded-xl"
            message={`Đang chỉnh sửa quyền cho ${ROLE_META[selectedRole].label}. Bỏ tick cột "Xem" và bấm Lưu sẽ tự động ẩn phân hệ tương ứng khỏi menu của vai trò này.`}
          />
        )}

        <Table
          rowKey="key"
          columns={columns}
          dataSource={roleData}
          pagination={false}
          scroll={{ x: 'max-content' }}
        />
      </Card>
    </div>
  );
}
