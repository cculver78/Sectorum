import React, { useMemo } from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { useMapStore } from '../../state/mapStore';

export interface StarmapNotesModalProps {
  isOpen: boolean;
  onClose: () => void;
  onCenter: (sectorNumber: number) => void;
}

export function StarmapNotesModal({ isOpen, onClose, onCenter }: StarmapNotesModalProps) {
  const { mapNotes } = useMapStore();

  const notesList = useMemo(() => {
    return Object.values(mapNotes).sort((a, b) => a.sectorNumber - b.sectorNumber);
  }, [mapNotes]);

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="MAP NOTES" maxWidth="500px">
      <div style={{ maxHeight: '60vh', overflowY: 'auto', padding: '1rem', display: 'flex', flexDirection: 'column', gap: '0.5rem' }}>
        {notesList.length === 0 ? (
          <div className="text-muted" style={{ padding: '1rem', textAlign: 'center' }}>You have no map notes.</div>
        ) : (
          notesList.map(note => {
            let badgeClass = '';
            let badgeText = '';
            if (note.badSector) { badgeClass = 'bad'; badgeText = 'DANGER'; }
            else if (note.warningSector) { badgeClass = 'warning'; badgeText = 'WARNING'; }
            else if (note.goodSector) { badgeClass = 'good'; badgeText = 'SAFE'; }

            return (
              <div 
                key={note.mapNoteID}
                style={{ 
                  display: 'flex', 
                  alignItems: 'center', 
                  gap: '1rem', 
                  padding: '0.75rem', 
                  background: 'rgba(255,255,255,0.05)', 
                  borderRadius: '4px', 
                  cursor: 'pointer',
                  border: '1px solid rgba(255,255,255,0.1)'
                }}
                onClick={() => {
                  onCenter(note.sectorNumber);
                  onClose();
                }}
                className="hover-highlight"
              >
                <div style={{ minWidth: '70px', fontWeight: 'bold', color: '#fff' }}>Sector {note.sectorNumber}</div>
                <div style={{ width: '80px' }}>
                  {badgeText && <span className={`note-badge ${badgeClass}`}>{badgeText}</span>}
                </div>
                <div style={{ flex: 1, whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis', color: '#a3c2cf' }}>
                  {note.notes}
                </div>
              </div>
            );
          })
        )}
      </div>
      <div style={{ display: 'flex', justifyContent: 'flex-end', padding: '1rem', borderTop: '1px solid rgba(255,255,255,0.1)' }}>
        <button className="sectorum-button primary" onClick={onClose}>CLOSE</button>
      </div>
    </SectorumModal>
  );
}
