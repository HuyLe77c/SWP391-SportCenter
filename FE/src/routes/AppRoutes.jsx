import { Navigate, Route, Routes } from 'react-router-dom';
import MainLayout from '@/layouts/MainLayout';
import ProtectedRoute from '@/components/common/ProtectedRoute';
import ModulePlaceholder from '@/components/common/ModulePlaceholder';
import { ROLES } from '@/constants/roles';

import LandingPage from '@/pages/public/LandingPage';
import { ForbiddenPage, NotFoundPage } from '@/pages/public/ErrorPages';
import LoginPage from '@/pages/auth/LoginPage';

// Main Flow 1, 2, 3 (FE1 - Đã hoàn thiện)
import ManagerDashboardPage from '@/pages/manager/ManagerDashboardPage';
import ManagerUsersPage from '@/pages/manager/ManagerUsersPage';
import ManagerPackagesPage from '@/pages/manager/ManagerPackagesPage';
import ManagerClassesPage from '@/pages/manager/ManagerClassesPage';
import ManagerRolesPage from '@/pages/manager/ManagerRolesPage';
import ManagerAuditLogsPage from '@/pages/manager/ManagerAuditLogsPage';
import MemberClassesPage from '@/pages/member/MemberClassesPage';
import MemberSchedulePage from '@/pages/member/MemberSchedulePage';
import PaymentTransactionsPage from '@/pages/payment/PaymentTransactionsPage';

// Flow 4 & 5: Coach Portal (FE1 - Đã hoàn thiện đủ 8 chức năng)
import CoachSchedulePage from '@/pages/coach/CoachSchedulePage';
import CoachStudentsPage from '@/pages/coach/CoachStudentsPage';
import CoachPlansPage from '@/pages/coach/CoachPlansPage';
import CoachAttendancePage from '@/pages/coach/CoachAttendancePage';
import CoachResultsPage from '@/pages/coach/CoachResultsPage';
import CoachAiRecommendPage from '@/pages/coach/CoachAiRecommendPage';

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

        {/* Payment & Invoice (FE1 - Flow 3 Required) */}
        <Route
          path="/payment/transactions"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER, ROLES.RECEPTIONIST, ROLES.MEMBER]}>
              <PaymentTransactionsPage />
            </ProtectedRoute>
          }
        />

        {/* ==================== CENTER MANAGER ROUTES (FE1 - Flow 1, 2, 3 Required) ==================== */}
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
              <ManagerUsersPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/packages"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER]}>
              <ManagerPackagesPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/classes"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER]}>
              <ManagerClassesPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/roles"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER]}>
              <ManagerRolesPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/manager/audit-logs"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MANAGER]}>
              <ManagerAuditLogsPage />
            </ProtectedRoute>
          }
        />

        {/* ==================== COACH ROUTES (FE1 - Đủ 8 chức năng Flow 4 & 5) ==================== */}
        <Route
          path="/coach/schedule"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <CoachSchedulePage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/coach/students"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <CoachStudentsPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/coach/plans"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <CoachPlansPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/coach/attendance"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <CoachAttendancePage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/coach/results"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <CoachResultsPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/coach/ai-recommend"
          element={
            <ProtectedRoute allowedRoles={[ROLES.COACH]}>
              <CoachAiRecommendPage />
            </ProtectedRoute>
          }
        />

        {/* ==================== MEMBER ROUTES (FE1 Main Flow 2 + FE2) ==================== */}
        <Route
          path="/member/schedule"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <MemberSchedulePage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/member/classes"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <MemberClassesPage />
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
