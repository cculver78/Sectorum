import React, { useEffect } from 'react';
import { createPortal } from 'react-dom';
import { PanelCorners } from './SectorumPanel';
import { SectorumIconButton } from './SectorumIconButton';

export interface SectorumModalProps {
  isOpen: boolean;
  onClose: () => void;
  title: React.ReactNode;
  eyebrow?: string;
  children: React.ReactNode;
  maxWidth?: string;
  disableBackdropClose?: boolean;
  hideHeader?: boolean;
}

export const SectorumModal = function SectorumModal({
  isOpen,
  onClose,
  title,
  eyebrow,
  children,
  maxWidth = '560px',
  disableBackdropClose = false,
  hideHeader = false,
}: SectorumModalProps) {
  useEffect(() => {
    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape' && isOpen) {
        onClose();
      }
    }
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [isOpen, onClose]);

  if (!isOpen) return null;

  return createPortal(
    <div 
      className="sectorum-modal-backdrop" 
      role="presentation" 
      onClick={disableBackdropClose ? undefined : onClose}
    >
      <div
        className="sectorum-modal-panel sectorum-panel sectorum-panel-blur"
        role="dialog"
        aria-modal="true"
        aria-labelledby="sectorum-modal-title"
        style={{ width: '100%', maxWidth }}
        onClick={(event) => event.stopPropagation()}
      >
        <PanelCorners />
        {!hideHeader && (
          <header className="sectorum-modal-header">
            <div>
              {eyebrow && <span className="sectorum-eyebrow">{eyebrow}</span>}
              <h2 id="sectorum-modal-title" className="sectorum-modal-title">
                {title}
              </h2>
            </div>
            <SectorumIconButton
              aria-label="Close dialog"
              variant="ghost"
              onClick={onClose}
            >
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <line x1="18" y1="6" x2="6" y2="18" />
                <line x1="6" y1="6" x2="18" y2="18" />
              </svg>
            </SectorumIconButton>
          </header>
        )}
        <div className="sectorum-modal-content">{children}</div>
      </div>
    </div>,
    document.body,
  );
};
