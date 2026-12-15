import { fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it } from 'vitest';
import {
  createDefaultWindowLayouts,
  getWindowLayoutStorageKey,
  useWindowLayout,
} from './useWindowLayout';

function LayoutProbe({ userId }: { userId: number }) {
  const { layouts, updateWindow, resetLayout } = useWindowLayout(userId);

  return (
    <div>
      <span data-testid="console-x">{layouts.console.x}</span>
      <button type="button" onClick={() => updateWindow('console', { x: 123 })}>Move Console</button>
      <button type="button" onClick={resetLayout}>Reset</button>
    </div>
  );
}

describe('useWindowLayout', () => {
  const storageKey = getWindowLayoutStorageKey(42);

  afterEach(() => {
    localStorage.removeItem(storageKey);
  });

  it('loads, persists, and resets a commander-specific layout', () => {
    const storedLayout = createDefaultWindowLayouts();
    storedLayout.console.x = 123;
    localStorage.setItem(storageKey, JSON.stringify(storedLayout));

    const firstRender = render(<LayoutProbe userId={42} />);
    expect(screen.getByTestId('console-x').textContent).toBe('123');

    fireEvent.click(screen.getByRole('button', { name: 'Move Console' }));
    expect(JSON.parse(localStorage.getItem(storageKey) || '{}').console.x).toBe(123);

    firstRender.unmount();
    render(<LayoutProbe userId={42} />);
    expect(screen.getByTestId('console-x').textContent).toBe('123');

    fireEvent.click(screen.getByRole('button', { name: 'Reset' }));
    expect(Number(screen.getByTestId('console-x').textContent)).toBe(createDefaultWindowLayouts().console.x);
  });

  it('uses separate storage keys for separate commanders', () => {
    expect(getWindowLayoutStorageKey(42)).not.toBe(getWindowLayoutStorageKey(43));
  });

  it('exports and imports layout JSON successfully', async () => {
    const {
      exportWindowLayoutsJson,
      importWindowLayoutsJson,
      createDefaultWindowLayouts,
    } = await import('./useWindowLayout');

    const defaultLayout = createDefaultWindowLayouts();
    defaultLayout.console.x = 250;
    const jsonStr = exportWindowLayoutsJson(defaultLayout);
    expect(jsonStr).toContain('"console"');

    const res = importWindowLayoutsJson(jsonStr);
    expect(res.success).toBe(true);
    expect(res.layouts?.console.x).toBe(250);

    const invalidRes = importWindowLayoutsJson('{ "invalid": 123 }');
    expect(invalidRes.success).toBe(false);
  });

  it('generates and decodes shareable layout URLs', async () => {
    const {
      createShareableLayoutUrl,
      importWindowLayoutsJson,
      createDefaultWindowLayouts,
    } = await import('./useWindowLayout');

    const defaultLayout = createDefaultWindowLayouts();
    defaultLayout.sector.width = 300;
    const shareableUrl = createShareableLayoutUrl(defaultLayout);
    expect(shareableUrl).toContain('#layout=');

    const imported = importWindowLayoutsJson(shareableUrl);
    expect(imported.success).toBe(true);
    expect(imported.layouts?.sector.width).toBe(300);
  });

  it('saves, loads, and deletes named layout profiles in localStorage', async () => {
    const {
      saveNamedLayout,
      getSavedNamedLayouts,
      deleteNamedLayout,
      createDefaultWindowLayouts,
    } = await import('./useWindowLayout');

    const layout = createDefaultWindowLayouts();
    saveNamedLayout('My Trading Setup', layout, 42);

    const saved = getSavedNamedLayouts(42);
    expect(saved['My Trading Setup']).toBeDefined();

    deleteNamedLayout('My Trading Setup', 42);
    const updated = getSavedNamedLayouts(42);
    expect(updated['My Trading Setup']).toBeUndefined();
  });

  it('allows minimized windows to be dragged all the way to the bottom of the screen', async () => {
    const { clampWindowLayout, MIN_MINIMIZED_HEIGHT } = await import('./useWindowLayout');
    const viewportHeight = 768;
    const viewportWidth = 1024;
    const initialHeight = 400;

    // When not minimized, window cannot be dragged past availableHeight - margin - height (768 - 10 - 400 = 358)
    const unminimized = clampWindowLayout(
      { x: 100, y: 700, width: 300, height: initialHeight, zIndex: 1, isMinimized: false },
      viewportWidth,
      viewportHeight,
    );
    expect(unminimized.y).toBe(768 - 10 - initialHeight); // 358

    // When minimized, window can be dragged down to availableHeight - margin - MIN_MINIMIZED_HEIGHT (768 - 10 - 28 = 730)
    const minimized = clampWindowLayout(
      { x: 100, y: 700, width: 300, height: initialHeight, zIndex: 1, isMinimized: true },
      viewportWidth,
      viewportHeight,
    );
    expect(minimized.y).toBe(700);

    const maxBottom = clampWindowLayout(
      { x: 100, y: 9999, width: 300, height: initialHeight, zIndex: 1, isMinimized: true },
      viewportWidth,
      viewportHeight,
    );
    expect(maxBottom.y).toBe(viewportHeight - 10 - MIN_MINIMIZED_HEIGHT); // 730

    // When restored (isMinimized becomes false), re-clamping brings y back so full height fits on screen
    const restored = clampWindowLayout(
      { ...maxBottom, isMinimized: false },
      viewportWidth,
      viewportHeight,
    );
    expect(restored.y).toBe(viewportHeight - 10 - initialHeight); // 358
  });
});
