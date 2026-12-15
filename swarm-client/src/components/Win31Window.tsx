import React from 'react';

interface Win31WindowProps {
  title: string;
  children: React.ReactNode;
  active?: boolean;
  style?: React.CSSProperties;
  onClose?: () => void;
  isMinimized?: boolean;
  onMinimizeChange?: (isMinimized: boolean) => void;
  onWindowPointerDown?: React.PointerEventHandler<HTMLDivElement>;
  onTitleBarPointerDown?: React.PointerEventHandler<HTMLDivElement>;
  onResizePointerDown?: React.PointerEventHandler<HTMLDivElement>;
}

export function Win31Window({
  title,
  children,
  active = true,
  style,
  onClose,
  isMinimized: controlledMinimized,
  onMinimizeChange,
  onWindowPointerDown,
  onTitleBarPointerDown,
  onResizePointerDown,
}: Win31WindowProps) {
  const [uncontrolledMinimized, setUncontrolledMinimized] = React.useState(false);
  const isMinimized = controlledMinimized !== undefined ? controlledMinimized : uncontrolledMinimized;

  const handleToggleMinimize = (event: React.MouseEvent) => {
    event.stopPropagation();
    const next = !isMinimized;
    if (onMinimizeChange) {
      onMinimizeChange(next);
    } else {
      setUncontrolledMinimized(next);
    }
  };

  return (
    <div
      className="win31-window"
      style={isMinimized ? { ...style, height: 'auto' } : style}
      onPointerDown={onWindowPointerDown}
    >
      <div
        className={`win31-titlebar ${!active ? 'inactive' : ''}`}
        onPointerDown={onTitleBarPointerDown}
        data-draggable={onTitleBarPointerDown ? 'true' : undefined}
      >
        <span>{title}</span>
        <div style={{ display: 'flex', gap: '2px' }}>
          <button
            type="button"
            className="win31-button"
            onClick={handleToggleMinimize}
            aria-label={isMinimized ? `Restore ${title}` : `Minimize ${title}`}
            aria-pressed={isMinimized}
            title={isMinimized ? `Restore ${title}` : `Minimize ${title}`}
            style={{ padding: '0px 4px', margin: 0, minWidth: '16px', lineHeight: '14px', fontSize: '10px' }}
          >
            {isMinimized ? '▲' : '▼'}
          </button>
          {onClose && (
            <button
              type="button"
              className="win31-button"
              onClick={onClose}
              style={{ padding: '0px 4px', margin: 0, minWidth: '16px', lineHeight: '14px', fontWeight: 'bold', fontSize: '10px' }}
              title="Close"
            >
              ✕
            </button>
          )}
        </div>
      </div>
      {!isMinimized && (
        <div className="win31-content">
          {children}
        </div>
      )}
      {onResizePointerDown && !isMinimized && (
        <div
          className="win31-resize-handle"
          onPointerDown={onResizePointerDown}
          title={`Resize ${title}`}
          aria-hidden="true"
        />
      )}
    </div>
  );
}
