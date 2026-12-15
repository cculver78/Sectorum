import React from 'react';
import { SectorumModal } from '../ui/SectorumModal';
import { useMovementStore } from '../../state/movementStore';
import { useMapStore } from '../../state/mapStore';

export function DangerSectorWarningModal() {
  const prompt = useMovementStore((state) => state.dangerSectorPrompt);
  const confirmDangerMove = useMovementStore((state) => state.confirmDangerMove);
  const cancelDangerMove = useMovementStore((state) => state.cancelDangerMove);
  const note = useMapStore((state) => prompt ? state.mapNotes[prompt.dangerSectorNumber] : undefined);

  const handleConfirm = async () => {
    const success = await confirmDangerMove();
    if (success) useMapStore.getState().clearRoute();
  };

  return (
    <SectorumModal
      isOpen={prompt !== null}
      onClose={cancelDangerMove}
      title="DANGER MAP NOTE"
      eyebrow="FLIGHT COMPUTER"
      maxWidth="500px"
    >
      <div className="sectorum-modal-body">
        <p className="text-bright">
          Sector #{prompt?.dangerSectorNumber} is marked DANGER in your personal map notes.
        </p>
        {note?.notes?.trim() && (
          <p className="text-muted">Note: “{note.notes.trim()}”</p>
        )}
        <p className="text-muted">
          Enter this sector anyway? This confirmation applies only to the current movement request.
        </p>
        <div className="sectorum-modal-actions" style={{ justifyContent: 'center' }}>
          <button className="sectorum-btn sectorum-btn-primary" onClick={() => void handleConfirm()}>
            ENTER ANYWAY
          </button>
          <button className="sectorum-btn sectorum-btn-ghost" onClick={cancelDangerMove}>
            CANCEL
          </button>
        </div>
      </div>
    </SectorumModal>
  );
}
