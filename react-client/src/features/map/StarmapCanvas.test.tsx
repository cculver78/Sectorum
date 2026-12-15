import { act, render } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { StarmapLayout } from './starmapTypes';

const starmapTestState = vi.hoisted(() => {
  let resolveInit: (() => void) | undefined;
  const initPromise = new Promise<void>((resolve) => {
    resolveInit = resolve;
  });

  return {
    initPromise,
    resolveInit: () => resolveInit?.(),
    renderLayouts: [] as StarmapLayout[],
    zoomRequests: [] as number[],
    renderer: undefined as { onMapBackgroundClick?: () => void } | undefined,
  };
});

vi.mock('./starmapRenderer', () => ({
  StarmapRenderer: class MockStarmapRenderer {
    isDestroyed = false;
    onSectorSelect?: (sectorNumber: number) => void;
    onMapBackgroundClick?: () => void;
    onSectorRightClick?: (sectorNumber: number, x: number, y: number) => void;

    constructor() {
      starmapTestState.renderer = this;
    }

    async init() {
      await starmapTestState.initPromise;
    }

    renderLayout(layout: StarmapLayout) {
      starmapTestState.renderLayouts.push(layout);
    }

    centerOnSector() {
      // The race test only needs to observe which layout is rendered.
    }

    zoom(delta: number) {
      starmapTestState.zoomRequests.push(delta);
    }

    destroy() {
      this.isDestroyed = true;
    }
  },
}));

import { StarmapCanvas } from './StarmapCanvas';

function makeLayout(sectorNumber: number): StarmapLayout {
  return {
    nodes: [{
      sectorNumber,
      x: 0,
      y: 0,
      visited: true,
      isCurrent: true,
      isSelected: false,
      planetClasses: [],
      warpTargets: [],
      hasPlanets: false,
      hasUnknownAssets: false,
      hasNote: false,
    }],
    links: [],
    coordinateCenter: { x: 0, y: 0 },
    routePath: [],
    bounds: { minX: -1, maxX: 1, minY: -1, maxY: 1 },
  };
}

describe('StarmapCanvas', () => {
  beforeEach(() => {
    starmapTestState.renderLayouts.length = 0;
    starmapTestState.zoomRequests.length = 0;
    starmapTestState.renderer = undefined;
  });

  afterEach(() => {
    starmapTestState.resolveInit();
  });

  it('renders the latest map layout when Pixi initialization finishes after map data loads', async () => {
    const initialLayout = {
      ...makeLayout(1),
      nodes: [],
    };
    const loadedLayout = makeLayout(42);

    const { rerender, unmount } = render(<StarmapCanvas layout={initialLayout} />);

    rerender(<StarmapCanvas layout={loadedLayout} />);
    await act(async () => {
      starmapTestState.resolveInit();
      await starmapTestState.initPromise;
    });

    expect(starmapTestState.renderLayouts.at(-1)).toBe(loadedLayout);
    unmount();
  });

  it('forwards explicit zoom controls to the Pixi renderer', async () => {
    const { rerender, unmount } = render(<StarmapCanvas layout={makeLayout(1)} />);

    await act(async () => {
      starmapTestState.resolveInit();
      await starmapTestState.initPromise;
    });

    rerender(<StarmapCanvas layout={makeLayout(1)} zoomRequest={{ id: 1, delta: 0.2 }} />);
    expect(starmapTestState.zoomRequests).toEqual([0.2]);
    unmount();
  });

  it('forwards map-background clicks to the React selection handler', async () => {
    const onMapBackgroundClick = vi.fn();
    const { unmount } = render(
      <StarmapCanvas layout={makeLayout(1)} onMapBackgroundClick={onMapBackgroundClick} />,
    );

    await act(async () => {
      starmapTestState.resolveInit();
      await starmapTestState.initPromise;
    });

    starmapTestState.renderer?.onMapBackgroundClick?.();
    expect(onMapBackgroundClick).toHaveBeenCalledOnce();
    unmount();
  });
});
