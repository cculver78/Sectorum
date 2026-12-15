import { useCallback, useEffect, useState } from 'react';

export const SWARM_WINDOW_IDS = ['sector', 'console', 'ship', 'port', 'events', 'contacts'] as const;
export type SwarmWindowId = (typeof SWARM_WINDOW_IDS)[number];

export interface WindowLayout {
  x: number;
  y: number;
  width: number;
  height: number;
  zIndex: number;
  isMinimized?: boolean;
}

export type WindowLayouts = Record<SwarmWindowId, WindowLayout>;

export type WindowLayoutPatch = Partial<Pick<WindowLayout, 'x' | 'y' | 'width' | 'height' | 'isMinimized'>>;

export const MIN_WINDOW_WIDTH = 240;
export const MIN_WINDOW_HEIGHT = 160;
export const MIN_MINIMIZED_HEIGHT = 28;
export const WINDOW_LAYOUT_STORAGE_PREFIX = 'swarm_window_layout_v1';

const DESKTOP_MARGIN = 10;
const DESKTOP_GAP = 10;
const DESKTOP_TOP = 30;

function getViewportWidth(): number {
  return typeof window === 'undefined' ? 1024 : window.innerWidth;
}

function getViewportHeight(): number {
  return typeof window === 'undefined' ? 768 : window.innerHeight;
}

function clamp(value: number, minimum: number, maximum: number): number {
  return Math.min(Math.max(value, minimum), maximum);
}

function numberOr(value: unknown, fallback: number): number {
  return typeof value === 'number' && Number.isFinite(value) ? value : fallback;
}

function layout(x: number, y: number, width: number, height: number, zIndex: number): WindowLayout {
  return { x, y, width, height, zIndex };
}

export function getWindowLayoutStorageKey(userId?: number | null): string {
  const userKey = Number.isInteger(userId) && (userId ?? 0) > 0 ? String(userId) : 'default';
  return `${WINDOW_LAYOUT_STORAGE_PREFIX}:${userKey}`;
}

export function createDefaultWindowLayouts(
  viewportWidth = getViewportWidth(),
  viewportHeight = getViewportHeight(),
): WindowLayouts {
  const columnWidth = Math.max(
    MIN_WINDOW_WIDTH,
    (viewportWidth - (DESKTOP_MARGIN * 2) - (DESKTOP_GAP * 2)) / 3,
  );
  const rowHeight = Math.max(
    MIN_WINDOW_HEIGHT,
    (viewportHeight - DESKTOP_TOP - DESKTOP_MARGIN - DESKTOP_GAP) / 2,
  );
  const columnX = (column: number) => DESKTOP_MARGIN + (column * (columnWidth + DESKTOP_GAP));
  const bottomY = DESKTOP_TOP + rowHeight + DESKTOP_GAP;

  return {
    sector: layout(columnX(0), DESKTOP_TOP, columnWidth, rowHeight, 1),
    console: layout(columnX(1), DESKTOP_TOP, columnWidth, rowHeight, 6),
    ship: layout(columnX(2), DESKTOP_TOP, columnWidth, rowHeight, 2),
    port: layout(columnX(0), bottomY, columnWidth, rowHeight, 3),
    events: layout(columnX(1), bottomY, columnWidth, rowHeight, 4),
    contacts: layout(columnX(2), bottomY, columnWidth, rowHeight, 5),
  };
}

