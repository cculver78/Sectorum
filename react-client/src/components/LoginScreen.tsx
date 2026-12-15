import { FormEvent, useEffect, useRef, useState } from 'react';
import { PublicGalaxyPanel } from './PublicGalaxyPanel';
import { RecentActivityPanel } from './RecentActivityPanel';
import { useGalaxyStore, usePublicActivityStore, useSessionStore } from '../state/stores';
import { useNoticeStore } from '../state/noticeStore';
import { GoogleLogin } from '@react-oauth/google';
import { EnlistScreen } from './EnlistScreen';
import { ForgotPasswordPanel } from './ForgotPasswordPanel';
import { APP_VERSION } from '../api/protocol';
import { sectorumApi } from '../api/client';
import { trackEvent } from '../analytics';
import { getApprovedDesktopExternalUrl, IS_DESKTOP_BUILD, openExternalUrl } from '../platform/desktopLinks';

const PUBLIC_ACTIVITY_REFRESH_MS = 30_000;
const DESKTOP_GOOGLE_CLIENT_ID = import.meta.env.VITE_GOOGLE_DESKTOP_CLIENT_ID || '';
const DESKTOP_GOOGLE_CLIENT_SECRET = import.meta.env.VITE_GOOGLE_DESKTOP_CLIENT_SECRET || '';

interface DesktopGoogleOAuthStart {
  attemptId: string;
  authorizationUrl: string;
}

interface DesktopGoogleOAuthPoll {
  status: 'pending' | 'success' | 'cancelled' | 'error';
  idToken?: string;
  message?: string;
}

