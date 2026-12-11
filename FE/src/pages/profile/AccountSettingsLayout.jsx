import { useState } from 'react';
import { Menu, theme } from 'antd';
import './account-settings.css';

const items = [
  { key: 'basic', label: 'Cài đặt cơ bản' },
  { key: 'security', label: 'Cài đặt bảo mật' },
  { key: 'account', label: 'Thông tin tài khoản' },
];

export default function AccountSettingsLayout({ basic, security, account }) {
  const [section, setSection] = useState('basic');
  const { token } = theme.useToken();

  return (
    <div
      className="account-settings-shell"
      style={{
        background: token.colorBgContainer,
        color: token.colorText,
        borderRadius: token.borderRadiusLG,
        '--account-divider': token.colorSplit,
        '--account-heading': token.colorTextHeading,
        '--account-readonly': token.colorFillQuaternary,
        '--account-avatar-background': token.colorPrimaryBg,
        '--account-avatar-text': token.colorPrimaryText,
      }}
    >
      <div className="account-settings">
        <nav className="account-settings__nav" aria-label="Cài đặt tài khoản">
          <Menu
            mode="inline"
            selectedKeys={[section]}
            onClick={({ key }) => setSection(key)}
            items={items}
          />
        </nav>
        <section className="account-settings__content" aria-labelledby="account-settings-title">
          <h1 id="account-settings-title">{items.find(({ key }) => key === section).label}</h1>
          {{ basic, security, account }[section]}
        </section>
      </div>
    </div>
  );
}
