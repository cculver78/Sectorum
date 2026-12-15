import React, { useEffect, useRef } from 'react';
import { Win31Window } from './Win31Window';
import {
  type SwarmWindowId,
  type WindowLayout,
  type WindowLayoutPatch,
} from '../state/useWindowLayout';

interface WindowInteraction<Id extends string> {
  type: 'move' | 'resize';
  id: Id;
  startX: number;
  startY: number;
  origin: WindowLayout;
}

interface FloatingWindowProps<Id extends string = SwarmWindowId> {
  id: Id;
  title: string;
  layout: WindowLayout;
  active: boolean;
  onClose?: () => void;
  onFocus: (id: Id) => void;
  onChange: (id: Id, patch: WindowLayoutPatch) => void;
  children: React.ReactNode;
}

export function FloatingWindow<Id extends string = SwarmWindowId>({
  id,
  title,
  layout,
  active,
  onClose,
  onFocus,
  onChange,
  children,
}: FloatingWindowProps<Id>) {
  const interactionRef = useRef<WindowInteraction<Id> | null>(null);
  const previousUserSelectRef = useRef('');

  const restoreUserSelect = () => {
    document.body.style.userSelect = previousUserSelectRef.current;
    previousUserSelectRef.current = '';
  };

  useEffect(() => {
    const handlePointerMove = (event: PointerEvent) => {
      const interaction = interactionRef.current;
      if (!interaction) return;

      event.preventDefault();
      const deltaX = event.clientX - interaction.startX;
      const deltaY = event.clientY - interaction.startY;
      if (interaction.type === 'move') {
        onChange(interaction.id, {
          x: interaction.origin.x + deltaX,
          y: interaction.origin.y + deltaY,
          isMinimized: layout.isMinimized,
        });
      } else {
        onChange(interaction.id, {
          width: interaction.origin.width + deltaX,
          height: interaction.origin.height + deltaY,
          isMinimized: layout.isMinimized,
        });
      }
    };

    const finishInteraction = () => {
      if (!interactionRef.current) return;
      interactionRef.current = null;
      restoreUserSelect();
    };

    window.addEventListener('pointermove', handlePointerMove);
    window.addEventListener('pointerup', finishInteraction);
    window.addEventListener('pointercancel', finishInteraction);
    window.addEventListener('blur', finishInteraction);
    return () => {
      window.removeEventListener('pointermove', handlePointerMove);
      window.removeEventListener('pointerup', finishInteraction);
      window.removeEventListener('pointercancel', finishInteraction);
      window.removeEventListener('blur', finishInteraction);
      finishInteraction();
    };
  }, [onChange, layout.isMinimized]);

  const beginInteraction = (type: WindowInteraction<Id>['type'], event: React.PointerEvent<HTMLDivElement>) => {
    if (event.button !== 0) return;
    if (type === 'move' && event.target instanceof HTMLElement && event.target.closest('button')) return;

    event.preventDefault();
    onFocus(id);
    interactionRef.current = {
      type,
      id,
      startX: event.clientX,
      startY: event.clientY,
      origin: layout,
    };
    previousUserSelectRef.current = document.body.style.userSelect;
    document.body.style.userSelect = 'none';
  };

  const handleMinimizeChange = (minimized: boolean) => {
    onChange(id, { isMinimized: minimized });
  };

  return (
    <Win31Window
      title={title}
      active={active}
      isMinimized={layout.isMinimized}
      onMinimizeChange={handleMinimizeChange}
      onClose={onClose}
      onWindowPointerDown={() => onFocus(id)}
      onTitleBarPointerDown={(event) => beginInteraction('move', event)}
      onResizePointerDown={(event) => {
        event.stopPropagation();
        beginInteraction('resize', event);
      }}
      style={{
        position: 'absolute',
        left: layout.x,
        top: layout.y,
        width: layout.width,
        height: layout.height,
        zIndex: layout.zIndex,
      }}
    >
      {children}
    </Win31Window>
  );
}
