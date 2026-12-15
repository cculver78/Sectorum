import React, { useEffect, useRef } from 'react';
import { StarmapRenderer } from './starmapRenderer';
import type { NamedStarMapFocus, StarmapLayout, StarmapNamedStar } from './starmapTypes';

export interface StarmapCanvasProps {
  layout: StarmapLayout;
  onSectorSelect?: (sectorNumber: number) => void;
  onMapBackgroundClick?: () => void;
  onSectorRightClick?: (sectorNumber: number, x: number, y: number) => void;
  onNamedStarSelect?: (star: StarmapNamedStar) => void;
  showStars?: boolean;
  namingModeActive?: boolean;
  centerOnNamedStar?: NamedStarMapFocus | null;
  onNamedStarCenterComplete?: () => void;
  centerRequestedOn?: number | null; // Pass a timestamp or ID to trigger centering
  onCenterComplete?: () => void;
  zoomRequest?: { id: number; delta: number } | null;
}

export function StarmapCanvas({
  layout,
  onSectorSelect,
  onMapBackgroundClick,
  onSectorRightClick,
  onNamedStarSelect,
  showStars = true,
  namingModeActive = false,
  centerOnNamedStar,
  onNamedStarCenterComplete,
  centerRequestedOn,
  onCenterComplete,
  zoomRequest,
}: StarmapCanvasProps) {
  const containerRef = useRef<HTMLDivElement>(null);
  const rendererRef = useRef<StarmapRenderer | null>(null);
  const layoutRef = useRef(layout);
  const propsRef = useRef({ onSectorSelect, onMapBackgroundClick, onSectorRightClick, onNamedStarSelect, showStars, namingModeActive, centerOnNamedStar, onNamedStarCenterComplete });
  const isInitializedRef = useRef(false);
  const hasCenteredRef = useRef(false);

  // Map data can arrive while Pixi is still initializing. Keep the latest
  // layout available to the async init callback instead of capturing the
  // empty layout from the first render.
  layoutRef.current = layout;
  propsRef.current = { onSectorSelect, onMapBackgroundClick, onSectorRightClick, onNamedStarSelect, showStars, namingModeActive, centerOnNamedStar, onNamedStarCenterComplete };

  // Initialize Pixi
  useEffect(() => {
    if (!containerRef.current) return;

    const renderer = new StarmapRenderer(containerRef.current);
    rendererRef.current = renderer;

    renderer.init().then(() => {
      if (rendererRef.current === renderer && !renderer.isDestroyed) {
        isInitializedRef.current = true;
        renderer.onSectorSelect = propsRef.current.onSectorSelect;
        renderer.onMapBackgroundClick = propsRef.current.onMapBackgroundClick;
        renderer.onSectorRightClick = propsRef.current.onSectorRightClick;
        renderer.onNamedStarSelect = propsRef.current.onNamedStarSelect;
        const latestLayout = layoutRef.current;
        renderer.renderLayout(latestLayout, propsRef.current.showStars, propsRef.current.namingModeActive);
        if (propsRef.current.centerOnNamedStar) {
          const focus = propsRef.current.centerOnNamedStar;
          renderer.centerOnGridPosition(focus.col, focus.row, focus.subColOffset, focus.subRowOffset);
          hasCenteredRef.current = true;
          propsRef.current.onNamedStarCenterComplete?.();
        } else {
          const current = latestLayout.nodes.find(n => n.isCurrent);
          if (!current) return;
          renderer.centerOnSector(current.sectorNumber);
          hasCenteredRef.current = true;
        }
      }
    });

    return () => {
      isInitializedRef.current = false;
      if (rendererRef.current) {
        rendererRef.current.destroy();
        rendererRef.current = null;
      }
    };
    // We intentionally only run this once on mount. React strict mode may
    // double mount; destroy() handles cleanup.
  }, []);

  // Update callbacks
  useEffect(() => {
    if (rendererRef.current) {
      rendererRef.current.onSectorSelect = onSectorSelect;
      rendererRef.current.onMapBackgroundClick = onMapBackgroundClick;
      rendererRef.current.onSectorRightClick = onSectorRightClick;
      rendererRef.current.onNamedStarSelect = onNamedStarSelect;
    }
  }, [onMapBackgroundClick, onSectorSelect, onSectorRightClick, onNamedStarSelect]);

  // Handle data updates
  useEffect(() => {
    if (rendererRef.current && isInitializedRef.current) {
      rendererRef.current.renderLayout(layout, showStars, namingModeActive);
      if (!hasCenteredRef.current) {
        const current = layout.nodes.find(n => n.isCurrent);
        if (current) {
          rendererRef.current.centerOnSector(current.sectorNumber);
          hasCenteredRef.current = true;
        }
      }
    }
  }, [layout, showStars, namingModeActive]);

  // Handle Center Requests
  useEffect(() => {
    if (centerRequestedOn !== null && centerRequestedOn !== undefined && rendererRef.current) {
      rendererRef.current.centerOnSector(centerRequestedOn);
      if (onCenterComplete) {
        onCenterComplete();
      }
    }
  }, [centerRequestedOn, onCenterComplete]);

  useEffect(() => {
    if (zoomRequest && rendererRef.current) {
      rendererRef.current.zoom(zoomRequest.delta);
    }
  }, [zoomRequest]);

  useEffect(() => {
    if (!centerOnNamedStar || !rendererRef.current || !isInitializedRef.current) return;
    rendererRef.current.centerOnGridPosition(
      centerOnNamedStar.col,
      centerOnNamedStar.row,
      centerOnNamedStar.subColOffset,
      centerOnNamedStar.subRowOffset,
    );
    onNamedStarCenterComplete?.();
  }, [centerOnNamedStar, onNamedStarCenterComplete, layout]);

  return (
    <div 
      ref={containerRef} 
      style={{ position: 'absolute', top: 0, left: 0, right: 0, bottom: 0, overflow: 'hidden', touchAction: 'none' }}
      className="sectorum-starmap-canvas-container"
    />
  );
}
