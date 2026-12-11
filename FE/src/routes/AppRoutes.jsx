import { lazy, Suspense } from 'react';
import { Spin } from 'antd';
import { Navigate, Route, Routes } from 'react-router-dom';
import MainLayout from '@/layouts/MainLayout';
import ProtectedRoute from '@/components/common/ProtectedRoute';
import { ROLES } from '@/constants/roles';

import LandingPage from '@/pages/public/LandingPage';
import { ForbiddenPage, NotFoundPage } from '@/pages/public/ErrorPages';
import LoginPage from '@/pages/auth/LoginPage';

const ProfilePage = lazy(() => import('@/pages/profile/ProfilePage'));
const RegisterPage = lazy(() => import('@/pages/auth/RegisterPage'));
const ForgotPasswordPage = lazy(() => import('@/pages/auth/ForgotPasswordPage'));
const ResetPasswordPage = lazy(() => import('@/pages/auth/ResetPasswordPage'));

// Main Flow 1, 2, 3 (FE1 - Đã hoàn thiện)
const ManagerDashboardPage = lazy(() => import('@/pages/manager/ManagerDashboardPage'));
const ManagerUsersPage = lazy(() => import('@/pages/manager/ManagerUsersPage'));
const ManagerPackagesPage = lazy(() => import('@/pages/manager/ManagerPackagesPage'));
const ManagerClassesPage = lazy(() => import('@/pages/manager/ManagerClassesPage'));
const ManagerRolesPage = lazy(() => import('@/pages/manager/ManagerRolesPage'));
const ManagerAuditLogsPage = lazy(() => import('@/pages/manager/ManagerAuditLogsPage'));
const MemberClassesPage = lazy(() => import('@/pages/member/MemberClassesPage'));
const MemberSchedulePage = lazy(() => import('@/pages/member/MemberSchedulePage'));
const MemberAiAssistantPage = lazy(() => import('@/pages/member/MemberAiAssistantPage'));
const PaymentTransactionsPage = lazy(() => import('@/pages/payment/PaymentTransactionsPage'));

// Flow 4 & 5: Coach Portal (FE1 - Đã hoàn thiện đủ 8 chức năng)
const CoachSchedulePage = lazy(() => import('@/pages/coach/CoachSchedulePage'));
const CoachStudentsPage = lazy(() => import('@/pages/coach/CoachStudentsPage'));
const CoachPlansPage = lazy(() => import('@/pages/coach/CoachPlansPage'));
const CoachAttendancePage = lazy(() => import('@/pages/coach/CoachAttendancePage'));
const CoachResultsPage = lazy(() => import('@/pages/coach/CoachResultsPage'));
const CoachAiRecommendPage = lazy(() => import('@/pages/coach/CoachAiRecommendPage'));

// Member Portal (Hoàn thiện toàn bộ)
const MemberPackagesPage = lazy(() => import('@/pages/member/MemberPackagesPage'));
const MemberTrainingPage = lazy(() => import('@/pages/member/MemberTrainingPage'));
const MemberHealthCalculatorPage = lazy(() => import('@/pages/member/MemberHealthCalculatorPage'));
const MemberAutoPlannerPage = lazy(() => import('@/pages/member/MemberAutoPlannerPage'));
const MemberNoticesPage = lazy(() => import('@/pages/member/MemberNoticesPage'));

// Receptionist Desk (Hoàn thiện toàn bộ)
const ReceptionistMembersPage = lazy(() => import('@/pages/receptionist/ReceptionistMembersPage'));
const ReceptionistCheckinPage = lazy(() => import('@/pages/receptionist/ReceptionistCheckinPage'));
const ReceptionistBookingPage = lazy(() => import('@/pages/receptionist/ReceptionistBookingPage'));
const ReceptionistSupportPage = lazy(() => import('@/pages/receptionist/ReceptionistSupportPage'));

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
