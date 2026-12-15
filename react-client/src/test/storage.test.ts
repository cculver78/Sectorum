import { beforeEach, describe, expect, it } from 'vitest';
import { clearReactSession, loadReactSession, REACT_SESSION_KEY, saveReactSession } from '../storage';

describe('React storage isolation', () => {
  beforeEach(() => {
    window.localStorage.clear();
  });

  it('uses a React namespace and never touches Flutter session.json', () => {
    window.localStorage.setItem('session.json', '{"sessionGUID":"flutter-guid"}');
    saveReactSession('react-guid');

    expect(loadReactSession()).toBe('react-guid');
    expect(window.localStorage.getItem('session.json')).toBe('{"sessionGUID":"flutter-guid"}');
    expect(window.localStorage.getItem(REACT_SESSION_KEY)).toBe('react-guid');

    clearReactSession();
    expect(window.localStorage.getItem(REACT_SESSION_KEY)).toBeNull();
    expect(window.localStorage.getItem('session.json')).toBe('{"sessionGUID":"flutter-guid"}');
  });

  it('stores and retrieves theme hints under the sectorum.react namespace', async () => {
    const { loadReactThemeHint, saveReactThemeHint, REACT_THEME_HINT_KEY } = await import('../storage');
    expect(REACT_THEME_HINT_KEY).toBe('sectorum.react.themeHint');
    expect(loadReactThemeHint()).toBe('dark_electric');

    saveReactThemeHint('theme_amber_terminal');
    expect(window.localStorage.getItem('sectorum.react.themeHint')).toBe('theme_amber_terminal');
    expect(loadReactThemeHint()).toBe('theme_amber_terminal');
  });
});
