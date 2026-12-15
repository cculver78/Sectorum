import { create } from 'zustand';
import { SectorumApiError, sectorumApi } from '../api/client';
import { isFailureResponse, isSessionExpired } from '../api/protocolCodes';
import { ProtocolCodes } from '../api/protocolCodes';
import { clearSwarmSession, loadSwarmSession, saveSwarmSession, loadSwarmGalaxy, saveSwarmGalaxy, clearSwarmGalaxy } from '../storage';
import { type SectorumUser } from '../models';
import { useEventStore } from './useEventStore';
import { useAutomationStore } from './useAutomationStore';
import { useDebuggerStore } from './useDebuggerStore';

export type SessionStatus = 'checking' | 'anonymous' | 'unauthorized'
  | 'authenticated-no-galaxy' | 'authenticated-in-galaxy' | 'loading';

interface SessionState {
  status: SessionStatus;
  user: SectorumUser | null;
  sessionGuid: string;
  activeGalaxyId: number | null;
  error: string;
  boot: () => Promise<boolean>;
  login: (loginId: string, password: string) => Promise<boolean>;
  loginWithGoogle: (idToken: string) => Promise<boolean>;
  logout: () => void;
  handleExpired: () => void;
  handleUnauthorized: () => void;
  promoteToAuthorized: () => void;
  enterGalaxy: (galaxyId: number) => Promise<boolean>;
  leaveGalaxy: () => Promise<void>;
}

function errorMessage(error: unknown): string {
  if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
    return 'Your session expired. Please log in again.';
  }
  if (error instanceof SectorumApiError && error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
    return 'This account is not authorized to use the SWARM interface.';
  }
  if (error instanceof Error) return error.message;
  return 'The request could not be completed.';
}

/**
 * After successful authentication, probe the server for SWARM access.
 * Uses getswarmaccessstatus — the single authoritative check point.
 * The client never duplicates entitlement logic.
 */
async function checkSwarmAccess(sessionGuid: string): Promise<boolean> {
  const accessStatus = await sectorumApi.billing.getSwarmAccessStatus(sessionGuid);
  return accessStatus.authorized;
}

/** Reset related stores on session teardown. */
function resetDependentStores(reason: string): void {
  useAutomationStore.getState().cancelActiveExecution(reason);
  useEventStore.getState().cancelActiveExecution(reason);
  useEventStore.getState().resetSession();
  useDebuggerStore.getState().clearSessionState();
}

/** Reset billing store on session teardown. */
function resetBillingStore(): void {
  // Import at module level is safe — useBillingStore uses useSessionStore
  // only via getState() at runtime, not at import time.
  import('./useBillingStore').then(({ useBillingStore }) => {
    useBillingStore.getState().resetBillingState();
  }).catch(() => {
    // Billing store not yet loaded — nothing to reset
  });
}

