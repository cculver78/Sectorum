import { describe, expect, it } from 'vitest';
import { getContextMenuPosition } from '../features/map/starmapContextMenu';

describe('starmap context menu placement', () => {
  it('flips up and left when the pointer is near the bottom-right edge', () => {
    expect(getContextMenuPosition(
      { x: 480, y: 380 },
      { width: 150, height: 120 },
      { width: 500, height: 400 },
    )).toEqual({ left: 322, top: 252 });
  });

  it('keeps the preferred down/right placement near the top-left edge', () => {
    expect(getContextMenuPosition(
      { x: 2, y: 4 },
      { width: 150, height: 120 },
      { width: 500, height: 400 },
    )).toEqual({ left: 10, top: 12 });
  });

  it('clamps when neither side has enough room', () => {
    expect(getContextMenuPosition(
      { x: 10, y: 10 },
      { width: 300, height: 300 },
      { width: 200, height: 200 },
    )).toEqual({ left: 8, top: 8 });
  });
});
