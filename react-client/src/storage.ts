export const REACT_SESSION_KEY = 'sectorum.react.session';
export const REACT_GALAXY_KEY = 'sectorum.react.galaxy';
export const REACT_THEME_HINT_KEY = 'sectorum.react.themeHint';

export function loadReactThemeHint(): string {
  try {
    return window.localStorage.getItem(REACT_THEME_HINT_KEY) ?? 'dark_electric';
  } catch {
    return 'dark_electric';
  }
}

export function saveReactThemeHint(themeKey: string): void {
  try {
    window.localStorage.setItem(REACT_THEME_HINT_KEY, themeKey);
  } catch {
    // Storage may be unavailable in private browsing; in-memory state still works.
  }
}

export function loadReactSession(): string {
  try {
    return window.localStorage.getItem(REACT_SESSION_KEY) ?? '';
  } catch {
    return '';
  }
}

export function saveReactSession(sessionGuid: string): void {
  try {
    window.localStorage.setItem(REACT_SESSION_KEY, sessionGuid);
  } catch {
    // Storage may be unavailable in private browsing; the in-memory session still works.
  }
}

export function clearReactSession(): void {
  try {
    window.localStorage.removeItem(REACT_SESSION_KEY);
  } catch {
    // Nothing to do when storage is unavailable.
  }
}

export function loadReactGalaxy(): number | null {
  try {
    const raw = window.sessionStorage.getItem(REACT_GALAXY_KEY);
    if (!raw) return null;
    const parsed = parseInt(raw, 10);
    return isNaN(parsed) ? null : parsed;
  } catch {
    return null;
  }
}

export function saveReactGalaxy(galaxyId: number | null): void {
  try {
    if (galaxyId === null) {
      window.sessionStorage.removeItem(REACT_GALAXY_KEY);
    } else {
      window.sessionStorage.setItem(REACT_GALAXY_KEY, String(galaxyId));
    }
  } catch {
    // Ignore.
  }
}
