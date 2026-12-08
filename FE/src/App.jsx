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
      colorPrimary: isDark ? '#2DD4BF' : '#0F766E',
      colorInfo: isDark ? '#2DD4BF' : '#0F766E',
      colorLink: isDark ? '#2DD4BF' : '#0F766E',
      colorLinkHover: isDark ? '#5EEAD4' : '#115E59',
      colorSuccess: isDark ? '#14B8A6' : '#0F766E',
      colorWarning: isDark ? '#F59E0B' : '#B45309',
      colorError: isDark ? '#EF4444' : '#DC2626',
      colorTextBase: isDark ? '#F3F4F6' : '#111827',
      colorBgBase: isDark ? '#11141B' : '#FFFFFF',
      colorBgContainer: isDark ? '#11141B' : '#FFFFFF',
      colorBgElevated: isDark ? '#171B24' : '#FFFFFF',
      colorBgLayout: isDark ? '#080A0F' : '#F6F7F9',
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
        activeBorderColor: isDark ? '#2DD4BF' : '#0F766E',
        hoverBorderColor: isDark ? '#14B8A6' : '#0F766E',
      },
      Select: {
        activeBorderColor: isDark ? '#2DD4BF' : '#0F766E',
        hoverBorderColor: isDark ? '#14B8A6' : '#0F766E',
      },
      Switch: {
        colorPrimary: isDark ? '#14B8A6' : '#0F766E',
        colorPrimaryHover: isDark ? '#2DD4BF' : '#115E59',
      },
      Checkbox: {
        colorPrimary: '#0F766E',
        colorPrimaryHover: '#14B8A6',
        colorWhite: '#FFFFFF',
        colorBorder: isDark ? '#4B5563' : '#94A3B8',
      },
      Radio: {
        colorPrimary: isDark ? '#2DD4BF' : '#0F766E',
        buttonSolidCheckedBg: isDark ? '#2DD4BF' : '#0F766E',
        buttonSolidCheckedColor: isDark ? '#080B12' : '#FFFFFF',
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