export function LoginScreen() {
  const [authMode, setAuthMode] = useState<'login' | 'enlist' | 'enlist-success' | 'forgot'>('login');
  const [enlistEmail, setEnlistEmail] = useState('');
  const login = useSessionStore((state) => state.login);
  const loginWithGoogle = useSessionStore((state) => state.loginWithGoogle);
  const error = useSessionStore((state) => state.error);
  const status = useSessionStore((state) => state.status);
  const galaxyStatus = useGalaxyStore((state) => state.status);
  const loadGalaxies = useGalaxyStore((state) => state.load);
  const loadActivity = usePublicActivityStore((state) => state.load);
  const [loginId, setLoginId] = useState('');
  const [password, setPassword] = useState('');
  const [serverVersion, setServerVersion] = useState('');
  const [googleOAuthAttemptId, setGoogleOAuthAttemptId] = useState('');
  const [googleOAuthError, setGoogleOAuthError] = useState('');
  const cancelledGoogleOAuthAttempt = useRef('');

  async function cancelDesktopGoogleLogin() {
    if (googleOAuthAttemptId) {
      cancelledGoogleOAuthAttempt.current = googleOAuthAttemptId;
      const { invoke } = await import('@tauri-apps/api/core');
      await invoke('google_oauth_cancel', { attemptId: googleOAuthAttemptId }).catch(() => undefined);
    }
  }

  async function handleDesktopGoogleLogin() {
    let attemptId = '';
    try {
      cancelledGoogleOAuthAttempt.current = '';
      setGoogleOAuthError('');
      const { invoke } = await import('@tauri-apps/api/core');
      const started = await invoke<DesktopGoogleOAuthStart>('google_oauth_start', {
        clientId: DESKTOP_GOOGLE_CLIENT_ID,
        clientSecret: DESKTOP_GOOGLE_CLIENT_SECRET,
      });
      attemptId = started.attemptId;
      setGoogleOAuthAttemptId(attemptId);

      if (!getApprovedDesktopExternalUrl(started.authorizationUrl)
        || !await openExternalUrl(started.authorizationUrl)) {
        throw new Error('Google sign-in could not open your system browser.');
      }

      const deadline = Date.now() + 180_000;
      while (Date.now() < deadline) {
        const result = await invoke<DesktopGoogleOAuthPoll>('google_oauth_poll', { attemptId });
        if (result.status === 'pending') {
          await new Promise(resolve => window.setTimeout(resolve, 500));
          continue;
        }
        if (result.status === 'cancelled') return;
        if (result.status === 'error' || !result.idToken) {
          throw new Error(result.message || 'Google sign-in could not be completed. Please try again.');
        }
        const signedIn = await loginWithGoogle(result.idToken);
        if (!signedIn) {
          setGoogleOAuthError(
            useSessionStore.getState().error || 'Google sign-in could not be completed. Please try again.',
          );
        }
        return;
      }
      throw new Error('Google sign-in timed out. Please try again.');
    } catch (error) {
      if (attemptId !== cancelledGoogleOAuthAttempt.current) {
        setGoogleOAuthError(
          error instanceof Error ? error.message : 'Google sign-in could not be completed. Please try again.',
        );
      }
    } finally {
      if (attemptId) {
        const { invoke } = await import('@tauri-apps/api/core');
        await invoke('google_oauth_cancel', { attemptId }).catch(() => undefined);
      }
      setGoogleOAuthAttemptId('');
    }
  }

  useEffect(() => {
    sectorumApi.getServerVersion().then((v) => { if (v) setServerVersion(v); });
  }, []);

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setGoogleOAuthError('');
    // Read from the native controls at submit time as well as React state. Some
    // password managers populate the DOM without dispatching an input/change
    // event, which leaves controlled state stale while the password is visible.
    const formData = new FormData(event.currentTarget);
    const submittedLoginId = formData.get('loginId');
    const submittedPassword = formData.get('password');
    await login(
      typeof submittedLoginId === 'string' ? submittedLoginId : loginId,
      typeof submittedPassword === 'string' ? submittedPassword : password,
    );
  }

  useEffect(() => {
    if (galaxyStatus === 'idle') void loadGalaxies();
  }, [galaxyStatus, loadGalaxies]);

  useEffect(() => {
    let cancelled = false;
    let timeoutId: number | undefined;

    const refreshActivity = async () => {
      if (cancelled) return;
      await loadActivity();
      if (!cancelled) {
        timeoutId = window.setTimeout(() => {
          void refreshActivity();
        }, PUBLIC_ACTIVITY_REFRESH_MS);
      }
    };

    void refreshActivity();
    return () => {
      cancelled = true;
      if (timeoutId !== undefined) window.clearTimeout(timeoutId);
    };
  }, [loadActivity]);

  const isLoading = status === 'loading';

  return (
    <main className="login-experience">
      <div className="login-backdrop" aria-hidden="true" />
      <div className="login-vignette" aria-hidden="true" />
      <div className="login-grid-lines" aria-hidden="true" />

      <div className="login-layout">
        <header className="login-topbar">
          <a className="login-brand" href="/" aria-label="Sectorum home">
            <span className="login-brand-mark" aria-hidden="true">
              <span className="login-brand-ring login-brand-ring-outer" />
              <span className="login-brand-ring login-brand-ring-inner" />
              <span className="login-brand-core" />
            </span>
            <span className="login-brand-name">Sectorum</span>
          </a>

          <nav className="login-nav" aria-label="Sectorum links">
            <a href="/old/" className="login-nav-link">
              <span className="login-nav-icon"><MonitorIcon /></span>
              <span>
                <strong>Classic Client</strong>
                <small>Flutter channel</small>
              </span>
            </a>
            <a href="/swarm/" className="login-nav-link">
              <span className="login-nav-icon"><TerminalIcon /></span>
              <span>
                <strong>SWARM</strong>
                <small>Advanced command</small>
              </span>
            </a>
            <a href="https://sectorum.net/" target="_blank" rel="noreferrer noopener" className="login-nav-link">
              <span className="login-nav-icon"><GlobeIcon /></span>
              <span>
                <strong>Website</strong>
                <small>Read the lore</small>
              </span>
            </a>
            <a href="https://discord.com/invite/698xYCbpcd" target="_blank" rel="noreferrer noopener" className="login-nav-link">
              <span className="login-nav-icon"><ChatIcon /></span>
              <span>
                <strong>Discord</strong>
                <small>Join the fleet</small>
              </span>
            </a>
            <a href="https://ko-fi.com/dhelmet78" target="_blank" rel="noreferrer noopener" className="login-nav-link">
              <span className="login-nav-icon"><FlameIcon /></span>
              <span>
                <strong>Fuel the engine</strong>
                <small>Support dev</small>
              </span>
            </a>
          </nav>
        </header>

        <div className="login-main-grid">
          <section className="login-panel login-panel-command" aria-labelledby="commander-access-heading">
            <PanelCorners />
            <div className="login-panel-body">
              <div className="login-panel-heading">
                <span className="status-dot" aria-hidden="true" />
                <p id="commander-access-heading">Commander Access</p>
              </div>

              {authMode === 'login' && (
                <>
                  <form className="login-form" onSubmit={handleSubmit}>
                    <div className="login-field">
                      <label htmlFor="login-id">Login ID</label>
                      <div className="login-input-wrap">
                        <UserIcon />
                        <input
                          id="login-id"
                          name="loginId"
                          autoComplete="username"
                          value={loginId}
                          onChange={(event) => setLoginId(event.target.value)}
                          placeholder="Enter callsign"
                          required
                        />
                      </div>
                    </div>

                    <div className="login-field">
                      <label htmlFor="login-password">Password</label>
                      <div className="login-input-wrap">
                        <LockIcon />
                        <input
                          id="login-password"
                          name="password"
                          type="password"
                          autoComplete="current-password"
                          value={password}
                          onChange={(event) => setPassword(event.target.value)}
                          placeholder="••••••••"
                          required
                          maxLength={100}
                        />
                      </div>
                    </div>

                    {error && !googleOAuthError && <div className="login-error" role="alert">{error}</div>}

                    <button className="login-launch-button" type="submit" disabled={isLoading || Boolean(googleOAuthAttemptId)}>
                      <RocketIcon />
                      <span>{isLoading ? 'Authenticating…' : 'Launch'}</span>
                      <ArrowIcon />
                    </button>
                  </form>

                  {!IS_DESKTOP_BUILD && (
                    <>
                      <div className="login-divider" aria-hidden="true">
                        <span />
                      </div>

                      <div className="login-google-wrapper">
                        <GoogleLogin
                          onSuccess={async (credentialResponse) => {
                            if (credentialResponse.credential) {
                              await loginWithGoogle(credentialResponse.credential);
                            }
                          }}
                          onError={() => {
                            useNoticeStore.getState().addNotice({
                              type: 'danger',
                              title: 'AUTHENTICATION FAILED',
                              message: 'Google sign-in could not be completed. Please try again.',
                            });
                          }}
                          theme="filled_black"
                          shape="rectangular"
                          text="signin_with"
                          size="large"
                        />
                      </div>
                    </>
                  )}

                  {IS_DESKTOP_BUILD && (
                    <>
                      <div className="login-divider" aria-hidden="true"><span /></div>
                      <button
                        className="login-secondary-button"
                        type="button"
                        disabled={!DESKTOP_GOOGLE_CLIENT_ID || Boolean(googleOAuthAttemptId)}
                        onClick={() => void handleDesktopGoogleLogin()}
                      >
                        {googleOAuthAttemptId
                          ? 'Waiting for Google sign-in…'
                          : DESKTOP_GOOGLE_CLIENT_ID
                            ? 'Continue with Google'
                            : 'Google sign-in is not configured'}
                      </button>
                      {googleOAuthError && (
                        <div className="login-error" role="alert" aria-live="assertive">
                          {googleOAuthError}
                        </div>
                      )}
                      {googleOAuthAttemptId && (
                        <button
                          type="button"
                          className="login-enlist-link"
                          onClick={() => void cancelDesktopGoogleLogin()}
                          style={{ background: 'none', border: 'none', cursor: 'pointer', font: 'inherit', padding: 0, marginTop: '0.5rem' }}
                        >
                          Cancel Google sign-in
                        </button>
                      )}
                    </>
                  )}

                  <p className="login-enlist-prompt">
                    <button type="button" disabled={Boolean(googleOAuthAttemptId)} onClick={() => setAuthMode('forgot')} className="login-enlist-link" style={{ background: 'none', border: 'none', cursor: 'pointer', font: 'inherit', padding: 0, marginBottom: '0.5rem', display: 'block', width: '100%' }}>
                      Forgot password?
                    </button>
                    New commander?<br />
                    <button type="button" disabled={Boolean(googleOAuthAttemptId)} onClick={() => { trackEvent('registration_started'); setAuthMode('enlist'); }} className="login-enlist-link" style={{ background: 'none', border: 'none', cursor: 'pointer', font: 'inherit', padding: 0 }}>
                      Enlist now
                    </button>
                  </p>
                </>
              )}

              {authMode === 'enlist-success' && (
                <div className="login-form enlist-success">
                  <div className="login-panel-heading" style={{ marginBottom: '1.5rem', textAlign: 'center' }}>
                    <p id="commander-access-heading" style={{ fontSize: '1.25rem', marginBottom: '0.25rem', color: '#4ade80' }}>ACCOUNT CREATED</p>
                  </div>
                  <p style={{ textAlign: 'center', marginBottom: '1rem', lineHeight: 1.5 }}>
                    Your Sectorum commander account has been created.<br />
                    We sent a verification link to:<br />
                    <strong style={{ color: '#fff' }}>{enlistEmail}</strong>
                  </p>
                  <p style={{ textAlign: 'center', marginBottom: '2rem', color: '#fbbf24' }}>
                    Verify your email before signing in.
                  </p>
                  <button className="login-launch-button" type="button" onClick={() => setAuthMode('login')} style={{ width: '100%' }}>
                    <span>RETURN TO LOGIN</span>
                  </button>
                </div>
              )}
            </div>
          </section>

          <PublicGalaxyPanel />
          <RecentActivityPanel />
        </div>

        <footer className="login-footer">
          <span>
            {serverVersion ? `SERVER ${serverVersion} | CLIENT ${APP_VERSION}` : `CLIENT ${APP_VERSION}`}
          </span>
        </footer>
      </div>

      {authMode === 'enlist' && (
        <EnlistScreen
          onReturnToLogin={() => setAuthMode('login')}
          onSuccess={(email) => {
            setEnlistEmail(email);
            setAuthMode('enlist-success');
          }}
        />
      )}

      {authMode === 'forgot' && (
        <ForgotPasswordPanel onReturnToLogin={() => setAuthMode('login')} />
      )}
    </main>
  );
}

