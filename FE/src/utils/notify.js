import { App as AntdApp } from 'antd';
import { useEffect } from 'react';

let messageApi = null;

/**
 * Cầu nối giúp dùng message của AntD v5 có theme context -> 0 warning ở Console DevTools
 */
export function NotifyBridge() {
  const { message } = AntdApp.useApp();
  useEffect(() => {
    messageApi = message;
  }, [message]);
  return null;
}

export const notify = {
  success: (content) => messageApi?.success(content),
  error: (content) => messageApi?.error(content),
  warning: (content) => messageApi?.warning(content),
  info: (content) => messageApi?.info(content),
};