export const useSessionStore = create<SessionState>((set) => ({
  status: 'checking',
  user: null,
  sessionGuid: '',
  activeGalaxyId: null,
  error: '',

  async boot() {
    const existingGuid = loadSwarmSession();
    if (!existingGuid) {
      set({ status: 'anonymous', error: '' });
      return false;
    }

    try {
      const user = await sectorumApi.resumeSession(existingGuid);
      saveSwarmSession(user.sessionGUID);

      // Check SWARM access after resume
      const authorized = await checkSwarmAccess(user.sessionGUID);
      if (!authorized) {
        clearSwarmGalaxy();
        set({ status: 'unauthorized', user, sessionGuid: user.sessionGUID, activeGalaxyId: null, error: '' });
        return true;
      }

      const savedGalaxy = loadSwarmGalaxy();
      if (savedGalaxy && user.galaxies.includes(savedGalaxy)) {
        set({ status: 'authenticated-in-galaxy', user, sessionGuid: user.sessionGUID, activeGalaxyId: savedGalaxy, error: '' });
      } else {
        clearSwarmGalaxy();
        set({ status: 'authenticated-no-galaxy', user, sessionGuid: user.sessionGUID, activeGalaxyId: null, error: '' });
      }
      return true;
    } catch (error) {
      clearSwarmSession();
      clearSwarmGalaxy();
      resetDependentStores('Session could not be resumed.');
      const message = error instanceof SectorumApiError && error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED
        ? errorMessage(error)
        : '';
      set({ status: 'anonymous', user: null, sessionGuid: '', activeGalaxyId: null, error: message });
      return false;
    }
  },

  async login(loginId, password) {
    set({ status: 'loading', error: '' });
    try {
      const user = await sectorumApi.login(loginId, password);
      saveSwarmSession(user.sessionGUID);
      resetDependentStores('Logged in to a new session.');

      // Check SWARM access after login
      const authorized = await checkSwarmAccess(user.sessionGUID);
      if (!authorized) {
        set({ status: 'unauthorized', user, sessionGuid: user.sessionGUID, activeGalaxyId: null, error: '' });
        return true;
      }

      set({ status: 'authenticated-no-galaxy', user, sessionGuid: user.sessionGUID, activeGalaxyId: null, error: '' });
      return true;
    } catch (error) {
      clearSwarmSession();
      clearSwarmGalaxy();
      resetDependentStores('SWARM access check failed.');
      set({ status: 'anonymous', user: null, sessionGuid: '', activeGalaxyId: null, error: errorMessage(error) });
      return false;
    }
  },

  async loginWithGoogle(idToken) {
    set({ status: 'loading', error: '' });
    try {
      const user = await sectorumApi.attemptGoogleLogin(idToken);
      saveSwarmSession(user.sessionGUID);
      resetDependentStores('Logged in to a new session.');

      // Check SWARM access after Google login
      const authorized = await checkSwarmAccess(user.sessionGUID);
      if (!authorized) {
        set({ status: 'unauthorized', user, sessionGuid: user.sessionGUID, activeGalaxyId: null, error: '' });
        return true;
      }

      set({ status: 'authenticated-no-galaxy', user, sessionGuid: user.sessionGUID, activeGalaxyId: null, error: '' });
      return true;
    } catch (error) {
      clearSwarmSession();
      clearSwarmGalaxy();
      resetDependentStores('SWARM access check failed.');
      set({ status: 'anonymous', user: null, sessionGuid: '', activeGalaxyId: null, error: errorMessage(error) });
      return false;
    }
  },

  logout() {
    const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
    if (activeGalaxyId && sessionGuid) {
      void sectorumApi.playerLeftGalaxy(activeGalaxyId, sessionGuid).catch(() => undefined);
    }
    clearSwarmSession();
    clearSwarmGalaxy();
    resetDependentStores('Logged out.');
    resetBillingStore();
    set({ status: 'anonymous', user: null, sessionGuid: '', activeGalaxyId: null, error: '' });
  },

  handleExpired() {
    clearSwarmSession();
    clearSwarmGalaxy();
    resetDependentStores('Session expired.');
    resetBillingStore();
    set({ status: 'anonymous', user: null, sessionGuid: '', activeGalaxyId: null, error: 'Your session expired. Please log in again.' });
  },

  handleUnauthorized() {
    // Keep user and sessionGuid intact so billing API can make authenticated calls.
    // Do NOT clear session storage — the session is still valid.
    clearSwarmGalaxy();
    resetDependentStores('Session is not authorized for SWARM.');
    set({ status: 'unauthorized', activeGalaxyId: null, error: '' });
  },

  promoteToAuthorized() {
    clearSwarmGalaxy();
    set({ status: 'authenticated-no-galaxy', activeGalaxyId: null, error: '' });
  },

  async enterGalaxy(galaxyId) {
    const { user, sessionGuid } = useSessionStore.getState();
    if (!user || !sessionGuid) return false;
    if (!user.galaxies.includes(galaxyId)) {
      set({ status: 'authenticated-no-galaxy', error: 'This commander is not assigned to that galaxy.' });
      return false;
    }

    set({ error: '' });
    try {
    const response = await sectorumApi.playerLaunchedGalaxy(galaxyId, sessionGuid);
      if (isSessionExpired(response)) {
        useSessionStore.getState().handleExpired();
        return false;
      }
      if (isFailureResponse(response)) {
        throw new SectorumApiError('The commander could not enter that galaxy.', response);
      }

      saveSwarmGalaxy(galaxyId);
      // All event scripts remain disarmed on entering galaxy
      useEventStore.getState().disarmAll();
      set({ status: 'authenticated-in-galaxy', activeGalaxyId: galaxyId, error: '' });
      return true;
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      } else if (error instanceof SectorumApiError && error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
        useSessionStore.getState().handleUnauthorized();
      } else {
        set({ status: 'authenticated-no-galaxy', error: errorMessage(error) });
      }
      return false;
    }
  },

  async leaveGalaxy() {
    const { activeGalaxyId, sessionGuid } = useSessionStore.getState();
    clearSwarmGalaxy();
    useAutomationStore.getState().cancelActiveExecution('Left galaxy.');
    useEventStore.getState().cancelActiveExecution('Left galaxy.');
    useEventStore.getState().disarmAll();
    useDebuggerStore.getState().clearSessionState();
    set({ status: 'authenticated-no-galaxy', activeGalaxyId: null, error: '' });

    if (!activeGalaxyId || !sessionGuid) return;
    try {
      const response = await sectorumApi.playerLeftGalaxy(activeGalaxyId, sessionGuid);
      if (isSessionExpired(response)) {
        useSessionStore.getState().handleExpired();
      }
    } catch (error) {
      if (error instanceof SectorumApiError && error.code === ProtocolCodes.SESSION_EXPIRED) {
        useSessionStore.getState().handleExpired();
      } else if (error instanceof SectorumApiError && error.code === ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED) {
        useSessionStore.getState().handleUnauthorized();
      }
    }
  }
}));
