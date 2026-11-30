import { Navigate, Route, Routes } from 'react-router-dom';
import MainLayout from '@/layouts/MainLayout';
import ProtectedRoute from '@/components/common/ProtectedRoute';
import ModulePlaceholder from '@/components/common/ModulePlaceholder';
import { ROLES } from '@/constants/roles';

import LandingPage from '@/pages/public/LandingPage';
import { ForbiddenPage, NotFoundPage } from '@/pages/public/ErrorPages';
import LoginPage from '@/pages/auth/LoginPage';
import ManagerDashboardPage from '@/pages/manager/ManagerDashboardPage';

export default function AppRoutes() {
  return (
    <Routes>
      {/* Public & Auth Routes (FE2 sẽ mở rộng thêm Register, ForgotPassword) */}
      <Route path="/" element={<LandingPage />} />
      <Route path="/login" element={<LoginPage />} />
      <Route path="/403" element={<ForbiddenPage />} />

      {/* Authenticated Area */}
      <Route
        element={
          <ProtectedRoute>
            <MainLayout />
          </ProtectedRoute>
        }
      >
        {/* Shared Profile (FE2) */}
        <Route
          path="/profile"
          element={
            <ModulePlaceholder
              title="Hồ sơ cá nhân & Đổi mật khẩu"
              subtitle="Cập nhật thông tin tài khoản cho cả 4 vai trò"
              owner="FE2"
              flow="Flow 1 (Required)"
              deadline="Ngày 3–4"
              tasks={[
                'Xem và cập nhật họ tên, số điện thoại, ảnh đại diện, mục tiêu tập luyện',
                'Đổi mật khẩu tài khoản có xác thực mật khẩu cũ',
              ]}
            />
          }
        />

        {/* Payment & Invoice (FE1 - dùng chung Manager, Receptionist, Member) */}
        <Route
          path="/payment/transactions"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER, ROLES.RECEPTIONIST, ROLES.MEMBER]}>
              <ModulePlaceholder
                title="Thanh toán & In hóa đơn"
                subtitle="Ghi nhận thanh toán, lịch sử giao dịch và in/xuất hóa đơn PDF"
                owner="FE1"
                flow="Flow 3 (Required)"
                deadline="Ngày 8–9"
                tasks={[
                  'Ghi nhận khoản thanh toán tại quầy (Tiền mặt / Chuyển khoản / Thẻ)',
                  'Xem danh sách & lọc lịch sử giao dịch theo ngày/trạng thái',
                  'Xem chi tiết hóa đơn & In / Xuất PDF hóa đơn chuẩn',
                ]}
              />
            </ProtectedRoute>
          }
        />

        {/* ==================== CENTER MANAGER ROUTES (FE1) ==================== */}
        <Route
          path="/manager/dashboard"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER]}>
              <ManagerDashboardPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/users"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER]}>
              <ModulePlaceholder
                title="Quản lý Thành viên, HLV & Nhân viên"
                subtitle="Danh sách, tìm kiếm, thêm mới, chỉnh sửa và khóa/mở tài khoản"
                owner="FE1"
                flow="Flow 1 (Required)"
                deadline="Ngày 3–4"
                tasks={[
                  'Quản lý danh sách Thành viên, Huấn luyện viên và Nhân viên lễ tân',
                  'Tìm kiếm, lọc theo vai trò và trạng thái tài khoản',
                  'Thêm mới, cập nhật thông tin, khóa/mở khóa tài khoản',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/packages"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER]}>
              <ModulePlaceholder
                title="Quản lý Gói thành viên & Học phí"
                subtitle="Thiết lập gói tập, giá học phí, thời hạn sử dụng và quyền lợi"
                owner="FE1"
                flow="Flow 1 (Required)"
                deadline="Ngày 3–4"
                tasks={[
                  'CRUD gói thành viên (tên gói, học phí, số ngày sử dụng, giới hạn lớp)',
                  'Bật/tắt trạng thái mở bán gói tập',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/classes"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER]}>
              <ModulePlaceholder
                title="Quản lý Lớp học, Bộ môn, Phòng tập & Lịch"
                subtitle="Thiết lập lớp học, phòng tập, lịch hoạt động và phân công HLV"
                owner="FE1"
                flow="Flow 2 (Required)"
                deadline="Ngày 5–7"
                tasks={[
                  'Quản lý danh mục Bộ môn và Phòng tập (sức chứa, trạng thái)',
                  'Tạo/sửa Lớp học & Lịch hoạt động theo tuần',
                  'Phân công Huấn luyện viên phụ trách từng lớp (cảnh báo trùng lịch)',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/roles"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER]}>
              <ModulePlaceholder
                title="Phân quyền truy cập hệ thống"
                subtitle="Ma trận phân quyền cho Manager, Coach, Receptionist, Member"
                owner="FE1"
                flow="Flow 1 (Required)"
                deadline="Ngày 3–4"
                tasks={[
                  'Hiển thị ma trận quyền truy cập theo từng vai trò và module',
                  'Cập nhật quyền truy cập và lưu xuống hệ thống',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/audit-logs"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER]}>
              <ModulePlaceholder
                title="Lịch sử thao tác hệ thống (Audit Logs)"
                subtitle="Theo dõi các hành động quan trọng trên hệ thống"
                owner="FE1"
                flow="Flow 1 (Required)"
                deadline="Ngày 3–4"
                tasks={[
                  'Xem danh sách lịch sử thao tác theo thời gian, người thực hiện, module',
                  'Tìm kiếm và lọc theo khoảng ngày',
                ]}
              />
            </ProtectedRoute>
          }
        />

        {/* ==================== COACH ROUTES (FE1) ==================== */}
        <Route
          path="/coach/schedule"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <ModulePlaceholder
                title="Lịch dạy & Lớp phụ trách"
                subtitle="Xem lịch giảng dạy theo tuần và danh sách học viên trong lớp"
                owner="FE1"
                flow="Flow 2 & 4"
                deadline="Ngày 13–14"
                tasks={[
                  'Xem lịch dạy theo tuần/ngày của bản thân',
                  'Xem danh sách học viên đã đăng ký từng lớp phụ trách',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/coach/students"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <ModulePlaceholder
                title="Học viên & Mục tiêu tập luyện"
                subtitle="Theo dõi thông tin cơ bản và mục tiêu của từng học viên"
                owner="FE1"
                flow="Flow 4 (Optional)"
                deadline="Ngày 13–14"
                tasks={[
                  'Xem hồ sơ cơ bản, thể trạng và mục tiêu tập luyện từng học viên',
                  'Gửi thông báo hoặc bài tập về nhà cho học viên',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/coach/plans"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <ModulePlaceholder
                title="Kế hoạch tập luyện"
                subtitle="Tạo và cập nhật lộ trình tập cho cá nhân hoặc cả lớp"
                owner="FE1"
                flow="Flow 4 (Optional)"
                deadline="Ngày 15–16"
                tasks={[
                  'Tạo kế hoạch tập luyện chi tiết theo buổi/tuần cho cá nhân hoặc cả lớp',
                  'Chỉnh sửa, nhân bản và gán kế hoạch cho học viên',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/coach/attendance"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <ModulePlaceholder
                title="Điểm danh học viên trong buổi tập"
                subtitle="Ghi nhận tình trạng có mặt/vắng mặt từng buổi dạy"
                owner="FE1"
                flow="Flow 4 (Optional)"
                deadline="Ngày 13–14"
                tasks={[
                  'Chọn buổi học và tick nhanh Có mặt / Vắng / Đi muộn',
                  'Lưu danh sách điểm danh và xem thống kê chuyên cần',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/coach/results"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <ModulePlaceholder
                title="Kết quả tập luyện & Đánh giá tiến độ"
                subtitle="Ghi nhận kết quả sau mỗi buổi và gửi nhận xét cho học viên"
                owner="FE1"
                flow="Flow 4 (Optional)"
                deadline="Ngày 15–16"
                tasks={[
                  'Ghi nhận kết quả buổi tập (chỉ số, hoàn thành bài tập)',
                  'Đánh giá tiến độ, ghi nhận xét và giao bài tập về nhà',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/coach/ai-recommend"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <ModulePlaceholder
                title="AI Gợi ý bài tập cho học viên"
                subtitle="Tạo lộ trình bài tập tự động theo mục tiêu, trình độ và lịch sử tập"
                owner="FE1"
                flow="Flow 5 (Optional)"
                deadline="Ngày 17–18"
                tasks={[
                  'Chọn học viên hoặc nhập mục tiêu, trình độ, lịch sử tập luyện',
                  'Gọi API AI gợi ý bài tập chi tiết',
                  'Áp dụng ngay gợi ý vào Kế hoạch tập luyện chỉ với 1 click',
                ]}
              />
            </ProtectedRoute>
          }
        />

        {/* ==================== MEMBER ROUTES (FE1 + FE2) ==================== */}
        <Route
          path="/member/schedule"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <ModulePlaceholder
                title="Lịch tập cá nhân & Thông tin HLV"
                subtitle="Theo dõi các lớp đã đăng ký và chi tiết huấn luyện viên"
                owner="FE1"
                flow="Flow 2 (Required)"
                deadline="Ngày 5–7"
                tasks={[
                  'Xem lịch tập cá nhân dạng lịch tuần (Weekly Calendar)',
                  'Xem hồ sơ huấn luyện viên phụ trách lớp',
                  'Hủy đăng ký lớp khi có việc bận (đúng quy định thời gian)',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/member/classes"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <ModulePlaceholder
                title="Danh sách lớp học & Đăng ký lớp"
                subtitle="Tìm kiếm bộ môn, xem lịch mở lớp và đặt chỗ trực tuyến"
                owner="FE1"
                flow="Flow 2 (Required)"
                deadline="Ngày 5–7"
                tasks={[
                  'Lọc lớp học theo bộ môn, huấn luyện viên, khung giờ',
                  'Xem số chỗ còn trống và đăng ký / hủy đăng ký lớp học',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/member/packages"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <ModulePlaceholder
                title="Gói thành viên & Gia hạn gói tập"
                subtitle="Xem trạng thái gói hiện tại, chọn gói mới hoặc gia hạn"
                owner="FE2"
                flow="Flow 1 (Required)"
                deadline="Ngày 5–7"
                tasks={[
                  'Hiển thị gói thành viên hiện tại và ngày hết hạn',
                  'Xem danh sách các gói thành viên, so sánh quyền lợi',
                  'Đăng ký gói mới hoặc gia hạn gói tập',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/member/training"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <ModulePlaceholder
                title="Kế hoạch tập, Điểm danh & Kết quả"
                subtitle="Xem lộ trình từ HLV, lịch sử điểm danh và nhận xét tiến độ"
                owner="FE2"
                flow="Flow 4 (Optional)"
                deadline="Ngày 15–16"
                tasks={[
                  'Xem kế hoạch tập luyện được HLV giao và nhận xét mới nhất',
                  'Xem lịch sử điểm danh và kết quả sau từng buổi tập',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/member/notices"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <ModulePlaceholder
                title="Trung tâm thông báo"
                subtitle="Thông báo lịch học, thay đổi lịch và nhắc gia hạn gói tập"
                owner="FE2"
                flow="Flow 2 (Required)"
                deadline="Ngày 8–9"
                tasks={[
                  'Hiển thị danh sách thông báo theo thời gian (chưa đọc / đã đọc)',
                  'Đánh dấu đã đọc và lọc theo loại thông báo',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/member/ai-assistant"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <ModulePlaceholder
                title="Trợ lý AI SportHub"
                subtitle="Đặt câu hỏi về lịch tập, bài tập và các dịch vụ của trung tâm"
                owner="FE1"
                flow="Flow 6 (Optional)"
                deadline="Ngày 17–18"
                tasks={[
                  'Giao diện chat trực quan có câu hỏi gợi ý sẵn (Quick prompts)',
                  'Gửi câu hỏi tới AI về lịch tập, bài tập hoặc dịch vụ trung tâm',
                  'Hiển thị câu trả lời định dạng Markdown rõ ràng',
                ]}
              />
            </ProtectedRoute>
          }
        />

        {/* ==================== RECEPTIONIST ROUTES (FE2) ==================== */}
        <Route
          path="/receptionist/members"
          element={
            <ProtectedRoute allowedRoles={[ROLES.RECEPTIONIST]}>
              <ModulePlaceholder
                title="Quản lý & Đăng ký hội viên tại quầy"
                subtitle="Tra cứu thông tin, kiểm tra hạn gói, đăng ký mới và gia hạn gói tập"
                owner="FE2"
                flow="Flow 1 (Required)"
                deadline="Ngày 5–7"
                tasks={[
                  'Tìm kiếm và xem nhanh thông tin thành viên theo tên / SĐT / email',
                  'Kiểm tra trạng thái gói tập và ngày hết hạn sử dụng',
                  'Đăng ký thành viên mới tại quầy',
                  'Hỗ trợ đăng ký / gia hạn gói thành viên tại quầy',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/receptionist/checkin"
          element={
            <ProtectedRoute allowedRoles={[ROLES.RECEPTIONIST]}>
              <ModulePlaceholder
                title="Điểm danh (Check-in) thành viên tại quầy"
                subtitle="Xác nhận thành viên đến tập và kiểm tra gói tập hợp lệ"
                owner="FE2"
                flow="Flow 4 (Optional)"
                deadline="Ngày 13–14"
                tasks={[
                  'Tìm nhanh thành viên theo SĐT/mã thẻ để Check-in',
                  'Hiển thị cảnh báo rõ nếu gói tập đã hết hạn',
                  'Xem danh sách thành viên đã check-in trong ngày',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/receptionist/booking"
          element={
            <ProtectedRoute allowedRoles={[ROLES.RECEPTIONIST]}>
              <ModulePlaceholder
                title="Hỗ trợ Đăng ký / Hủy lớp cho thành viên"
                subtitle="Thao tác đặt chỗ hoặc hủy lớp thay thành viên tại quầy"
                owner="FE2"
                flow="Flow 2 (Required)"
                deadline="Ngày 8–9"
                tasks={[
                  'Chọn thành viên và chọn lớp học còn chỗ để đăng ký hộ',
                  'Hỗ trợ hủy lớp học đã đăng ký cho thành viên',
                ]}
              />
            </ProtectedRoute>
          }
        />
        <Route
          path="/receptionist/support"
          element={
            <ProtectedRoute allowedRoles={[ROLES.RECEPTIONIST]}>
              <ModulePlaceholder
                title="Tiếp nhận yêu cầu hỗ trợ thành viên"
                subtitle="Ghi nhận, phân loại và theo dõi xử lý phản hồi/hỗ trợ"
                owner="FE2"
                flow="Flow 2 (Required)"
                deadline="Ngày 8–9"
                tasks={[
                  'Tạo phiếu yêu cầu hỗ trợ mới cho thành viên',
                  'Cập nhật trạng thái xử lý (Mới / Đang xử lý / Đã xong)',
                ]}
              />
            </ProtectedRoute>
          }
        />
      </Route>

      <Route path="/404" element={<NotFoundPage />} />
      <Route path="*" element={<Navigate to="/404" replace />} />
    </Routes>
  );
}
