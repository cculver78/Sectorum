import { describe, it, expect, beforeEach, vi } from 'vitest';
import { useSessionStore } from './useSessionStore';
import { sectorumApi } from '../api/client';
import * as storage from '../storage';
import { type SectorumUser } from '../models';

vi.mock('../api/client', () => ({
  sectorumApi: {
    resumeSession: vi.fn(),
    login: vi.fn(),
    attemptGoogleLogin: vi.fn(),
    playerLaunchedGalaxy: vi.fn(),
    playerLeftGalaxy: vi.fn(),
    billing: {
      getSwarmAccessStatus: vi.fn(),
    },
  },
  SectorumApiError: class SectorumApiError extends Error {
    code?: string;
    constructor(message: string, code?: string) {
      super(message);
      this.code = code;
    }
  }
}));

vi.mock('../storage', () => ({
  loadSwarmSession: vi.fn(),
  saveSwarmSession: vi.fn(),
  clearSwarmSession: vi.fn(),
  loadSwarmGalaxy: vi.fn(),
  saveSwarmGalaxy: vi.fn(),
  clearSwarmGalaxy: vi.fn(),
}));

describe('useSessionStore', () => {
  const user = (sessionGUID: string, galaxies: number[] = []): SectorumUser => ({
    userID: 1,
    loginID: 'pilot',
    sessionGUID,
    isAdmin: false,
    premiumMember: false,
    email: '',
    emailVerified: true,
    galaxies,
  });

  beforeEach(() => {
    useSessionStore.setState({
      status: 'checking',
      user: null,
      sessionGuid: '',
      activeGalaxyId: null,
      error: ''
    });
    vi.clearAllMocks();
    // Default: grant SWARM access
    vi.mocked(sectorumApi.billing.getSwarmAccessStatus).mockResolvedValue({ authorized: true, isAdmin: false });
  });

  it('boots to anonymous if no session exists', async () => {
    vi.mocked(storage.loadSwarmSession).mockReturnValue(null);
    const result = await useSessionStore.getState().boot();
    expect(result).toBe(false);
    expect(useSessionStore.getState().status).toBe('anonymous');
  });

  it('boots to authenticated-no-galaxy if session exists and SWARM authorized', async () => {
    vi.mocked(storage.loadSwarmSession).mockReturnValue('fake-guid');
    vi.mocked(storage.loadSwarmGalaxy).mockReturnValue(null);
    vi.mocked(sectorumApi.resumeSession).mockResolvedValue(user('new-guid'));

    const result = await useSessionStore.getState().boot();

    expect(result).toBe(true);
    expect(useSessionStore.getState().status).toBe('authenticated-no-galaxy');
    expect(storage.saveSwarmSession).toHaveBeenCalledWith('new-guid');
  });

  it('boots to unauthorized if session exists but SWARM not authorized', async () => {
    vi.mocked(storage.loadSwarmSession).mockReturnValue('fake-guid');
    vi.mocked(storage.loadSwarmGalaxy).mockReturnValue(null);
    vi.mocked(sectorumApi.resumeSession).mockResolvedValue(user('new-guid'));
    vi.mocked(sectorumApi.billing.getSwarmAccessStatus).mockResolvedValue({ authorized: false, isAdmin: false });

    const result = await useSessionStore.getState().boot();

    expect(result).toBe(true);
    expect(useSessionStore.getState().status).toBe('unauthorized');
    expect(useSessionStore.getState().sessionGuid).toBe('new-guid');
  });

  it('boots to authenticated-in-galaxy if session and galaxy exist', async () => {
    vi.mocked(storage.loadSwarmSession).mockReturnValue('fake-guid');
    vi.mocked(storage.loadSwarmGalaxy).mockReturnValue(42);
    vi.mocked(sectorumApi.resumeSession).mockResolvedValue(user('new-guid', [42]));

    const result = await useSessionStore.getState().boot();
    
    expect(result).toBe(true);
    expect(useSessionStore.getState().status).toBe('authenticated-in-galaxy');
    expect(useSessionStore.getState().activeGalaxyId).toBe(42);
  });

  it('handles login success with SWARM access', async () => {
    vi.mocked(sectorumApi.login).mockResolvedValue(user('login-guid'));

    const result = await useSessionStore.getState().login('user', 'pass');

    expect(result).toBe(true);
    expect(useSessionStore.getState().status).toBe('authenticated-no-galaxy');
    expect(storage.saveSwarmSession).toHaveBeenCalledWith('login-guid');
  });

  it('handles login success without SWARM access', async () => {
    vi.mocked(sectorumApi.login).mockResolvedValue(user('login-guid'));
    vi.mocked(sectorumApi.billing.getSwarmAccessStatus).mockResolvedValue({ authorized: false, isAdmin: false });

    const result = await useSessionStore.getState().login('user', 'pass');

    expect(result).toBe(true);
    expect(useSessionStore.getState().status).toBe('unauthorized');
    expect(useSessionStore.getState().sessionGuid).toBe('login-guid');
  });

  it('does not treat a failed SWARM access probe as entitlement denial', async () => {
    vi.mocked(sectorumApi.login).mockResolvedValue(user('login-guid'));
    vi.mocked(sectorumApi.billing.getSwarmAccessStatus).mockRejectedValue(new Error('server unavailable'));

    const result = await useSessionStore.getState().login('user', 'pass');

    expect(result).toBe(false);
    expect(useSessionStore.getState().status).toBe('anonymous');
    expect(useSessionStore.getState().error).toContain('server unavailable');
    expect(useSessionStore.getState().sessionGuid).toBe('');
  });

  it('handles Google login success', async () => {
    vi.mocked(sectorumApi.attemptGoogleLogin).mockResolvedValue(user('google-guid'));

    const result = await useSessionStore.getState().loginWithGoogle('id-token');

    expect(result).toBe(true);
    expect(useSessionStore.getState().status).toBe('authenticated-no-galaxy');
    expect(storage.saveSwarmSession).toHaveBeenCalledWith('google-guid');
  });

  it('reports an unauthorized SWARM login', async () => {
    const error = new Error('not authorized') as Error & { code?: string };
    error.code = 'ADVANCED_INTERFACE_UNAUTHORIZED';
    vi.mocked(sectorumApi.login).mockRejectedValue(error);

    const result = await useSessionStore.getState().login('user', 'pass');

    expect(result).toBe(false);
    expect(useSessionStore.getState().status).toBe('anonymous');
    expect(useSessionStore.getState().error).toContain('not authorized');
  });

  it('sets unauthorized status keeping session intact when SWARM access is revoked', () => {
    useSessionStore.setState({
      status: 'authenticated-in-galaxy',
      user: user('guid', [99]),
      sessionGuid: 'guid',
      activeGalaxyId: 99,
    });

    useSessionStore.getState().handleUnauthorized();

    expect(useSessionStore.getState().status).toBe('unauthorized');
    // Session is preserved for billing bootstrap
    expect(useSessionStore.getState().sessionGuid).toBe('guid');
    expect(useSessionStore.getState().user).not.toBeNull();
    expect(useSessionStore.getState().activeGalaxyId).toBeNull();
    expect(storage.clearSwarmGalaxy).toHaveBeenCalled();
    expect(useSessionStore.getState().error).toBe('');
  });

  it('promotes from unauthorized to authenticated-no-galaxy', () => {
    useSessionStore.setState({
      status: 'unauthorized',
      user: user('guid', [99]),
      sessionGuid: 'guid',
    });

    useSessionStore.getState().promoteToAuthorized();

    expect(useSessionStore.getState().status).toBe('authenticated-no-galaxy');
  });

  it('enters an assigned galaxy through the server lifecycle command', async () => {
    useSessionStore.setState({ user: user('guid', [99]), sessionGuid: 'guid' });
    vi.mocked(sectorumApi.playerLaunchedGalaxy).mockResolvedValue('{"playerID":1}');

    const result = await useSessionStore.getState().enterGalaxy(99);

    expect(result).toBe(true);
    expect(useSessionStore.getState().status).toBe('authenticated-in-galaxy');
    expect(useSessionStore.getState().activeGalaxyId).toBe(99);
    expect(storage.saveSwarmGalaxy).toHaveBeenCalledWith(99);
    expect(sectorumApi.playerLaunchedGalaxy).toHaveBeenCalledWith(99, 'guid');
  });

  it('rejects a galaxy that is not assigned to the commander', async () => {
    useSessionStore.setState({ user: user('guid', [12]), sessionGuid: 'guid' });

    const result = await useSessionStore.getState().enterGalaxy(99);

    expect(result).toBe(false);
    expect(useSessionStore.getState().status).toBe('authenticated-no-galaxy');
    expect(sectorumApi.playerLaunchedGalaxy).not.toHaveBeenCalled();
  });

  it('handles logout', () => {
    useSessionStore.getState().logout();
    expect(useSessionStore.getState().status).toBe('anonymous');
    expect(storage.clearSwarmSession).toHaveBeenCalled();
    expect(storage.clearSwarmGalaxy).toHaveBeenCalled();
  });
});
