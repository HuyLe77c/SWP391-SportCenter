import { Navigate, Route, Routes } from 'react-router-dom';
import MainLayout from '@/layouts/MainLayout';
import ProtectedRoute from '@/components/common/ProtectedRoute';
import { ROLES } from '@/constants/roles';
import ProfilePage from '@/pages/profile/ProfilePage';

import LandingPage from '@/pages/public/LandingPage';
import { ForbiddenPage, NotFoundPage } from '@/pages/public/ErrorPages';
import LoginPage from '@/pages/auth/LoginPage';
import RegisterPage from '@/pages/auth/RegisterPage';
import ForgotPasswordPage from '@/pages/auth/ForgotPasswordPage';
import ResetPasswordPage from '@/pages/auth/ResetPasswordPage';

// Main Flow 1, 2, 3 (FE1 - Đã hoàn thiện)
import ManagerDashboardPage from '@/pages/manager/ManagerDashboardPage';
import ManagerUsersPage from '@/pages/manager/ManagerUsersPage';
import ManagerPackagesPage from '@/pages/manager/ManagerPackagesPage';
import ManagerClassesPage from '@/pages/manager/ManagerClassesPage';
import ManagerRolesPage from '@/pages/manager/ManagerRolesPage';
import ManagerAuditLogsPage from '@/pages/manager/ManagerAuditLogsPage';
import MemberClassesPage from '@/pages/member/MemberClassesPage';
import MemberSchedulePage from '@/pages/member/MemberSchedulePage';
import MemberAiAssistantPage from '@/pages/member/MemberAiAssistantPage';
import PaymentTransactionsPage from '@/pages/payment/PaymentTransactionsPage';

// Flow 4 & 5: Coach Portal (FE1 - Đã hoàn thiện đủ 8 chức năng)
import CoachSchedulePage from '@/pages/coach/CoachSchedulePage';
import CoachStudentsPage from '@/pages/coach/CoachStudentsPage';
import CoachPlansPage from '@/pages/coach/CoachPlansPage';
import CoachAttendancePage from '@/pages/coach/CoachAttendancePage';
import CoachResultsPage from '@/pages/coach/CoachResultsPage';
import CoachAiRecommendPage from '@/pages/coach/CoachAiRecommendPage';

// Member Portal (Hoàn thiện toàn bộ)
import MemberPackagesPage from '@/pages/member/MemberPackagesPage';
import MemberTrainingPage from '@/pages/member/MemberTrainingPage';
import MemberNoticesPage from '@/pages/member/MemberNoticesPage';

// Receptionist Desk (Hoàn thiện toàn bộ)
import ReceptionistMembersPage from '@/pages/receptionist/ReceptionistMembersPage';
import ReceptionistCheckinPage from '@/pages/receptionist/ReceptionistCheckinPage';
import ReceptionistBookingPage from '@/pages/receptionist/ReceptionistBookingPage';
import ReceptionistSupportPage from '@/pages/receptionist/ReceptionistSupportPage';

export default function AppRoutes() {
  return (
    <Routes>
      {/* Public & Auth Routes */}
      <Route path="/" element={<LandingPage />} />
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route path="/forgot-password" element={<ForgotPasswordPage />} />
      <Route path="/reset-password" element={<ResetPasswordPage />} />
      <Route path="/403" element={<ForbiddenPage />} />

      {/* Authenticated Area */}
      <Route
        element={
          <ProtectedRoute>
            <MainLayout />
          </ProtectedRoute>
        }
      >
        {/* Shared Profile (4 Vai trò) */}
        <Route path="/profile" element={<ProfilePage />} />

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
            <ProtectedRoute allowedRoles={[ROLES.COACH, ROLES.MANAGER]}>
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
              <MemberPackagesPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/member/training"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <MemberTrainingPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/member/notices"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <MemberNoticesPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/member/ai-assistant"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <MemberAiAssistantPage />
            </ProtectedRoute>
          }
        />

        {/* ==================== RECEPTIONIST ROUTES ==================== */}
        <Route
          path="/receptionist/members"
          element={
            <ProtectedRoute allowedRoles={[ROLES.RECEPTIONIST]}>
              <ReceptionistMembersPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/receptionist/checkin"
          element={
            <ProtectedRoute allowedRoles={[ROLES.RECEPTIONIST]}>
              <ReceptionistCheckinPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/receptionist/booking"
          element={
            <ProtectedRoute allowedRoles={[ROLES.RECEPTIONIST]}>
              <ReceptionistBookingPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/receptionist/support"
          element={
            <ProtectedRoute allowedRoles={[ROLES.RECEPTIONIST]}>
              <ReceptionistSupportPage />
            </ProtectedRoute>
          }
        />
      </Route>

      <Route path="/404" element={<NotFoundPage />} />
      <Route path="*" element={<Navigate to="/404" replace />} />
    </Routes>
  );
}
