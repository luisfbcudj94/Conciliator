export const authConfig = {
  // Auth0 configuration — replace with your Auth0 tenant values
  domain: 'YOUR_AUTH0_DOMAIN.auth0.com',
  clientId: 'YOUR_AUTH0_CLIENT_ID',
  audience: 'https://api.conciliator.app',

  // For local dev, set these:
  // domain: 'dev-xxxxx.us.auth0.com',
  // clientId: 'xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx',

  redirectUri: `${window.location.origin}/auth/callback`,
  logoutUri: window.location.origin,

  // Dev mode — bypass auth entirely (uses dev-tenant on backend)
  devMode: !window.location.hostname.includes('conciliator.app'),
};
