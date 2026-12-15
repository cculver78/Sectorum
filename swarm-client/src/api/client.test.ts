import { describe, expect, it, vi } from 'vitest';
import { SectorumApi, SectorumApiError } from './client';
import { ProtocolCodes } from './protocolCodes';
import { APP_SOURCE } from './protocol';

describe('SectorumApi', () => {
  it('sends the SWARM source and session header and surfaces access denial', async () => {
    const fetchImpl = vi.fn().mockResolvedValue({
      ok: true,
      text: async () => ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED,
    });
    const api = new SectorumApi('/api/', fetchImpl as unknown as typeof fetch);

    const request = api.command('getplayer', [42], 'session-guid');
    await expect(request)
      .rejects.toBeInstanceOf(SectorumApiError);
    await expect(request)
      .rejects.toMatchObject({ code: ProtocolCodes.ADVANCED_INTERFACE_UNAUTHORIZED });

    expect(fetchImpl).toHaveBeenCalledWith('/api/server/Command', expect.objectContaining({
      method: 'POST',
      credentials: 'omit',
      body: 'getplayer___TWALT___42',
      headers: expect.objectContaining({
        'App-Source': APP_SOURCE,
        'X-Sectorum-Session': 'session-guid',
      }),
    }));
  });

  it('does not treat a galaxy-list protocol failure as an empty list', async () => {
    const fetchImpl = vi.fn().mockResolvedValue({
      ok: true,
      text: async () => `${ProtocolCodes.FAILURE}|server-starting`,
    });
    const api = new SectorumApi('/api/', fetchImpl as unknown as typeof fetch);

    await expect(api.getGalaxies('session-guid'))
      .rejects.toMatchObject({ code: `${ProtocolCodes.FAILURE}|server-starting` });
  });
});
