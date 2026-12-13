/**
 * Production configuration. The API is expected on the same origin as the app (the backend has no CORS policy);
 * hosting them on different origins requires a CORS policy in the API.
 */
export const environment = {
  production: true,
  apiBaseUrl: '/api/v1'
};
