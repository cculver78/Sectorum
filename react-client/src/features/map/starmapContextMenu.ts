export interface ContextMenuAnchor {
  x: number;
  y: number;
}

export interface ContextMenuSize {
  width: number;
  height: number;
}

export interface ContextMenuBounds {
  width: number;
  height: number;
}

export interface ContextMenuPosition {
  left: number;
  top: number;
}

const MENU_GAP = 8;
const MENU_PADDING = 8;

function clamp(value: number, minimum: number, maximum: number): number {
  return Math.min(Math.max(value, minimum), maximum);
}

/**
 * Position an absolute context menu inside the starmap viewport. The menu
 * prefers opening down/right from the pointer, flips each axis independently
 * when it would overflow, and clamps if there is not enough room on either
 * side.
 */
export function getContextMenuPosition(
  anchor: ContextMenuAnchor,
  menu: ContextMenuSize,
  bounds: ContextMenuBounds,
): ContextMenuPosition {
  const maximumLeft = Math.max(MENU_PADDING, bounds.width - menu.width - MENU_PADDING);
  const maximumTop = Math.max(MENU_PADDING, bounds.height - menu.height - MENU_PADDING);

  const rightPosition = anchor.x + MENU_GAP;
  const leftPosition = anchor.x - menu.width - MENU_GAP;
  const bottomPosition = anchor.y + MENU_GAP;
  const topPosition = anchor.y - menu.height - MENU_GAP;

  const left = rightPosition + menu.width <= bounds.width - MENU_PADDING
    ? rightPosition
    : leftPosition;
  const top = bottomPosition + menu.height <= bounds.height - MENU_PADDING
    ? bottomPosition
    : topPosition;

  return {
    left: clamp(left, MENU_PADDING, maximumLeft),
    top: clamp(top, MENU_PADDING, maximumTop),
  };
}
