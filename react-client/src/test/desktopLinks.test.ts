import { describe, expect, it } from 'vitest';
import { getApprovedDesktopExternalUrl } from '../platform/desktopUrlPolicy';

describe('desktop external-link policy', () => {
  it('allows listed Sectorum and support destinations over HTTPS', () => {
    expect(getApprovedDesktopExternalUrl('https://sectorum.net/')).toBe('https://sectorum.net/');
    expect(getApprovedDesktopExternalUrl('https://discord.com/invite/698xYCbpcd')).toBe('https://discord.com/invite/698xYCbpcd');
    expect(getApprovedDesktopExternalUrl('https://checkout.stripe.com/c/pay/session')).toBe('https://checkout.stripe.com/c/pay/session');
  });

  it('rejects non-HTTPS, unlisted and lookalike destinations, and unlisted paths', () => {
    expect(getApprovedDesktopExternalUrl('http://sectorum.net/')).toBeNull();
    expect(getApprovedDesktopExternalUrl('https://sectorum.net.attacker.example/')).toBeNull();
    expect(getApprovedDesktopExternalUrl('https://attacker.example/')).toBeNull();
    expect(getApprovedDesktopExternalUrl('https://discord.com/invite/other-code')).toBeNull();
    expect(getApprovedDesktopExternalUrl('https://ko-fi.com/another-account')).toBeNull();
  });

  it('rejects credentials and nonstandard ports', () => {
    expect(getApprovedDesktopExternalUrl('https://user@sectorum.net/')).toBeNull();
    expect(getApprovedDesktopExternalUrl('https://sectorum.net:8443/')).toBeNull();
  });

  it('allows the Google authorization endpoint for desktop sign-in', () => {
    const authorizationUrl = 'https://accounts.google.com/o/oauth2/v2/auth?response_type=code&state=one-time';
    expect(getApprovedDesktopExternalUrl(authorizationUrl)).toBe(authorizationUrl);
  });

  it('rejects other Google routes, non-HTTPS URLs, credentials, and nonstandard ports', () => {
    expect(getApprovedDesktopExternalUrl('https://accounts.google.com/')).toBeNull();
    expect(getApprovedDesktopExternalUrl('https://accounts.google.com/o/oauth2/v2/auth/other')).toBeNull();
    expect(getApprovedDesktopExternalUrl('http://accounts.google.com/o/oauth2/v2/auth')).toBeNull();
    expect(getApprovedDesktopExternalUrl('https://user@accounts.google.com/o/oauth2/v2/auth')).toBeNull();
    expect(getApprovedDesktopExternalUrl('https://accounts.google.com:8443/o/oauth2/v2/auth')).toBeNull();
  });
});
