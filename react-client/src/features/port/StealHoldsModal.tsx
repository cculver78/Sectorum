import React, { useState, useEffect } from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';

interface StealHoldsModalProps {
  isOpen: boolean;
  onClose: () => void;
  onConfirm: (fuel: number, organics: number, equipment: number) => void;
  maxFuel: number;
  maxOrganics: number;
  maxEquipment: number;
  emptyHolds: number;
}

export function StealHoldsModal({
  isOpen,
  onClose,
  onConfirm,
  maxFuel,
  maxOrganics,
  maxEquipment,
  emptyHolds,
}: StealHoldsModalProps) {
  const [fuel, setFuel] = useState(0);
  const [organics, setOrganics] = useState(0);
  const [equipment, setEquipment] = useState(0);

  // Reset when opened
  useEffect(() => {
    if (isOpen) {
      setFuel(0);
      setOrganics(0);
      setEquipment(0);
    }
  }, [isOpen]);

  const totalSelected = fuel + organics + equipment;
  const canConfirm = totalSelected > 0 && totalSelected <= emptyHolds;

  const handleFuelChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const val = Math.max(0, Math.min(maxFuel, parseInt(e.target.value) || 0));
    setFuel(val);
  };

  const handleOrganicsChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const val = Math.max(0, Math.min(maxOrganics, parseInt(e.target.value) || 0));
    setOrganics(val);
  };

  const handleEquipmentChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const val = Math.max(0, Math.min(maxEquipment, parseInt(e.target.value) || 0));
    setEquipment(val);
  };

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title={`STEAL HOLDS (MAX: ${emptyHolds})`}>
      <div className="sectorum-modal-body">
        <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--sectorum-space-1, 0.25rem)' }}>
          <label className="text-sm font-mono text-muted">
            FUEL TO ROB {maxFuel <= 0 && '(EMPTY)'}
          </label>
          <input
            type="number"
            min="0"
            max={maxFuel}
            value={fuel.toString()}
            onChange={handleFuelChange}
            disabled={maxFuel <= 0}
            className="sectorum-input w-full"
          />
        </div>

        <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--sectorum-space-1, 0.25rem)' }}>
          <label className="text-sm font-mono text-muted">
            ORGANICS TO ROB {maxOrganics <= 0 && '(EMPTY)'}
          </label>
          <input
            type="number"
            min="0"
            max={maxOrganics}
            value={organics.toString()}
            onChange={handleOrganicsChange}
            disabled={maxOrganics <= 0}
            className="sectorum-input w-full"
          />
        </div>

        <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--sectorum-space-1, 0.25rem)' }}>
          <label className="text-sm font-mono text-muted">
            EQUIPMENT TO ROB {maxEquipment <= 0 && '(EMPTY)'}
          </label>
          <input
            type="number"
            min="0"
            max={maxEquipment}
            value={equipment.toString()}
            onChange={handleEquipmentChange}
            disabled={maxEquipment <= 0}
            className="sectorum-input w-full"
          />
        </div>

        <div className="font-mono" style={{ fontSize: '0.875rem', marginTop: 'var(--sectorum-space-2, 0.5rem)' }}>
          Total Selected: <span className={totalSelected > emptyHolds ? 'text-red-500' : 'text-green-400'}>{totalSelected}</span> / {emptyHolds}
        </div>

        <div className="sectorum-modal-actions">
          <SectorumButton variant="ghost" onClick={onClose}>
            CANCEL
          </SectorumButton>
          <SectorumButton
            variant="danger"
            onClick={() => onConfirm(fuel, organics, equipment)}
            disabled={!canConfirm}
          >
            STEAL
          </SectorumButton>
        </div>
      </div>
    </SectorumModal>
  );
}
