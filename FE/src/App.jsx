import { BrowserRouter } from 'react-router-dom';
import { App as AntdApp, ConfigProvider } from 'antd';
import viVN from 'antd/locale/vi_VN';
import { AuthProvider } from '@/contexts/AuthContext';
import { DataProvider } from '@/contexts/DataContext';
import AppRoutes from '@/routes/AppRoutes';
import { NotifyBridge } from '@/utils/notify';

const themeConfig = {
  token: {
    colorPrimary: '#10b981',
    colorInfo: '#0ea5e9',
    borderRadius: 10,
    fontFamily: '"Plus Jakarta Sans", Inter, system-ui, sans-serif',
  },
  components: {
    Modal: {
      contentBg: '#ffffff',
      headerBg: '#ffffff',
      footerBg: '#ffffff',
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
