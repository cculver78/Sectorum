import React, { ReactNode } from 'react';
import { SectorumModal } from './SectorumModal';
import { SectorumButton } from './SectorumButton';

interface SectorumConfirmModalProps {
  isOpen: boolean;
  onClose?: () => void;
  onCancel?: () => void;
  onConfirm: () => void;
  title: string;
  message: string;
  confirmText?: string;
  confirmLabel?: string;
  isDanger?: boolean;
  confirmVariant?: string;
  loading?: boolean;
  children?: ReactNode;
}

export function SectorumConfirmModal({
  isOpen,
  onClose,
  onCancel,
  onConfirm,
  title,
  message,
  confirmText,
  confirmLabel,
  isDanger = false,
  confirmVariant,
  loading = false,
  children
}: SectorumConfirmModalProps) {
  const handleClose = onClose || onCancel;
  const label = confirmLabel || confirmText || 'CONFIRM';
  const variant = confirmVariant || (isDanger ? 'danger' : 'primary');
  
  return (
    <SectorumModal isOpen={isOpen} onClose={handleClose!} title={title}>
      <div style={{ padding: '1rem', display: 'flex', flexDirection: 'column', gap: '1rem' }}>
        <p style={{ fontFamily: 'var(--sectorum-font-mono)', fontSize: '0.875rem', color: 'rgba(255, 255, 255, 0.7)', margin: 0, whiteSpace: 'pre-wrap' }}>{message}</p>
        {children}
        <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '0.5rem', marginTop: '1rem' }}>
          <SectorumButton variant="ghost" onClick={handleClose}>
            CANCEL
          </SectorumButton>
          <SectorumButton
            variant={variant as any}
            onClick={onConfirm}
            loading={loading}
          >
            {label}
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
}
