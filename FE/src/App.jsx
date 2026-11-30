import { BrowserRouter } from 'react-router-dom';
import { ConfigProvider } from 'antd';
import viVN from 'antd/locale/vi_VN';
import { AuthProvider } from '@/contexts/AuthContext';
import { DataProvider } from '@/contexts/DataContext';
import AppRoutes from '@/routes/AppRoutes';

const themeConfig = {
  token: {
    colorPrimary: '#10b981',
    colorInfo: '#0ea5e9',
    borderRadius: 10,
    fontFamily: '"Plus Jakarta Sans", Inter, system-ui, sans-serif',
  },
};

export default function App() {
  return (
    <ConfigProvider locale={viVN} theme={themeConfig}>
      <AuthProvider>
        <DataProvider>
          <BrowserRouter>
            <AppRoutes />
          </BrowserRouter>
        </DataProvider>
      </AuthProvider>
    </ConfigProvider>
  );
}
