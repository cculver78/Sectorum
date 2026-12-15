type ExternalUrlRule = {
  host: string;
  path?: string;
};

const APPROVED_EXTERNAL_URLS: ExternalUrlRule[] = [
  { host: 'sectorum.net' },
  { host: 'www.sectorum.net' },
  { host: 'game.sectorum.net' },
  { host: 'accounts.google.com', path: '/o/oauth2/v2/auth' },
  { host: 'discord.com', path: '/invite/698xYCbpcd' },
  { host: 'ko-fi.com', path: '/dhelmet78' },
  { host: 'issuetracker.google.com', path: '/issues/547549661' },
  { host: 'checkout.stripe.com' },
  { host: 'billing.stripe.com' },
];

export function getApprovedDesktopExternalUrl(rawUrl: string): string | null {
  let url: URL;
  try {
    url = new URL(rawUrl, window.location.href);
  } catch {
    return null;
  }

  if (url.protocol !== 'https:' || url.username || url.password || url.port) return null;

  const allowed = APPROVED_EXTERNAL_URLS.some(rule =>
    rule.host === url.hostname && (!rule.path || url.pathname === rule.path),
  );
  return allowed ? url.href : null;
}
