import { ROLES } from '@/constants/roles';

export const ROUTE_LOADERS = {
  ProfilePage: () => import('@/pages/profile/ProfilePage'),
  RegisterPage: () => import('@/pages/auth/RegisterPage'),
  ForgotPasswordPage: () => import('@/pages/auth/ForgotPasswordPage'),
  ResetPasswordPage: () => import('@/pages/auth/ResetPasswordPage'),

  ManagerDashboardPage: () => import('@/pages/manager/ManagerDashboardPage'),
  ManagerUsersPage: () => import('@/pages/manager/ManagerUsersPage'),
  ManagerPackagesPage: () => import('@/pages/manager/ManagerPackagesPage'),
  ManagerClassesPage: () => import('@/pages/manager/ManagerClassesPage'),
  ManagerRolesPage: () => import('@/pages/manager/ManagerRolesPage'),
  ManagerAuditLogsPage: () => import('@/pages/manager/ManagerAuditLogsPage'),

  PaymentTransactionsPage: () => import('@/pages/payment/PaymentTransactionsPage'),

  CoachSchedulePage: () => import('@/pages/coach/CoachSchedulePage'),
  CoachStudentsPage: () => import('@/pages/coach/CoachStudentsPage'),
  CoachPlansPage: () => import('@/pages/coach/CoachPlansPage'),
  CoachAttendancePage: () => import('@/pages/coach/CoachAttendancePage'),
  CoachResultsPage: () => import('@/pages/coach/CoachResultsPage'),
  CoachAiRecommendPage: () => import('@/pages/coach/CoachAiRecommendPage'),

  MemberClassesPage: () => import('@/pages/member/MemberClassesPage'),
  MemberSchedulePage: () => import('@/pages/member/MemberSchedulePage'),
  MemberAiAssistantPage: () => import('@/pages/member/MemberAiAssistantPage'),
  MemberPackagesPage: () => import('@/pages/member/MemberPackagesPage'),
  MemberTrainingPage: () => import('@/pages/member/MemberTrainingPage'),
  MemberHealthCalculatorPage: () => import('@/pages/member/MemberHealthCalculatorPage'),
  MemberAutoPlannerPage: () => import('@/pages/member/MemberAutoPlannerPage'),
  MemberNoticesPage: () => import('@/pages/member/MemberNoticesPage'),

  ReceptionistMembersPage: () => import('@/pages/receptionist/ReceptionistMembersPage'),
  ReceptionistCheckinPage: () => import('@/pages/receptionist/ReceptionistCheckinPage'),
  ReceptionistBookingPage: () => import('@/pages/receptionist/ReceptionistBookingPage'),
  ReceptionistSupportPage: () => import('@/pages/receptionist/ReceptionistSupportPage'),
};

const ROLE_ROUTE_KEYS = {
  [ROLES.MANAGER]: [
    'ManagerDashboardPage',
    'ManagerUsersPage',
    'ManagerPackagesPage',
    'ManagerClassesPage',
    'ManagerRolesPage',
    'ManagerAuditLogsPage',
    'PaymentTransactionsPage',
    'ProfilePage',
  ],
  [ROLES.COACH]: [
    'CoachSchedulePage',
    'CoachAttendancePage',
    'CoachStudentsPage',
    'CoachPlansPage',
    'CoachResultsPage',
    'CoachAiRecommendPage',
    'ProfilePage',
  ],
  [ROLES.MEMBER]: [
    'MemberSchedulePage',
    'MemberClassesPage',
    'MemberAutoPlannerPage',
    'MemberPackagesPage',
    'MemberTrainingPage',
    'MemberHealthCalculatorPage',
    'PaymentTransactionsPage',
    'MemberNoticesPage',
    'MemberAiAssistantPage',
    'ProfilePage',
  ],
  [ROLES.RECEPTIONIST]: [
    'ReceptionistMembersPage',
    'ReceptionistCheckinPage',
    'ReceptionistBookingPage',
    'PaymentTransactionsPage',
    'ReceptionistSupportPage',
    'ProfilePage',
  ],
};

const prefetchedRoles = new Set();

export function prefetchRoleRoutes(role) {
  if (!role || prefetchedRoles.has(role)) return () => {};
  const keys = ROLE_ROUTE_KEYS[role] || [];
  if (keys.length === 0) return () => {};

  const run = () => {
    prefetchedRoles.add(role);
    keys.forEach((key) => {
      const loader = ROUTE_LOADERS[key];
      if (loader) {
        loader().catch(() => {});
      }
    });
  };

  if (typeof window !== 'undefined' && typeof window.requestIdleCallback === 'function') {
    const id = window.requestIdleCallback(run, { timeout: 600 });
    return () => window.cancelIdleCallback(id);
  }
  const timer = setTimeout(run, 250);
  return () => clearTimeout(timer);
}
