import { create } from 'zustand';
import { sectorumApi } from '../api/client';
import type { ThemeCatalogEntry } from '../api/themeApi';
import { loadReactThemeHint, saveReactThemeHint } from '../storage';
import { DEFAULT_THEME_KEY, getThemeByKey, isThemeOwned } from '../features/theme/themeRegistry';
import { useSessionStore } from './stores';

interface ThemeState {
  selectedTheme: string;
  previewTheme: string | null;
  ownedThemeKeys: string[];
  isAdmin: boolean;
  themeCatalog: Record<string, ThemeCatalogEntry>;
  loading: boolean;
  saving: boolean;
  error: string;

  initTheme: () => void;
  applyThemeToDom: (themeKey: string) => void;
  setPreviewTheme: (themeKey: string) => void;
  cancelPreview: () => void;
  selectTheme: (themeKey: string) => Promise<boolean>;
  loadThemeStatus: () => Promise<void>;
  buyTheme: (themeKey: string) => Promise<void>;
  syncUserTheme: (themeKey?: string) => void;
  clearError: () => void;
}

function applyDomTheme(themeKey: string) {
  if (typeof document !== 'undefined' && document.documentElement) {
    document.documentElement.setAttribute('data-theme', themeKey);
  }
}

export const useThemeStore = create<ThemeState>((set, get) => ({
  selectedTheme: DEFAULT_THEME_KEY,
  previewTheme: null,
  ownedThemeKeys: [],
  isAdmin: false,
  themeCatalog: {},
  loading: false,
  saving: false,
  error: '',

  initTheme: () => {
    const hint = loadReactThemeHint();
    const validated = getThemeByKey(hint).key;
    set({
      selectedTheme: validated,
      previewTheme: null,
      ownedThemeKeys: [],
      isAdmin: false,
      themeCatalog: {},
      loading: false,
      saving: false,
      error: '',
    });
    applyDomTheme(validated);
  },

  applyThemeToDom: (themeKey: string) => {
    applyDomTheme(themeKey);
  },

  setPreviewTheme: (themeKey: string) => {
    const theme = getThemeByKey(themeKey);
    set({ previewTheme: theme.key, error: '' });
    applyDomTheme(theme.key);
  },

  cancelPreview: () => {
    const { selectedTheme } = get();
    set({ previewTheme: null, error: '' });
    applyDomTheme(selectedTheme);
  },

  selectTheme: async (themeKey: string) => {
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!sessionGuid) {
      set({ error: 'You must be signed in to select a theme.' });
      return false;
    }

    set({ saving: true, error: '' });
    try {
      const response = await sectorumApi.theme.selectTheme(themeKey, sessionGuid);
      if (response.success) {
        const effective = response.selectedTheme || DEFAULT_THEME_KEY;
        set({
          selectedTheme: effective,
          previewTheme: null,
          saving: false,
          error: '',
        });
        applyDomTheme(effective);
        saveReactThemeHint(effective);

        const sessionUser = useSessionStore.getState().user;
        if (sessionUser) {
          useSessionStore.setState({
            user: { ...sessionUser, selectedTheme: effective },
          });
        }
        return true;
      } else {
        const { selectedTheme } = get();
        applyDomTheme(selectedTheme);
        set({
          previewTheme: null,
          saving: false,
          error: response.error || response.message || 'Theme selection was not accepted by the server.',
        });
        return false;
      }
    } catch (err: unknown) {
      const { selectedTheme } = get();
      applyDomTheme(selectedTheme);
      const msg = err instanceof Error ? err.message : 'Theme selection failed.';
      set({
        previewTheme: null,
        saving: false,
        error: msg,
      });
      return false;
    }
  },

  loadThemeStatus: async () => {
    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!sessionGuid) {
      return;
    }

    set({ loading: true, error: '', isAdmin: false });
    try {
      const status = await sectorumApi.theme.getThemeStatus(sessionGuid);
      if (useSessionStore.getState().sessionGuid !== sessionGuid) return;
      const effectiveTheme = status.selectedTheme || DEFAULT_THEME_KEY;
      const themeCatalog = Object.fromEntries(
        (status.catalog ?? []).map((entry) => [entry.key.toLowerCase(), entry]),
      );
      set({
        selectedTheme: effectiveTheme,
        ownedThemeKeys: status.ownedThemes || [],
        isAdmin: status.isAdmin === true,
        themeCatalog,
        loading: false,
      });

      // If user is not currently previewing another theme, keep DOM in sync
      if (!get().previewTheme) {
        applyDomTheme(effectiveTheme);
      }
      saveReactThemeHint(effectiveTheme);
    } catch (err: unknown) {
      if (useSessionStore.getState().sessionGuid !== sessionGuid) return;
      set({
        loading: false,
        error: err instanceof Error ? err.message : 'Failed to load theme status.',
      });
    }
  },

  buyTheme: async (themeKey: string) => {
    const theme = getThemeByKey(themeKey);
    if (!theme.isPremium || isThemeOwned(theme.key, get().ownedThemeKeys)) {
      set({ error: 'This theme is not available for purchase.' });
      return;
    }

    const catalogEntry = get().themeCatalog[theme.key.toLowerCase()];
    if (!catalogEntry?.available) {
      set({ error: 'This theme is not currently available for purchase.' });
      return;
    }

    const sessionGuid = useSessionStore.getState().sessionGuid;
    if (!sessionGuid) {
      set({ error: 'You must be signed in to purchase a theme.' });
      return;
    }

    set({ saving: true, error: '' });
    try {
      const checkoutUrl = await sectorumApi.billing.startCheckout(themeKey, sessionGuid);
      if (checkoutUrl && checkoutUrl.startsWith('https://')) {
        window.location.href = checkoutUrl;
      } else {
        set({
          saving: false,
          error: checkoutUrl || 'Failed to start Stripe checkout session.',
        });
      }
    } catch (err: unknown) {
      set({
        saving: false,
        error: err instanceof Error ? err.message : 'Purchase initialization failed.',
      });
    }
  },

  syncUserTheme: (themeKey?: string) => {
    if (!themeKey) return;
    const current = get().selectedTheme;
    if (themeKey !== current) {
      set({ selectedTheme: themeKey });
      if (!get().previewTheme) {
        applyDomTheme(themeKey);
      }
      saveReactThemeHint(themeKey);
    }
  },

  clearError: () => set({ error: '' }),
}));

// Session change listener: Keep user theme in sync with authoritative server state
let observedUserTheme: string | undefined = undefined;
let observedSessionGuid = useSessionStore.getState().sessionGuid;

useSessionStore.subscribe((state) => {
  if (state.sessionGuid !== observedSessionGuid) {
    observedSessionGuid = state.sessionGuid;
    if (state.sessionGuid) {
      void useThemeStore.getState().loadThemeStatus();
    } else {
      // Revert to hint or default on sign out
      useThemeStore.getState().initTheme();
    }
  }

  const userTheme = state.user?.selectedTheme;
  if (userTheme && userTheme !== observedUserTheme) {
    observedUserTheme = userTheme;
    useThemeStore.getState().syncUserTheme(userTheme);
  }
});
