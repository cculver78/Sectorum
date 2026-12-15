import type { SectorumApi } from './client';
import { parseJsonPayload } from './protocol';

export interface ThemeStatusResponse {
  selectedTheme: string;
  ownedThemes: string[];
  isAdmin?: boolean;
  catalog: ThemeCatalogEntry[];
}

export interface ThemeCatalogEntry {
  key: string;
  displayName: string;
  isFree: boolean;
  isOwned: boolean;
  price: string | null;
  amountMinorUnits: number;
  currency: string;
  available: boolean;
}

export interface SelectThemeResponse {
  success: boolean;
  selectedTheme: string;
  error?: string;
  message?: string;
}

export class ThemeApi {
  constructor(private readonly api: SectorumApi) {}

  async getThemeStatus(sessionGuid = ''): Promise<ThemeStatusResponse> {
    const response = await this.api.command('getthemestatus', [], sessionGuid);
    return parseJsonPayload<ThemeStatusResponse>(response);
  }

  async selectTheme(themeKey: string, sessionGuid = ''): Promise<SelectThemeResponse> {
    const response = await this.api.command('selecttheme', [themeKey], sessionGuid);
    return parseJsonPayload<SelectThemeResponse>(response);
  }
}
