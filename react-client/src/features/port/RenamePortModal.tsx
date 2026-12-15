import React, { useState, useEffect } from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';

interface RenamePortModalProps {
  isOpen: boolean;
  onClose: () => void;
  onConfirm: (newName: string) => void;
  currentName: string;
}

export function RenamePortModal({
  isOpen,
  onClose,
  onConfirm,
  currentName,
}: RenamePortModalProps) {
  const [name, setName] = useState('');

  useEffect(() => {
    if (isOpen) {
      setName(currentName);
    }
  }, [isOpen, currentName]);

  const canConfirm = name.trim().length > 0 && name !== currentName;

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="RENAME PORT">
      <div className="sectorum-modal-body">
        <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--sectorum-space-1, 0.25rem)' }}>
          <label className="text-sm font-mono text-muted">NEW PORT NAME</label>
          <input
            type="text"
            value={name}
            onChange={(e) => setName(e.target.value)}
            className="sectorum-input w-full"
            placeholder="Enter new name..."
            autoFocus
          />
        </div>

        <div className="sectorum-modal-actions">
          <SectorumButton variant="ghost" onClick={onClose}>
            CANCEL
          </SectorumButton>
          <SectorumButton
            variant="primary"
            onClick={() => onConfirm(name)}
            disabled={!canConfirm}
          >
            RENAME
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
}