export function createWideConsoleWindowLayouts(
  viewportWidth = getViewportWidth(),
  viewportHeight = getViewportHeight(),
): WindowLayouts {
  const availableWidth = Math.max(0, viewportWidth - (DESKTOP_MARGIN * 2));
  const availableHeight = Math.max(0, viewportHeight - DESKTOP_TOP - DESKTOP_MARGIN);
  const rowHeight = Math.max(MIN_WINDOW_HEIGHT, (availableHeight - DESKTOP_GAP) / 2);

  // Top row: Sector (25%), Console (50%), Ship (25%)
  const sideWidth = Math.max(MIN_WINDOW_WIDTH, (availableWidth - (DESKTOP_GAP * 2)) * 0.25);
  const consoleWidth = Math.max(MIN_WINDOW_WIDTH, availableWidth - (sideWidth * 2) - (DESKTOP_GAP * 2));
  const sectorX = DESKTOP_MARGIN;
  const consoleX = sectorX + sideWidth + DESKTOP_GAP;
  const shipX = consoleX + consoleWidth + DESKTOP_GAP;

  // Bottom row: Port, Events, Contacts (each 33.3%)
  const bottomWidth = Math.max(MIN_WINDOW_WIDTH, (availableWidth - (DESKTOP_GAP * 2)) / 3);
  const bottomY = DESKTOP_TOP + rowHeight + DESKTOP_GAP;

  return {
    sector: layout(sectorX, DESKTOP_TOP, sideWidth, rowHeight, 1),
    console: layout(consoleX, DESKTOP_TOP, consoleWidth, rowHeight, 6),
    ship: layout(shipX, DESKTOP_TOP, sideWidth, rowHeight, 2),
    port: layout(DESKTOP_MARGIN, bottomY, bottomWidth, rowHeight, 3),
    events: layout(DESKTOP_MARGIN + bottomWidth + DESKTOP_GAP, bottomY, bottomWidth, rowHeight, 4),
    contacts: layout(DESKTOP_MARGIN + (bottomWidth * 2) + (DESKTOP_GAP * 2), bottomY, bottomWidth, rowHeight, 5),
  };
}

export function createCompactWindowLayouts(
  viewportWidth = getViewportWidth(),
  viewportHeight = getViewportHeight(),
): WindowLayouts {
  const availableWidth = Math.max(0, viewportWidth - (DESKTOP_MARGIN * 2));
  const availableHeight = Math.max(0, viewportHeight - DESKTOP_TOP - DESKTOP_MARGIN);
  const colWidth = Math.max(MIN_WINDOW_WIDTH, (availableWidth - DESKTOP_GAP) / 2);
  const rowHeight = Math.max(MIN_WINDOW_HEIGHT, (availableHeight - (DESKTOP_GAP * 2)) / 3);

  const col1X = DESKTOP_MARGIN;
  const col2X = DESKTOP_MARGIN + colWidth + DESKTOP_GAP;

  return {
    sector: layout(col1X, DESKTOP_TOP, colWidth, rowHeight, 1),
    port: layout(col1X, DESKTOP_TOP + rowHeight + DESKTOP_GAP, colWidth, rowHeight, 3),
    events: layout(col1X, DESKTOP_TOP + (rowHeight * 2) + (DESKTOP_GAP * 2), colWidth, rowHeight, 4),
    console: layout(col2X, DESKTOP_TOP, colWidth, rowHeight, 6),
    ship: layout(col2X, DESKTOP_TOP + rowHeight + DESKTOP_GAP, colWidth, rowHeight, 2),
    contacts: layout(col2X, DESKTOP_TOP + (rowHeight * 2) + (DESKTOP_GAP * 2), colWidth, rowHeight, 5),
  };
}

export function clampWindowLayout(
  windowLayout: WindowLayout,
  viewportWidth = getViewportWidth(),
  viewportHeight = getViewportHeight(),
  minimumWidth = MIN_WINDOW_WIDTH,
  minimumHeight = MIN_WINDOW_HEIGHT,
  isMinimized = windowLayout.isMinimized ?? false,
): WindowLayout {
  const availableWidth = Math.max(0, viewportWidth);
  const availableHeight = Math.max(0, viewportHeight);
  const width = clamp(
    numberOr(windowLayout.width, minimumWidth),
    minimumWidth,
    Math.max(minimumWidth, availableWidth - (DESKTOP_MARGIN * 2)),
  );
  const height = clamp(
    numberOr(windowLayout.height, minimumHeight),
    minimumHeight,
    Math.max(minimumHeight, availableHeight - DESKTOP_TOP - DESKTOP_MARGIN),
  );
  const maxX = Math.max(DESKTOP_MARGIN, availableWidth - DESKTOP_MARGIN - width);
  const effectiveHeight = isMinimized ? MIN_MINIMIZED_HEIGHT : height;
  const maxY = Math.max(DESKTOP_TOP, availableHeight - DESKTOP_MARGIN - effectiveHeight);

  return {
    x: clamp(numberOr(windowLayout.x, DESKTOP_MARGIN), DESKTOP_MARGIN, maxX),
    y: clamp(numberOr(windowLayout.y, DESKTOP_TOP), DESKTOP_TOP, maxY),
    width,
    height,
    zIndex: Math.max(1, Math.round(numberOr(windowLayout.zIndex, 1))),
    isMinimized: Boolean(isMinimized),
  };
}

