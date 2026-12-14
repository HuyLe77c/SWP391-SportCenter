import { lazy, Suspense } from 'react';
import { Spin } from 'antd';
import { Navigate, Route, Routes } from 'react-router-dom';
import MainLayout from '@/layouts/MainLayout';
import ProtectedRoute from '@/components/common/ProtectedRoute';
import { ROLES } from '@/constants/roles';

import LandingPage from '@/pages/public/LandingPage';
import { ForbiddenPage, NotFoundPage } from '@/pages/public/ErrorPages';
import LoginPage from '@/pages/auth/LoginPage';

import { ROUTE_LOADERS } from '@/routes/routeLoaders';

const ProfilePage = lazy(ROUTE_LOADERS.ProfilePage);
const RegisterPage = lazy(ROUTE_LOADERS.RegisterPage);
const ForgotPasswordPage = lazy(ROUTE_LOADERS.ForgotPasswordPage);
const ResetPasswordPage = lazy(ROUTE_LOADERS.ResetPasswordPage);

// Main Flow 1, 2, 3 (FE1 - Đã hoàn thiện)
const ManagerDashboardPage = lazy(ROUTE_LOADERS.ManagerDashboardPage);
const ManagerUsersPage = lazy(ROUTE_LOADERS.ManagerUsersPage);
const ManagerPackagesPage = lazy(ROUTE_LOADERS.ManagerPackagesPage);
const ManagerClassesPage = lazy(ROUTE_LOADERS.ManagerClassesPage);
const ManagerRolesPage = lazy(ROUTE_LOADERS.ManagerRolesPage);
const ManagerAuditLogsPage = lazy(ROUTE_LOADERS.ManagerAuditLogsPage);
const MemberClassesPage = lazy(ROUTE_LOADERS.MemberClassesPage);
const MemberSchedulePage = lazy(ROUTE_LOADERS.MemberSchedulePage);
const MemberAiAssistantPage = lazy(ROUTE_LOADERS.MemberAiAssistantPage);
const PaymentTransactionsPage = lazy(ROUTE_LOADERS.PaymentTransactionsPage);

// Flow 4 & 5: Coach Portal (FE1 - Đã hoàn thiện đủ 8 chức năng)
const CoachSchedulePage = lazy(ROUTE_LOADERS.CoachSchedulePage);
const CoachStudentsPage = lazy(ROUTE_LOADERS.CoachStudentsPage);
const CoachPlansPage = lazy(ROUTE_LOADERS.CoachPlansPage);
const CoachAttendancePage = lazy(ROUTE_LOADERS.CoachAttendancePage);
const CoachResultsPage = lazy(ROUTE_LOADERS.CoachResultsPage);
const CoachAiRecommendPage = lazy(ROUTE_LOADERS.CoachAiRecommendPage);

// Member Portal (Hoàn thiện toàn bộ)
const MemberPackagesPage = lazy(ROUTE_LOADERS.MemberPackagesPage);
const MemberTrainingPage = lazy(ROUTE_LOADERS.MemberTrainingPage);
const MemberHealthCalculatorPage = lazy(ROUTE_LOADERS.MemberHealthCalculatorPage);
const MemberAutoPlannerPage = lazy(ROUTE_LOADERS.MemberAutoPlannerPage);
const MemberNoticesPage = lazy(ROUTE_LOADERS.MemberNoticesPage);

// Receptionist Desk (Hoàn thiện toàn bộ)
const ReceptionistMembersPage = lazy(ROUTE_LOADERS.ReceptionistMembersPage);
const ReceptionistCheckinPage = lazy(ROUTE_LOADERS.ReceptionistCheckinPage);
const ReceptionistBookingPage = lazy(ROUTE_LOADERS.ReceptionistBookingPage);
const ReceptionistSupportPage = lazy(ROUTE_LOADERS.ReceptionistSupportPage);

function PageLoader() {
  return (
    <div className="flex min-h-[40vh] items-center justify-center">
      <Spin size="large" />
    </div>
  );
}

export default function AppRoutes() {
  return (
    <Suspense fallback={<PageLoader />}>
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
          path="/member/auto-planner"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <MemberAutoPlannerPage />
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
          path="/member/health-calculator"
          element={
            <ProtectedRoute allowedRoles={[ROLES.MEMBER]}>
              <MemberHealthCalculatorPage />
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
    </Suspense>
  );
}
