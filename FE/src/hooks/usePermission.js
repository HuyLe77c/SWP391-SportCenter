import { useAuth } from '@/contexts/AuthContext';
import { useData } from '@/contexts/DataContext';
import { ROLES } from '@/constants/roles';

/**
 * Hook kiểm tra quyền thực tế của vai trò hiện tại dựa trên ma trận phân quyền
 * mà Center Manager đã cấu hình tại /manager/roles
 */
export function usePermission() {
  const { role } = useAuth();
  const { rolePermissions } = useData();

  const can = (moduleKey, action = 'view') => {
    if (role === ROLES.MANAGER) return true;
    const perms = rolePermissions?.[role]?.[moduleKey];
    if (!perms) return true; // các module optional chưa nằm trong ma trận giữ mặc định mở
    return Boolean(perms[action]);
  };

  return { can };
}
