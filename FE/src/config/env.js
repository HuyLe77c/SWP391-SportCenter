export const ENV = {
  API_BASE_URL: import.meta.env.VITE_API_BASE_URL || 'http://localhost:5184/api/v1',
  USE_MOCK: String(import.meta.env.VITE_USE_MOCK ?? 'false') === 'true',
};