function PanelCorners() {
  return (
    <>
      <span className="panel-corner panel-corner-tl" aria-hidden="true" />
      <span className="panel-corner panel-corner-tr" aria-hidden="true" />
      <span className="panel-corner panel-corner-bl" aria-hidden="true" />
      <span className="panel-corner panel-corner-br" aria-hidden="true" />
    </>
  );
}

function Icon({ children }: { children: React.ReactNode }) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
      {children}
    </svg>
  );
}

function UserIcon() {
  return <Icon><path d="M20 21a8 8 0 0 0-16 0" /><circle cx="12" cy="7" r="4" /></Icon>;
}

function LockIcon() {
  return <Icon><rect x="4" y="10" width="16" height="11" rx="2" /><path d="M8 10V7a4 4 0 0 1 8 0v3" /></Icon>;
}

function RocketIcon() {
  return <Icon><path d="M14.5 5.5c2.4-2.4 5.1-2.8 6-2 .8.9.4 3.6-2 6L13 15l-4-4 5.5-5.5Z" /><path d="m9 11-3 .5-3 3 5 .5.5 5 3-3 .5-3" /><path d="M14 6 18 10" /></Icon>;
}

function ArrowIcon() {
  return <Icon><path d="M5 12h13" /><path d="m13 6 6 6-6 6" /></Icon>;
}