export function clampWindowLayouts(
  layouts: WindowLayouts,
  viewportWidth = getViewportWidth(),
  viewportHeight = getViewportHeight(),
): WindowLayouts {
  return SWARM_WINDOW_IDS.reduce((result, id) => {
    result[id] = clampWindowLayout(layouts[id] || createDefaultWindowLayouts()[id], viewportWidth, viewportHeight);
    return result;
  }, {} as WindowLayouts);
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

export function exportWindowLayoutsJson(layouts: WindowLayouts): string {
  return JSON.stringify(layouts, null, 2);
}

export function importWindowLayoutsJson(
  raw: string,
  viewportWidth = getViewportWidth(),
  viewportHeight = getViewportHeight(),
): { success: boolean; error?: string; layouts?: WindowLayouts } {
  try {
    let cleanRaw = raw.trim();
    if (cleanRaw.includes('layout=')) {
      const match = cleanRaw.match(/layout=([^&#]+)/);
      if (match && match[1]) {
        cleanRaw = decodeURIComponent(match[1]);
        try {
          if (!cleanRaw.startsWith('{')) {
            cleanRaw = atob(cleanRaw);
          }
        } catch {
          // ignore base64 decode failure and try raw
        }
      }
    }

    const parsed: unknown = JSON.parse(cleanRaw);
    if (!isRecord(parsed)) {
      return { success: false, error: 'Layout JSON must be an object containing window definitions.' };
    }

    const recognizedCount = SWARM_WINDOW_IDS.filter((id) => isRecord(parsed[id])).length;
    if (recognizedCount === 0) {
      return { success: false, error: 'No valid window definitions (sector, console, ship, port, events, contacts) found in JSON.' };
    }

    const defaults = createDefaultWindowLayouts(viewportWidth, viewportHeight);
    const imported = SWARM_WINDOW_IDS.reduce((result, id) => {
      const saved = parsed[id];
      if (!isRecord(saved)) {
        result[id] = defaults[id];
      } else {
        result[id] = clampWindowLayout({
          x: numberOr(saved.x, defaults[id].x),
          y: numberOr(saved.y, defaults[id].y),
          width: numberOr(saved.w ?? saved.width, defaults[id].width),
          height: numberOr(saved.h ?? saved.height, defaults[id].height),
          zIndex: numberOr(saved.z ?? saved.zIndex, defaults[id].zIndex),
        }, viewportWidth, viewportHeight);
      }
      return result;
    }, {} as WindowLayouts);

    return { success: true, layouts: imported };
  } catch (err) {
    return { success: false, error: `Invalid layout JSON: ${err instanceof Error ? err.message : String(err)}` };
  }
}

export function createShareableLayoutUrl(layouts: WindowLayouts): string {
  if (typeof window === 'undefined') return '';
  const compact = SWARM_WINDOW_IDS.reduce((acc, id) => {
    acc[id] = {
      x: Math.round(layouts[id].x),
      y: Math.round(layouts[id].y),
      w: Math.round(layouts[id].width),
      h: Math.round(layouts[id].height),
      z: Math.round(layouts[id].zIndex),
    };
    return acc;
  }, {} as Record<string, { x: number; y: number; w: number; h: number; z: number }>);

  const base64 = btoa(JSON.stringify(compact));
  const url = new URL(window.location.href);
  url.hash = `layout=${encodeURIComponent(base64)}`;
  return url.toString();
}

export function loadLayoutFromUrl(
  viewportWidth = getViewportWidth(),
  viewportHeight = getViewportHeight(),
): WindowLayouts | null {
  if (typeof window === 'undefined') return null;

  try {
    let payload = '';
    if (window.location.hash.includes('layout=')) {
      const match = window.location.hash.match(/layout=([^&]+)/);
      if (match && match[1]) payload = decodeURIComponent(match[1]);
    } else if (window.location.search.includes('layout=')) {
      const match = window.location.search.match(/layout=([^&]+)/);
      if (match && match[1]) payload = decodeURIComponent(match[1]);
    }

    if (!payload) return null;

    let jsonStr = payload;
    try {
      if (!jsonStr.startsWith('{')) {
        jsonStr = atob(jsonStr);
      }
    } catch {
      // not base64, fallback to raw
    }

    const parsed: unknown = JSON.parse(jsonStr);
    if (!isRecord(parsed)) return null;

    const defaults = createDefaultWindowLayouts(viewportWidth, viewportHeight);
    const loaded = SWARM_WINDOW_IDS.reduce((result, id) => {
      const saved = parsed[id];
      if (!isRecord(saved)) {
        result[id] = defaults[id];
      } else {
        result[id] = clampWindowLayout({
          x: numberOr(saved.x, defaults[id].x),
          y: numberOr(saved.y, defaults[id].y),
          width: numberOr(saved.w ?? saved.width, defaults[id].width),
          height: numberOr(saved.h ?? saved.height, defaults[id].height),
          zIndex: numberOr(saved.z ?? saved.zIndex, defaults[id].zIndex),
        }, viewportWidth, viewportHeight);
      }
      return result;
    }, {} as WindowLayouts);

    // Clean hash or query parameter without page reload
    try {
      const url = new URL(window.location.href);
      url.hash = '';
      if (url.searchParams.has('layout')) {
        url.searchParams.delete('layout');
      }
      window.history.replaceState(null, '', url.toString());
    } catch {
      // ignore
    }

    return loaded;
  } catch {
    return null;
  }
}

export const SAVED_LAYOUTS_STORAGE_PREFIX = 'swarm_named_layouts_v1';

export function getNamedLayoutsStorageKey(userId?: number | null): string {
  const userKey = Number.isInteger(userId) && (userId ?? 0) > 0 ? String(userId) : 'default';
  return `${SAVED_LAYOUTS_STORAGE_PREFIX}:${userKey}`;
}

export function getSavedNamedLayouts(userId?: number | null): Record<string, WindowLayouts> {
  if (typeof window === 'undefined') return {};
  try {
    const raw = window.localStorage.getItem(getNamedLayoutsStorageKey(userId));
    if (!raw) return {};
    const parsed = JSON.parse(raw);
    return isRecord(parsed) ? (parsed as Record<string, WindowLayouts>) : {};
  } catch {
    return {};
  }
}

export function saveNamedLayout(name: string, layouts: WindowLayouts, userId?: number | null): void {
  if (typeof window === 'undefined' || !name.trim()) return;
  try {
    const current = getSavedNamedLayouts(userId);
    current[name.trim()] = layouts;
    window.localStorage.setItem(getNamedLayoutsStorageKey(userId), JSON.stringify(current));
  } catch {
    // best-effort
  }
}

export function deleteNamedLayout(name: string, userId?: number | null): void {
  if (typeof window === 'undefined' || !name.trim()) return;
  try {
    const current = getSavedNamedLayouts(userId);
    delete current[name.trim()];
    window.localStorage.setItem(getNamedLayoutsStorageKey(userId), JSON.stringify(current));
  } catch {
    // best-effort
  }
}

function parseStoredLayouts(
  raw: string,
  viewportWidth: number,
  viewportHeight: number,
): WindowLayouts {
  const defaults = createDefaultWindowLayouts(viewportWidth, viewportHeight);

  try {
    const parsed: unknown = JSON.parse(raw);
    if (!isRecord(parsed)) return defaults;

    return SWARM_WINDOW_IDS.reduce((result, id) => {
      const saved = parsed[id];
      if (!isRecord(saved)) {
        result[id] = defaults[id];
        return result;
      }

      result[id] = clampWindowLayout({
        x: numberOr(saved.x, defaults[id].x),
        y: numberOr(saved.y, defaults[id].y),
        width: numberOr(saved.w ?? saved.width, defaults[id].width),
        height: numberOr(saved.h ?? saved.height, defaults[id].height),
        zIndex: numberOr(saved.z ?? saved.zIndex, defaults[id].zIndex),
      }, viewportWidth, viewportHeight);
      return result;
    }, {} as WindowLayouts);
  } catch {
    return defaults;
  }
}

export function loadWindowLayouts(
  userId?: number | null,
  viewportWidth = getViewportWidth(),
  viewportHeight = getViewportHeight(),
): WindowLayouts {
  const defaults = createDefaultWindowLayouts(viewportWidth, viewportHeight);
  if (typeof window === 'undefined') return defaults;

  // 1. Check for layout in URL hash/query
  const urlLayout = loadLayoutFromUrl(viewportWidth, viewportHeight);
  if (urlLayout) {
    try {
      window.localStorage.setItem(getWindowLayoutStorageKey(userId), JSON.stringify(urlLayout));
    } catch {
      // ignore
    }
    return urlLayout;
  }

  // 2. Load from local storage
  try {
    const raw = window.localStorage.getItem(getWindowLayoutStorageKey(userId));
    return raw ? parseStoredLayouts(raw, viewportWidth, viewportHeight) : defaults;
  } catch {
    return defaults;
  }
}

type LayoutListener = (layouts: WindowLayouts) => void;
const layoutListeners = new Set<LayoutListener>();

export function registerLayoutListener(listener: LayoutListener): () => void {
  layoutListeners.add(listener);
  return () => {
    layoutListeners.delete(listener);
  };
}

export function applyLayoutGlobally(newLayouts: WindowLayouts, userId?: number | null): void {
  if (typeof window !== 'undefined') {
    try {
      window.localStorage.setItem(getWindowLayoutStorageKey(userId), JSON.stringify(newLayouts));
    } catch {
      // ignore
    }
  }
  layoutListeners.forEach((fn) => fn(newLayouts));
}

export function useWindowLayout(userId?: number | null) {
  const storageKey = getWindowLayoutStorageKey(userId);
  const [layouts, setLayouts] = useState<WindowLayouts>(() => loadWindowLayouts(userId));

  useEffect(() => {
    return registerLayoutListener((nextLayouts) => {
      setLayouts(nextLayouts);
    });
  }, []);

  useEffect(() => {
    const handleViewportResize = () => {
      setLayouts((current) => clampWindowLayouts(current));
    };

    window.addEventListener('resize', handleViewportResize);
    return () => window.removeEventListener('resize', handleViewportResize);
  }, []);

  useEffect(() => {
    if (typeof window === 'undefined') return;

    try {
      window.localStorage.setItem(storageKey, JSON.stringify(layouts));
    } catch {
      // Layout persistence is best effort when browser storage is unavailable.
    }
  }, [layouts, storageKey]);

  const updateWindow = useCallback((id: SwarmWindowId, patch: WindowLayoutPatch) => {
    setLayouts((current) => {
      const nextLayout = clampWindowLayout({ ...current[id], ...patch });
      return {
        ...current,
        [id]: nextLayout,
      };
    });
  }, []);

  const focusWindow = useCallback((id: SwarmWindowId) => {
    setLayouts((current) => {
      const highestZIndex = Math.max(...Object.values(current).map((windowLayout) => windowLayout.zIndex));
      return {
        ...current,
        [id]: {
          ...current[id],
          zIndex: highestZIndex + 1,
        },
      };
    });
  }, []);

  const resetLayout = useCallback(() => {
    const defaults = createDefaultWindowLayouts();
    setLayouts(defaults);
    applyLayoutGlobally(defaults, userId);
  }, [userId]);

  const applyPreset = useCallback((preset: 'grid' | 'wide' | 'compact') => {
    let next: WindowLayouts;
    if (preset === 'wide') {
      next = createWideConsoleWindowLayouts();
    } else if (preset === 'compact') {
      next = createCompactWindowLayouts();
    } else {
      next = createDefaultWindowLayouts();
    }
    setLayouts(next);
    applyLayoutGlobally(next, userId);
  }, [userId]);

  const importLayout = useCallback((raw: string) => {
    const res = importWindowLayoutsJson(raw);
    if (res.success && res.layouts) {
      setLayouts(res.layouts);
      applyLayoutGlobally(res.layouts, userId);
    }
    return res;
  }, [userId]);

  const exportLayout = useCallback(() => {
    return exportWindowLayoutsJson(layouts);
  }, [layouts]);

  const getShareableUrl = useCallback(() => {
    return createShareableLayoutUrl(layouts);
  }, [layouts]);

  return {
    layouts,
    updateWindow,
    focusWindow,
    resetLayout,
    applyPreset,
    importLayout,
    exportLayout,
    getShareableUrl,
  };
}
