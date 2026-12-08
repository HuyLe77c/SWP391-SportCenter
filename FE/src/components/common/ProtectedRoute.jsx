import { Navigate, useLocation } from 'react-router-dom';
import { useAuth } from '@/contexts/AuthContext';
import { usePermission } from '@/hooks/usePermission';
import { ROUTE_PERMISSION_MAP } from '@/constants/roles';

export default function ProtectedRoute({ allowedRoles, children }) {
  const { isAuthenticated, role } = useAuth();
  const { can } = usePermission();
  const location = useLocation();

  if (!isAuthenticated) {
    return <Navigate to="/login" state={{ from: location }} replace />;
  }

  if (allowedRoles && allowedRoles.length > 0 && !allowedRoles.includes(role)) {
    return <Navigate to="/403" replace />;
  }

  const requiredModule = ROUTE_PERMISSION_MAP[location.pathname];
  if (requiredModule && !can(requiredModule, 'view')) {
    return <Navigate to="/403" replace />;
  }

  return children;
}
