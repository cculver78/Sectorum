# S.W.A.R.M. client

The SWARM client is the alternate Sectorum interface served from `/swarm/`.
It uses the normal Sectorum account and session system; it does not provide
account registration.

## Development

From this directory:

```sh
npm ci
npm run dev
```

Set `VITE_GOOGLE_CLIENT_ID` to show the Google sign-in button. Google sign-in
is for existing Sectorum accounts already linked to Google. The server rejects
unknown Google identities for SWARM and the server-side pilot gate admits only
the two configured pilot accounts.

The production deployment script reads `GoogleClientId` from
`C:\SectorumData\sectorum.config` and verifies that the same client ID is
embedded in the generated bundle. The Google OAuth web client must authorize
the exact site origin (for example, `https://game.sectorum.net`; `/swarm/` is
the path and is not added as an origin). The sign-in button uses FedCM when
the browser supports it and falls back to the configured popup-compatible
COOP header.

## Transport and browser security

- Authenticated commands use `POST /server/Command` with the session only in
  `X-Sectorum-Session`.
- API requests use `credentials: omit`; SWARM does not rely on ambient cookies.
- The production bundle includes `public/web.config` for HTTPS, CSP,
  clickjacking, MIME-sniffing, referrer, permissions, and CORS-inheritance
  protections.
- Keep secrets out of `VITE_*` variables. The Google client ID is public
  configuration; server credentials belong in server-only configuration.

## Verification

```sh
npm run lint
npm run test
npm run build
```

The production build targets `/swarm/` and includes the IIS configuration
needed by the deployment script.
