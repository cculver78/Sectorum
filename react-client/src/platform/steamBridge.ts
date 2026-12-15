import { IS_DESKTOP_BUILD } from './desktopLinks';

export const IS_STEAM_BUILD = import.meta.env.VITE_STEAM_BUILD === 'true';

export interface SteamStatus {
  enabled: boolean;
  initialized: boolean;
  loggedOn: boolean;
  appId: number | null;
  steamId64: string | null;
  personaName: string | null;
  issue: string | null;
}

const STEAM_DISABLED_STATUS: SteamStatus = {
  enabled: false,
  initialized: false,
  loggedOn: false,
  appId: null,
  steamId64: null,
  personaName: null,
  issue: null,
};

/** Read optional Steam initialization and account diagnostics from the Steam desktop build. */
export async function getSteamStatus(): Promise<SteamStatus> {
  if (!IS_DESKTOP_BUILD || !IS_STEAM_BUILD) return STEAM_DISABLED_STATUS;

  const { invoke } = await import('@tauri-apps/api/core');
  return invoke<SteamStatus>('steam_status');
}
