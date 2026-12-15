import React, { useCallback, useEffect, useState } from 'react';
import { FloatingWindow } from './FloatingWindow';
import {
  clampWindowLayout,
  type WindowLayout,
  type WindowLayoutPatch,
} from '../state/useWindowLayout';

interface DialogWindowProps {
  title: string;
  children: React.ReactNode;
  onClose: () => void;
  initialWidth: number;
  initialHeight: number;
  minWidth?: number;
  minHeight?: number;
}

const DIALOG_ID = 'dialog' as const;
const DIALOG_MARGIN = 10;
const DIALOG_TOP = 30;

function viewportSize() {
  return {
    width: typeof window === 'undefined' ? 1024 : window.innerWidth,
    height: typeof window === 'undefined' ? 768 : window.innerHeight,
  };
}

function getEffectiveMinimums(minWidth: number, minHeight: number) {
  const viewport = viewportSize();
  return {
    width: Math.min(minWidth, Math.max(160, viewport.width - (DIALOG_MARGIN * 2))),
    height: Math.min(minHeight, Math.max(120, viewport.height - DIALOG_TOP - DIALOG_MARGIN)),
  };
}

function createInitialLayout(
  initialWidth: number,
  initialHeight: number,
  minWidth: number,
  minHeight: number,
): WindowLayout {
  const viewport = viewportSize();
  const minimums = getEffectiveMinimums(minWidth, minHeight);
  return clampWindowLayout(
    {
      x: (viewport.width - initialWidth) / 2,
      y: (viewport.height - initialHeight) / 2,
      width: initialWidth,
      height: initialHeight,
      zIndex: 1,
    },
    viewport.width,
    viewport.height,
    minimums.width,
    minimums.height,
  );
}

export function DialogWindow({
  title,
  children,
  onClose,
  initialWidth,
  initialHeight,
  minWidth = 320,
  minHeight = 220,
}: DialogWindowProps) {
  const [layout, setLayout] = useState(() => createInitialLayout(initialWidth, initialHeight, minWidth, minHeight));

  const handleChange = useCallback((_id: typeof DIALOG_ID, patch: WindowLayoutPatch) => {
    setLayout((current) => {
      const next = { ...current, ...patch };
      const minimums = getEffectiveMinimums(minWidth, minHeight);
      const viewport = viewportSize();
      return clampWindowLayout(next, viewport.width, viewport.height, minimums.width, minimums.height, next.isMinimized);
    });
  }, [minHeight, minWidth]);

  useEffect(() => {
    const handleViewportResize = () => {
      setLayout((current) => {
        const minimums = getEffectiveMinimums(minWidth, minHeight);
        const viewport = viewportSize();
        return clampWindowLayout(current, viewport.width, viewport.height, minimums.width, minimums.height, current.isMinimized);
      });
    };

    window.addEventListener('resize', handleViewportResize);
    return () => window.removeEventListener('resize', handleViewportResize);
  }, [minHeight, minWidth]);

  return (
    <div
      className="win31-dialog-backdrop"
      role="presentation"
      style={{
        position: 'fixed',
        inset: 0,
        backgroundColor: 'rgba(0, 0, 0, 0.5)',
        zIndex: 1000,
      }}
    >
      <FloatingWindow
        id={DIALOG_ID}
        title={title}
        layout={layout}
        active={true}
        onClose={onClose}
        onFocus={() => undefined}
        onChange={handleChange}
      >
        {children}
      </FloatingWindow>
    </div>
  );
}
