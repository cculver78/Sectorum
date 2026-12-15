import React, { useEffect, useState } from 'react';
import { SectorumButton } from '../ui/SectorumButton';
import { SectorumModal } from '../ui/SectorumModal';

export type CargoHoldKey = 'fuel' | 'organics' | 'equipment' | 'colonists';

export interface CargoHoldDefinition {
  key: CargoHoldKey;
  label: string;
  amount: number;
  imageUrl: string;
}

export interface CargoJettisonModalProps {
  cargo: CargoHoldDefinition | null;
  canJettison: boolean;
  jettisoning: boolean;
  onJettison: (amount: number) => Promise<boolean>;
  onClose: () => void;
}

export function CargoJettisonModal({
  cargo,
  canJettison,
  jettisoning,
  onJettison,
  onClose,
}: CargoJettisonModalProps) {
  const [amount, setAmount] = useState('1');

  useEffect(() => {
    setAmount(cargo && cargo.amount > 0 ? '1' : '0');
  }, [cargo]);

  if (!cargo) return null;

  const maximum = Math.max(0, cargo.amount);
  const selectedAmount = Number(amount);
  const validAmount = Number.isInteger(selectedAmount) && selectedAmount > 0 && selectedAmount <= maximum;
  const close = () => {
    if (!jettisoning) onClose();
  };

  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!canJettison || !validAmount || jettisoning) return;
    if (await onJettison(selectedAmount)) onClose();
  }

  return (
    <SectorumModal
      isOpen
      onClose={close}
      eyebrow="CARGO CONTROL // JETTISON"
      title={`Jettison ${cargo.label}`}
      maxWidth="520px"
    >
      <form onSubmit={(event) => void submit(event)}>
        <div className="sectorum-jettison-body">
          <div className="sectorum-jettison-art-frame">
            <img src={cargo.imageUrl} alt={cargo.label} className="sectorum-jettison-art" />
          </div>
          <div className="sectorum-jettison-summary">
            <span className="sectorum-eyebrow">CURRENT HOLD CONTENTS</span>
            <strong className="sectorum-jettison-amount font-mono">{maximum.toLocaleString()}</strong>
            <span className="sectorum-jettison-unit">units of {cargo.label}</span>
          </div>
        </div>

        <div className="sectorum-modal-body sectorum-jettison-form-body">
          {!canJettison && (
            <div className="sectorum-jettison-warning sectorum-jettison-warning-danger" role="alert">
              Jettisoning is blocked in Imperial/Federation Space and Safe Zones.
            </div>
          )}

          {cargo.key === 'colonists' && (
            <div className="sectorum-jettison-warning sectorum-jettison-warning-danger" role="alert">
              Every colonist released reduces your alignment by 1. This action cannot be undone.
            </div>
          )}

          <label className="sectorum-jettison-quantity-label" htmlFor="jettison-quantity">
            <span>How many should be jettisoned?</span>
            <span className="font-mono">MAX {maximum.toLocaleString()}</span>
          </label>
          <div className="sectorum-jettison-quantity-row">
            <input
              id="jettison-quantity"
              className="sectorum-jettison-quantity-input font-mono"
              type="number"
              inputMode="numeric"
              min="1"
              max={maximum}
              step="1"
              value={amount}
              onChange={(event) => setAmount(event.target.value)}
              disabled={jettisoning || maximum === 0}
              aria-describedby="jettison-quantity-help"
            />
            <SectorumButton
              type="button"
              variant="quiet"
              size="sm"
              disabled={jettisoning || maximum === 0}
              onClick={() => setAmount(String(maximum))}
            >
              Use Maximum
            </SectorumButton>
          </div>
          <span id="jettison-quantity-help" className="sectorum-jettison-help font-mono">
            Release cargo directly into the current sector. No credits are returned.
          </span>
        </div>

        <div className="sectorum-modal-actions">
          <SectorumButton type="button" variant="quiet" disabled={jettisoning} onClick={close}>
            Cancel
          </SectorumButton>
          <SectorumButton
            type="submit"
            variant="danger"
            loading={jettisoning}
            disabled={!canJettison || !validAmount}
          >
            Jettison {validAmount ? selectedAmount.toLocaleString() : ''} {cargo.label}
          </SectorumButton>
        </div>
      </form>
    </SectorumModal>
  );
}