function MonitorIcon() {
  return <Icon><rect x="3" y="4" width="18" height="13" rx="2" /><path d="M8 21h8M12 17v4" /></Icon>;
}

function TerminalIcon() {
  return <Icon><rect x="3" y="4" width="18" height="16" rx="2" /><path d="m7 9 3 3-3 3M13 15h4" /></Icon>;
}

function GlobeIcon() {
  return <Icon><circle cx="12" cy="12" r="9" /><path d="M3 12h18M12 3c2.2 2.4 3.3 5.4 3.3 9s-1.1 6.6-3.3 9c-2.2-2.4-3.3-5.4-3.3-9S9.8 5.4 12 3Z" /></Icon>;
}

function ChatIcon() {
  return <Icon><path d="M20 11.5a7.5 7.5 0 0 1-8 7.5 8.5 8.5 0 0 1-3-.5L4 20l1.5-4A7.4 7.4 0 0 1 4.5 12 7.5 7.5 0 0 1 12 4.5a7.5 7.5 0 0 1 8 7Z" /></Icon>;
}

function FlameIcon() {
  return <Icon><path d="M12 21a6 6 0 0 0 6-6c0-2.4-1.3-4.2-3.7-6.2.1 2.1-.8 3.2-1.8 3.7.1-3.6-1.7-6.1-4-7.5.2 2.6-.7 4.3-1.7 5.8A7.1 7.1 0 0 0 6 15a6 6 0 0 0 6 6Z" /><path d="M12 21c-1.7-1-2.2-2.2-2.2-3.7 0-1.1.6-2.1 1.5-3.1.3 1 .8 1.7 1.7 2.2.1-.9.6-1.8 1.5-2.4.4 1 .8 1.9.8 3.1A4.1 4.1 0 0 1 12 21Z" /></Icon>;
}
