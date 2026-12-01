import { BrowserRouter } from 'react-router-dom';
import { App as AntdApp, ConfigProvider, theme as antdTheme } from 'antd';
import viVN from 'antd/locale/vi_VN';
import { AuthProvider } from '@/contexts/AuthContext';
import { DataProvider } from '@/contexts/DataContext';
import { ThemeProvider, useTheme } from '@/contexts/ThemeContext';
import AppRoutes from '@/routes/AppRoutes';
import { NotifyBridge } from '@/utils/notify';

function ThemedApp() {
  const { isDark } = useTheme();

  const themeConfig = {
    algorithm: isDark ? antdTheme.darkAlgorithm : antdTheme.defaultAlgorithm,
    token: {
      colorPrimary: isDark ? '#F9FAFB' : '#111827',
      colorInfo: isDark ? '#2DD4BF' : '#0F766E',
      colorSuccess: isDark ? '#14B8A6' : '#0F766E',
      colorWarning: isDark ? '#F59E0B' : '#B45309',
      colorError: isDark ? '#FB7185' : '#BE123C',
      colorTextBase: isDark ? '#F3F4F6' : '#111827',
      colorBgBase: isDark ? '#11141B' : '#FFFFFF',
      colorBgContainer: isDark ? '#11141B' : '#FFFFFF',
      colorBgElevated: isDark ? '#171B24' : '#FFFFFF',
      colorBgLayout: isDark ? '#0A0C10' : '#F6F7F9',
      colorBorder: isDark ? '#242938' : '#E5E7EB',
      colorBorderSecondary: isDark ? '#1D2230' : '#F1F3F5',
      borderRadius: 8,
      borderRadiusLG: 12,
      controlHeight: 36,
      fontFamily: '"Be Vietnam Pro", system-ui, -apple-system, sans-serif',
    },
    components: {
      Modal: {
        contentBg: isDark ? '#11141B' : '#ffffff',
        headerBg: isDark ? '#11141B' : '#ffffff',
        footerBg: isDark ? '#11141B' : '#ffffff',
      },
      Drawer: {
        colorBgElevated: isDark ? '#11141B' : '#ffffff',
      },
      Input: {
        activeBorderColor: isDark ? '#9CA3AF' : '#111827',
        hoverBorderColor: isDark ? '#4B5563' : '#6B7280',
      },
      Select: {
        activeBorderColor: isDark ? '#9CA3AF' : '#111827',
        hoverBorderColor: isDark ? '#4B5563' : '#6B7280',
      },
      Switch: {
        colorPrimary: isDark ? '#14B8A6' : '#0F766E',
        colorPrimaryHover: isDark ? '#2DD4BF' : '#115E59',
      },
      Checkbox: {
        colorPrimary: isDark ? '#0F766E' : '#111827',
        colorPrimaryHover: isDark ? '#14B8A6' : '#1F2937',
        colorWhite: '#FFFFFF',
        colorBorder: isDark ? '#4B5563' : '#D1D5DB',
      },
      Radio: {
        colorPrimary: isDark ? '#0F766E' : '#111827',
        buttonSolidCheckedBg: isDark ? '#F9FAFB' : '#111827',
        buttonSolidCheckedColor: isDark ? '#0A0C10' : '#FFFFFF',
      },
      Progress: {
        defaultColor: isDark ? '#14B8A6' : '#0F766E',
      },
    },
  };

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

export default function App() {
  return (
    <ThemeProvider>
      <ThemedApp />
    </ThemeProvider>
  );
}
