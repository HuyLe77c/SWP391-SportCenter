export const ENV = {
  API_BASE_URL: import.meta.env.VITE_API_BASE_URL || 'https://localhost:7001/api',
  USE_MOCK: String(import.meta.env.VITE_USE_MOCK ?? 'true') === 'true',
};
