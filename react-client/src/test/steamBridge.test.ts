import { describe, expect, it } from 'vitest';
import { getSteamStatus, IS_STEAM_BUILD } from '../platform/steamBridge';

describe('Steam bridge build separation', () => {
  it('keeps browser and standalone test builds outside the Steam bridge', async () => {
    expect(IS_STEAM_BUILD).toBe(false);
    await expect(getSteamStatus()).resolves.toEqual({
      enabled: false,
      initialized: false,
      loggedOn: false,
      appId: null,
      steamId64: null,
      personaName: null,
      issue: null,
    });
  });
});
