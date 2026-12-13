/**
 * Development configuration (`ng serve`). `/api` is forwarded to the ProtectYou API by `proxy.conf.json`,
 * so the browser sees one origin and the API needs no CORS policy.
 */
export const environment = {
  production: false,
  apiBaseUrl: '/api/v1'
};
