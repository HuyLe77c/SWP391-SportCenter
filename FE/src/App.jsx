import { BrowserRouter } from 'react-router-dom';
import { App as AntdApp, ConfigProvider, theme as antdTheme } from 'antd';
import viVN from 'antd/locale/vi_VN';
import { AuthProvider, useAuth } from '@/contexts/AuthContext';
import { DataProvider } from '@/contexts/DataContext';
import { ThemeProvider, useTheme } from '@/contexts/ThemeContext';
import AppRoutes from '@/routes/AppRoutes';
import { NotifyBridge } from '@/utils/notify';

function ThemedApp() {
  const { isDark } = useTheme();

  const themeConfig = {
    algorithm: isDark ? antdTheme.darkAlgorithm : antdTheme.defaultAlgorithm,
    token: {
      colorPrimary: isDark ? '#818CF8' : '#4F46E5',
      colorInfo: isDark ? '#38BDF8' : '#0284C7',
      colorLink: isDark ? '#818CF8' : '#4F46E5',
      colorLinkHover: isDark ? '#A5B4FC' : '#4338CA',
      colorSuccess: isDark ? '#34D399' : '#059669',
      colorWarning: isDark ? '#FBBF24' : '#D97706',
      colorError: isDark ? '#FB7185' : '#E11D48',
      colorTextBase: isDark ? '#F3F4F6' : '#0F172A',
      colorBgBase: isDark ? '#11141B' : '#FFFFFF',
      colorBgContainer: isDark ? '#11141B' : '#FFFFFF',
      colorBgElevated: isDark ? '#171B24' : '#FFFFFF',
      colorBgLayout: isDark ? '#080A0F' : '#F8FAFC',
      colorBorder: isDark ? '#242938' : '#E2E8F0',
      colorBorderSecondary: isDark ? '#1D2230' : '#F1F5F9',
      borderRadius: 10,
      borderRadiusLG: 16,
      controlHeight: 38,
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
          <AccountData>
            <BrowserRouter>
              <AppRoutes />
            </BrowserRouter>
          </AccountData>
        </AuthProvider>
      </AntdApp>
    </ConfigProvider>
  );
}

// Drop pending requests and cached lists together when the account changes.
function AccountData({ children }) {
  const { user, role } = useAuth();
  return <DataProvider key={role + ':' + (user?.userId ?? user?.id ?? 'guest')}>{children}</DataProvider>;
}

export default function App() {
  return (
    <ThemeProvider>
      <ThemedApp />
    </ThemeProvider>
  );
}
