import { BrowserRouter } from 'react-router-dom';
import { App as AntdApp, ConfigProvider } from 'antd';
import viVN from 'antd/locale/vi_VN';
import { AuthProvider } from '@/contexts/AuthContext';
import { DataProvider } from '@/contexts/DataContext';
import AppRoutes from '@/routes/AppRoutes';
import { NotifyBridge } from '@/utils/notify';

const themeConfig = {
  token: {
    colorPrimary: '#111827',
    colorInfo: '#0F766E',
    colorSuccess: '#0F766E',
    colorWarning: '#B45309',
    colorError: '#BE123C',
    colorTextBase: '#111827',
    colorBgLayout: '#F6F7F9',
    colorBorder: '#E5E7EB',
    colorBorderSecondary: '#F1F3F5',
    borderRadius: 8,
    borderRadiusLG: 12,
    controlHeight: 36,
    fontFamily: '"Be Vietnam Pro", system-ui, -apple-system, sans-serif',
  },
  components: {
    Modal: {
      contentBg: '#ffffff',
      headerBg: '#ffffff',
      footerBg: '#ffffff',
    },
    Input: {
      activeBorderColor: '#111827',
      hoverBorderColor: '#6B7280',
    },
    Select: {
      activeBorderColor: '#111827',
      hoverBorderColor: '#6B7280',
    },
    Switch: {
      colorPrimary: '#0F766E',
      colorPrimaryHover: '#115E59',
    },
    Progress: {
      defaultColor: '#0F766E',
    },
  },
};

export default function App() {
  return (
    <ConfigProvider locale={viVN} theme={themeConfig}>
      <AntdApp>
        <NotifyBridge />
        <AuthProvider>
          <DataProvider>
            <BrowserRouter>
              <AppRoutes />
            </BrowserRouter>
          </DataProvider>
        </AuthProvider>
      </AntdApp>
    </ConfigProvider>
  );
}
