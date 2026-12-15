export interface ThemeDefinition {
  key: string;
  name: string;
  description: string;
  isPremium: boolean;
  priceDisplay?: string;
  swatches: {
    bg: string;
    surface: string;
    primary: string;
    accent: string;
    text: string;
  };
  semanticNote?: string;
}

export const DEFAULT_THEME_KEY = 'dark_electric';

export const THEME_REGISTRY: ThemeDefinition[] = [
  {
    key: 'dark_electric',
    name: 'Dark Electric',
    description: 'Standard Sectorum telemetry console. Cyan primary with deep slate-blue surfaces. Free and active by default.',
    isPremium: false,
    swatches: {
      bg: '#070d14',
      surface: '#091724',
      primary: '#79e6ff',
      accent: '#55d9ff',
      text: '#edf6ff',
    },
  },
  {
    key: 'theme_amber_terminal',
    name: 'Amber Terminal',
    description: 'Warm monochrome cathode amber display inspired by vintage tactical computing terminals.',
    isPremium: true,
    priceDisplay: '$1.00',
    swatches: {
      bg: '#0c0a06',
      surface: '#1c1304',
      primary: '#ffb834',
      accent: '#ff9100',
      text: '#fff2cc',
    },
  },
  {
    key: 'theme_green_phosphor',
    name: 'Green Phosphor',
    description: 'High-contrast P1 phosphor radar console with vivid green glow and deep obsidian framing.',
    isPremium: true,
    priceDisplay: '$1.00',
    swatches: {
      bg: '#040d07',
      surface: '#072210',
      primary: '#47f58a',
      accent: '#00ff66',
      text: '#d8ffde',
    },
  },
  {
    key: 'theme_federation_blue',
    name: 'Federation Blue',
    description: 'Command deck naval bridge interface with deep indigo surfaces and crisp cerulean indicators.',
    isPremium: true,
    priceDisplay: '$1.00',
    swatches: {
      bg: '#060b16',
      surface: '#0d2042',
      primary: '#60a5fa',
      accent: '#2e75e6',
      text: '#e6f0ff',
    },
  },
  {
    key: 'theme_nebula_purple',
    name: 'Nebula Purple',
    description: 'Deep void violet with shimmering interstellar magenta accents and ultraviolet telemetry.',
    isPremium: true,
    priceDisplay: '$1.00',
    swatches: {
      bg: '#0c0617',
      surface: '#21113c',
      primary: '#c084fc',
      accent: '#e056fd',
      text: '#f5edff',
    },
  },
  {
    key: 'theme_crimson_pirate',
    name: 'Crimson Pirate',
    description: 'Outlaw raider terminal with garnet chrome and burnished brass. Danger alerts remain distinct neon hazard red.',
    isPremium: true,
    priceDisplay: '$1.00',
    swatches: {
      bg: '#100708',
      surface: '#1f0e12',
      primary: '#d63353',
      accent: '#d97706',
      text: '#ffebeb',
    },
    semanticNote: 'Garnet aesthetic with isolated hazard red for combat & tactical danger.',
  },
  {
    key: 'theme_retro_bbs',
    name: 'Retro BBS',
    description: 'Pitch black EGA/CGA 16-color ANSI console styling with high-voltage cyan and amber glow.',
    isPremium: true,
    priceDisplay: '$1.00',
    swatches: {
      bg: '#050810',
      surface: '#0d121c',
      primary: '#ffff55',
      accent: '#55ffff',
      text: '#e0e0e0',
    },
  },
];

export function getThemeByKey(key?: string): ThemeDefinition {
  if (!key) return THEME_REGISTRY[0];
  const found = THEME_REGISTRY.find((t) => t.key.toLowerCase() === key.toLowerCase());
  return found ?? THEME_REGISTRY[0];
}

export function isThemeOwned(key: string, ownedKeys: string[]): boolean {
  if (key === DEFAULT_THEME_KEY) return true;
  return ownedKeys.some((k) => k.toLowerCase() === key.toLowerCase());
}
