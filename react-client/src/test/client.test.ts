import { describe, expect, it, vi } from 'vitest';
import { SectorumApi } from '../api/client';
import { APP_SOURCE } from '../api/protocol';

describe('Sectorum API transport', () => {
  it('binds the default browser fetch implementation to the global object', async () => {
    const originalFetch = globalThis.fetch;
    const fetchSpy = vi.fn().mockResolvedValue(new Response('"1"', { status: 200 }));
    globalThis.fetch = fetchSpy as typeof fetch;
    try {
      await expect(new SectorumApi('/api/').postCommand('test', 'guid')).resolves.toBe('1');
      expect(fetchSpy).toHaveBeenCalledWith('/api/server/Command', expect.anything());
    } finally {
      globalThis.fetch = originalFetch;
    }
  });

  it('preserves a 29-character punctuated password in the login request body', async () => {
    const password = 'orbit-rail-29!Hecatomb!!-XyZ!';
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify({
      userID: 2,
      loginID: 'Hecatomb',
      sessionGUID: 'guid',
      galaxies: [],
    }), { status: 200 }));

    expect(password).toHaveLength(29);
    await new SectorumApi('/api/', fetchMock).login('Hecatomb', password);

    expect(fetchMock).toHaveBeenCalledWith('/api/server/Login', expect.objectContaining({
      method: 'POST',
      body: `Hecatomb___TW___${password}`,
    }));
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it('retries the classic 25-character form after a long password is rejected', async () => {
    const password = 'orbit-rail-29!Hecatomb!!-XyZ!';
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify('0'), { status: 200 }))
      .mockResolvedValueOnce(new Response(JSON.stringify({
        userID: 2,
        loginID: 'Hecatomb',
        sessionGUID: 'guid',
        galaxies: [],
      }), { status: 200 }));

    await expect(new SectorumApi('/api/', fetchMock).login('Hecatomb', password))
      .resolves.toEqual(expect.objectContaining({ loginID: 'Hecatomb' }));

    expect((fetchMock.mock.calls[0][1] as RequestInit).body).toBe(
      `Hecatomb___TW___${password}`,
    );
    expect((fetchMock.mock.calls[1][1] as RequestInit).body).toBe(
      `Hecatomb___TW___${password.slice(0, 25)}`,
    );
  });

  it('does not retry a password longer than the account maximum', async () => {
    const password = 'x'.repeat(101);
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify('0'), { status: 200 }));

    await expect(new SectorumApi('/api/', fetchMock).login('Hecatomb', password))
      .rejects.toThrow('Invalid login credentials.');

    expect(password).toHaveLength(101);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it('uses POST command bodies and never puts an authenticated session in the URL', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify([{ galaxyID: 1, galaxyName: 'Test' }]), { status: 200 }));
    await new SectorumApi('/api/', fetchMock).getGalaxies('guid');
    expect(fetchMock).toHaveBeenCalledWith('/api/server/Command', expect.objectContaining({
      method: 'POST', body: 'getgalaxynames___TWALT___',
      headers: expect.objectContaining({ 'X-Sectorum-Session': 'guid', 'App-Source': APP_SOURCE }),
    }));
  });

  it('posts public activity and can page through results', async () => {
    const firstPage = Array.from({ length: 50 }, (_, index) => ({ galaxyLogID: index + 1, galaxyName: 'Test', message: `Activity ${index + 1}` }));
    const secondPage = [{ galaxyLogID: 51, galaxyName: 'Test', message: 'Current activity' }];
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify(firstPage), { status: 200 }))
      .mockResolvedValueOnce(new Response(JSON.stringify(secondPage), { status: 200 }));
    await expect(new SectorumApi('/api/', fetchMock).getPublicGalaxyActivity()).resolves.toHaveLength(51);
    expect((fetchMock.mock.calls[0][1] as RequestInit).body).toBe('getgalaxylogmessages___TWALT___0|0|0');
    expect((fetchMock.mock.calls[1][1] as RequestInit).body).toBe('getgalaxylogmessages___TWALT___0|50|0');
  });

  it('records galaxy arrival and departure presence events', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response('"1"', { status: 200 }))
      .mockResolvedValueOnce(new Response('"1"', { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    await expect(api.playerLaunchedGalaxy(7, 'guid')).resolves.toBe('1');
    await expect(api.playerLeftGalaxy(7, 'guid')).resolves.toBe('1');

    expect((fetchMock.mock.calls[0][1] as RequestInit).body).toBe('playerlaunchedgalaxy___TWALT___7');
    expect((fetchMock.mock.calls[1][1] as RequestInit).body).toBe('playerleftgalaxy___TWALT___7');
    expect((fetchMock.mock.calls[0][1] as RequestInit).headers).toEqual(
      expect.objectContaining({ 'X-Sectorum-Session': 'guid' }),
    );
  });

  it('posts authenticated mutations with a session header', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response('"1"', { status: 200 }));
    await expect(new SectorumApi('/api/', fetchMock).jettisonCargo(7, 42, 99, 'organics', 12, 'guid')).resolves.toBe('1');
    expect(fetchMock).toHaveBeenCalledWith('/api/server/Command', expect.objectContaining({
      method: 'POST', body: 'jettisoncargo___TWALT___7|42|99|organics|0|12',
      headers: expect.objectContaining({ 'X-Sectorum-Session': 'guid' }),
    }));
  });

  it('loads and parses personal events waiting since the last login', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify([
      {
        galaxyLogID: 17,
        galaxyID: 7,
        galaxyName: 'Test Galaxy',
        playerID: 42,
        logDate: '2026-08-25T12:00:00Z',
        message: 'Your ship was towed.',
      },
    ]), { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    await expect(api.getNewsSinceLastLogin(7, 'guid')).resolves.toEqual([
      expect.objectContaining({ galaxyLogID: 17, message: 'Your ship was towed.' }),
    ]);
    expect((fetchMock.mock.calls[0][1] as RequestInit).body).toBe(
      'newssincelastlogin___TWALT___7',
    );
  });

  it('loads retained personal news through the authenticated galaxy-log search', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify([
      {
        galaxyLogID: 18,
        galaxyID: 7,
        galaxyName: 'Test Galaxy',
        playerID: 42,
        logDate: '2026-08-26T12:00:00Z',
        message: 'A player damaged your mine.',
      },
    ]), { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    await expect(api.getPersonalNews(7, 30, 'guid')).resolves.toEqual([
      expect.objectContaining({ galaxyLogID: 18, message: 'A player damaged your mine.' }),
    ]);
    expect((fetchMock.mock.calls[0][1] as RequestInit).body).toMatch(
      /^searchgalaxylog___TWALT___7\|\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\|PersonalNews$/,
    );
  });

  it('authenticates cloak activation and preserves its inventory-id response', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response('"321"', { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    await expect(api.ship.activateCloakingDevice(7, 42, 'guid')).resolves.toBe('321');
    expect(fetchMock).toHaveBeenCalledWith('/api/server/Command', expect.objectContaining({
      method: 'POST',
      body: 'activatecloakingdevice___TWALT___7|42',
      headers: expect.objectContaining({ 'X-Sectorum-Session': 'guid' }),
    }));
  });

  it('posts the current ship password update through the authenticated ship command', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response('"1"', { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    await expect(api.ship.setShipPassword(7, 42, 'password-hash', 'guid')).resolves.toBe('1');
    expect(fetchMock).toHaveBeenCalledWith('/api/server/Command', expect.objectContaining({
      method: 'POST',
      body: 'setshippassword___TWALT___7|42|password-hash',
      headers: expect.objectContaining({ 'X-Sectorum-Session': 'guid' }),
    }));
  });

  it('serializes planet claim modes as the integer flags expected by the server', async () => {
    const fetchMock = vi.fn().mockImplementation(
      async () => new Response('"1|0|5"', { status: 200 }),
    );
    const api = new SectorumApi('/api/', fetchMock);

    await api.planet.savePlanetClaim(7, 42, 99, true, false, 'guid');
    await api.planet.savePlanetClaim(7, 42, 99, false, true, 'guid');

    expect((fetchMock.mock.calls[0][1] as RequestInit).body).toBe(
      'saveplanetclaim___TWALT___7|42|99|1|0',
    );
    expect((fetchMock.mock.calls[1][1] as RequestInit).body).toBe(
      'saveplanetclaim___TWALT___7|42|99|0|1',
    );
  });

  it('loads full admin galaxy settings and preserves the legacy update payload format', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify({
        galaxyID: 7,
        galaxyName: 'Test Galaxy',
        seed: 123,
        eliminationMode: 2,
        propertyTypes: { primary: 'turnsPerDay,portUpgradeCost' },
        properties: { turnsPerDay: '2000', portUpgradeCost: '15000' },
      }), { status: 200 }))
      .mockResolvedValueOnce(new Response(JSON.stringify('SUCCESS'), { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    const galaxy = await api.admin.getGalaxy(7, 'guid');
    await api.admin.updateGalaxy('galaxyID=7¦galaxyName=Renamed Galaxy', 'guid');

    expect(galaxy.seed).toBe(123);
    expect(galaxy.propertyTypes?.primary).toBe('turnsPerDay,portUpgradeCost');
    expect((fetchMock.mock.calls[0][1] as RequestInit).body).toBe('getgalaxy___TWALT___7|1');
    expect((fetchMock.mock.calls[1][1] as RequestInit).body).toBe('updategalaxy___TWALT___galaxyID=7¦galaxyName=Renamed Galaxy');
  });

  it('runs Big Bang generation through the admin API', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify('SUCCESS'), { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    await expect(api.admin.runBigBang(7, 'guid')).resolves.toBe('SUCCESS');
    expect((fetchMock.mock.calls[0][1] as RequestInit).body).toBe('runbigbang___TWALT___7');
  });

  it('re-registers a ship through the ship API', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response(JSON.stringify('1'), { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    await expect(api.ship.reRegisterShip(7, 42, 'New Horizon', 'guid')).resolves.toBe('1');
    expect((fetchMock.mock.calls[0][1] as RequestInit).body).toBe('reregistership___TWALT___7|42|New Horizon');
  });

  it('reuses the request ID after a connection failure', async () => {
    const fetchMock = vi.fn()
      .mockRejectedValueOnce(new TypeError('network unavailable'))
      .mockResolvedValueOnce(new Response('"1"', { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    await expect(api.command('jettisoncargo', [7, 42, 99, 'organics', 0, 12], 'guid')).rejects.toThrow();
    await expect(api.command('jettisoncargo', [7, 42, 99, 'organics', 0, 12], 'guid')).resolves.toBe('1');

    const firstHeaders = (fetchMock.mock.calls[0][1] as RequestInit).headers as Record<string, string>;
    const retryHeaders = (fetchMock.mock.calls[1][1] as RequestInit).headers as Record<string, string>;
    expect(firstHeaders['X-Sectorum-Request-Id']).toBeTruthy();
    expect(retryHeaders['X-Sectorum-Request-Id']).toBe(firstHeaders['X-Sectorum-Request-Id']);
  });

  it('coalesces simultaneous duplicate commands', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response('"1"', { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);

    const first = api.command('repayloan', [7, 500], 'guid');
    const duplicate = api.command('repayloan', [7, 500], 'guid');

    await expect(Promise.all([first, duplicate])).resolves.toEqual(['1', '1']);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it('formats command and session-resume requests without a GUID payload field', async () => {
    const fetchMock = vi.fn()
      .mockResolvedValueOnce(new Response(JSON.stringify('1'), { status: 200 }))
      .mockResolvedValueOnce(new Response(JSON.stringify({ userID: 2, loginID: 'pilot', sessionGUID: 'guid', galaxies: [] }), { status: 200 }));
    const api = new SectorumApi('/api/', fetchMock);
    await api.postCommand('joingalaxy', 'guid', [1, 'name___TW___name', 'ship']);
    await api.resumeSession('guid');
    expect((fetchMock.mock.calls[0][1] as RequestInit).body).toBe('joingalaxy___TWALT___1|name___TW___name|ship');
    expect((fetchMock.mock.calls[1][1] as RequestInit).body).toBe('resumesession___TWALT___');
  });

  it('sends X-Sectorum-Session for upload flows', async () => {
    const fetchMock = vi.fn().mockResolvedValue(new Response('ok', { status: 200 }));
    await new SectorumApi('/api/', fetchMock).upload('api/logos/upload', new File(['logo'], 'logo.png'), 'guid');
    expect((fetchMock.mock.calls[0][1] as RequestInit).headers).toEqual({ 'App-Source': APP_SOURCE, 'X-Sectorum-Session': 'guid' });
  });
});
