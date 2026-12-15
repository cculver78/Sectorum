import React, { useEffect, useState } from 'react';
import { useMapStore } from '../../state/mapStore';
import { usePlayerStore, useSessionStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import type { MapNote, OuterRimSector } from '../../models';
import { SectorumButton } from '../../components/ui';

export interface StarmapPortDisplay {
  label: string;
  actionCode: string;
}

function formatGatewayTimeRemaining(expiresAtUtc: string, now: number): string {
  const normalized = /(?:Z|[+-]\d{2}:?\d{2})$/i.test(expiresAtUtc) ? expiresAtUtc : `${expiresAtUtc}Z`;
  const remaining = Math.max(0, Date.parse(normalized) - now);
  const minutes = Math.ceil(remaining / 60000);
  const days = Math.floor(minutes / 1440);
  const hours = Math.floor((minutes % 1440) / 60);
  if (days > 0) return `${days}d ${hours}h`;
  if (hours > 0) return `${hours}h ${minutes % 60}m`;
  return `${minutes % 60}m`;
}

/**
 * PortType is a legacy facility/type value. Standard ports use
 * portClassification for the player-facing buy/sell pattern (for example,
 * BSB, SSS, or BBS); special ports use that same field for their facility
 * name. Keep the player-facing classification prominent instead of treating
 * the standard-port type value as the class by itself.
 */
export function getStarmapPortDisplay(portType: number, portClassification?: string | null): StarmapPortDisplay {
  const classification = (portClassification || '').trim().toUpperCase();
  if (/^[BS]{3}$/.test(classification)) {
    return { label: `Class ${classification}`, actionCode: classification };
  }

  if (classification && classification !== '_') {
    return { label: classification, actionCode: '' };
  }

  return { label: `Port type ${portType}`, actionCode: '' };
}

export interface SectorInspectorProps {
  sectorNumber: number;
  onClose: () => void;
  onTravel?: () => void | Promise<void>;
  travelDisabled?: boolean;
  isOuterRim?: boolean;
  outerRimSectorData?: OuterRimSector;
}

export function SectorInspector({ sectorNumber, onClose, onTravel, travelDisabled = false, isOuterRim = false, outerRimSectorData }: SectorInspectorProps) {
  const { visitedSectors, mapNotes, knownObjectives, gateways, addOrUpdateNote, removeNote } = useMapStore();
  const player = usePlayerStore((state) => state.player);
  
  const [isEditingNote, setIsEditingNote] = useState(false);
  const [isRemovingNote, setIsRemovingNote] = useState(false);
  const [isTraversing, setIsTraversing] = useState(false);
  const [noteText, setNoteText] = useState('');
  const [noteType, setNoteType] = useState<'good' | 'bad' | 'warning' | null>(null);

  const sectorData = visitedSectors.find(v => v.sectorNumber === sectorNumber);
  const note = mapNotes[sectorNumber];
  const objective = knownObjectives.find(o => o.sectorNumber === sectorNumber && o.state === 'active');
  const gateway = gateways.find(g => g.CoreSectorNumber === sectorNumber);
  const [clockNow, setClockNow] = useState(Date.now());
  useEffect(() => {
    if (!gateway) return;
    const timer = window.setInterval(() => setClockNow(Date.now()), 30000);
    return () => window.clearInterval(timer);
  }, [gateway?.GatewayID]);
  const portDisplay = sectorData?.portType ? getStarmapPortDisplay(sectorData.portType, sectorData.portClassification) : null;
  const currentSectorNumber = isOuterRim ? player?.currentOuterRimSectorNumber : player?.currentSectorNumber;
  const canTravel = Boolean(onTravel && player && sectorNumber !== currentSectorNumber);
  const travelAction = canTravel ? (
    <div className="starmap-travel-action">
      <span className="starmap-travel-hint">READY TO NAVIGATE</span>
      <SectorumButton
        variant="primary"
        size="sm"
        disabled={travelDisabled}
        loading={travelDisabled}
        onClick={() => void onTravel?.()}
      >
        TRAVEL TO SECTOR
      </SectorumButton>
    </div>
  ) : null;

  const handleEditNote = () => {
    if (note) {
      setNoteText(note.notes);
      setNoteType(note.goodSector ? 'good' : note.warningSector ? 'warning' : note.badSector ? 'bad' : null);
    } else {
      setNoteText('');
      setNoteType(null);
    }
    setIsEditingNote(true);
  };

  const handleSaveNote = () => {
    const newNote: MapNote = {
      mapNoteID: note ? note.mapNoteID : 0,
      galaxyID: sectorData?.galaxyID || 0,
      sectorNumber,
      playerID: sectorData?.playerID || 0,
      notes: noteText.trim(),
      goodSector: noteType === 'good',
      warningSector: noteType === 'warning',
      badSector: noteType === 'bad',
    };
    
    if (newNote.notes === '' && !newNote.goodSector && !newNote.warningSector && !newNote.badSector) {
      if (note) removeNote(note.mapNoteID, sectorNumber);
    } else {
      addOrUpdateNote(newNote);
    }
    setIsEditingNote(false);
  };

  const handleRemoveNote = async () => {
    if (!note) return;

    setIsRemovingNote(true);
    try {
      await removeNote(note.mapNoteID, sectorNumber);
    } finally {
      setIsRemovingNote(false);
    }
  };

  const handleTraverseGateway = async (gatewayId: number) => {
    const galaxyId = player?.galaxyID;
    if (!galaxyId) return;
    const sessionGuid = useSessionStore.getState().sessionGuid;
    setIsTraversing(true);
    try {
      await sectorumApi.outerRim.traverseGateway(galaxyId, gatewayId, 'Enter', sessionGuid);
      // Force a full player reload to sync WorldLocation updates
      await usePlayerStore.getState().load(galaxyId);
      onClose();
    } catch (e) {
      console.error(e);
      alert('Failed to traverse gateway');
    } finally {
      setIsTraversing(false);
    }
  };

  if (isOuterRim) {
    return (
      <div className="sector-inspector">
        <div className="inspector-header">
          <h3>OUTER RIM SECTOR {sectorNumber}</h3>
          <button className="icon-button" onClick={onClose}>×</button>
        </div>
        <div className="inspector-body">
          {travelAction}
          {outerRimSectorData ? (
            <>
              <div className="data-row"><span className="label">Name:</span><span className="value">{outerRimSectorData.SectorName}</span></div>
              <div className="data-row"><span className="label">Survey:</span><span className="value">{['Unknown', 'Detected', 'Surveyed', 'Mapped', 'Analyzed'][outerRimSectorData.SurveyTier] ?? 'Unknown'}</span></div>
              {outerRimSectorData.HazardType && <div className="data-row"><span className="label">Hazard:</span><span className="value text-danger">{outerRimSectorData.HazardType} · severity {outerRimSectorData.HazardSeverity}</span></div>}
              {outerRimSectorData.HasRuins && <div className="data-row"><span className="label">Discovery:</span><span className="value text-highlight">Ruins detected</span></div>}
            </>
          ) : <p className="text-muted">Sector data is not available.</p>}
        </div>
      </div>
    );
  }

  if (!sectorData) {
    return (
      <div className="sector-inspector">
        <div className="inspector-header">
          <h3>SECTOR {sectorNumber}</h3>
          <button className="icon-button" onClick={onClose}>×</button>
        </div>
        <div className="inspector-body">
          {travelAction}
          <p className="text-muted">No data available for this sector.</p>
        </div>
      </div>
    );
  }

  return (
    <div className="sector-inspector">
      <div className="inspector-header">
        <h3>SECTOR {sectorNumber}</h3>
        <button className="icon-button" onClick={onClose}>×</button>
      </div>

      <div className="inspector-body">
        {travelAction}

        {sectorData.planets && (
          <div className="data-row">
            <span className="label">Planets:</span>
            <span className="value text-highlight">Detected</span>
          </div>
        )}

        {sectorData.portType > 0 && (
          <div className="data-row">
            <span className="label">Starport:</span>
            <span className="value starmap-port-value">
              <span className="starmap-port-label">{portDisplay?.label}</span>
              {portDisplay?.actionCode && (
                <span
                  className="starmap-port-action-code"
                  title={`Buy/sell action code: ${portDisplay.actionCode}`}
                >
                  <span className="starmap-port-action-label">ACTION CODE</span>
                </span>
              )}
            </span>
          </div>
        )}

        {sectorData.dangerInSector && (
          <div className="data-row">
            <span className="label text-danger">WARNING:</span>
            <span className="value text-danger">Unknown Assets Detected</span>
          </div>
        )}

        {gateway && (
          <div className="inspector-section objective-section">
            <h4 style={{ color: '#a841ff' }}>OUTER RIM GATEWAY</h4>
            <div className="data-row">
              <span className="label">REGION:</span>
              <span className="value">{gateway.RegionID}</span>
            </div>
            <div className="data-row">
              <span className="label">TYPE:</span>
              <span className="value">{gateway.GatewayType}</span>
            </div>
            <div className="data-row">
              <span className="label">STABILITY:</span>
              <span className="value text-highlight">{gateway.StabilityPct}%</span>
            </div>
            <div className="data-row">
              <span className="label">REGION CLOSES IN:</span>
              <span className="value">{formatGatewayTimeRemaining(gateway.ExpiresAtUtc, clockNow)}</span>
            </div>
            <div className="data-row" style={{ marginTop: '10px' }}>
              <SectorumButton 
                variant="primary" 
                size="sm" 
                loading={isTraversing}
                onClick={() => handleTraverseGateway(gateway.GatewayID)}
              >
                ENTER GATEWAY
              </SectorumButton>
            </div>
          </div>
        )}

        {objective && (
          <div className="inspector-section objective-section">
            <h4>KNOWN OBJECTIVE</h4>
            <p className="text-highlight">{objective.objectiveType.replace(/_/g, ' ').toUpperCase()}</p>
            <p>Escalation Level: {objective.escalationLevel}</p>
          </div>
        )}

        <div className="inspector-section note-section">
          <h4>MAP NOTE</h4>
          {isEditingNote ? (
            <div className="note-editor">
              <div className="note-type-toggles">
                <button 
                  className={`toggle-btn ${noteType === 'good' ? 'active-good' : ''}`}
                  onClick={() => setNoteType(noteType === 'good' ? null : 'good')}
                >SAFE</button>
                <button 
                  className={`toggle-btn ${noteType === 'warning' ? 'active-warning' : ''}`}
                  onClick={() => setNoteType(noteType === 'warning' ? null : 'warning')}
                >WARN</button>
                <button 
                  className={`toggle-btn ${noteType === 'bad' ? 'active-bad' : ''}`}
                  onClick={() => setNoteType(noteType === 'bad' ? null : 'bad')}
                >DANGER</button>
              </div>
              <textarea 
                value={noteText}
                onChange={e => setNoteText(e.target.value)}
                placeholder="Enter sector notes..."
              />
              <div className="note-actions">
                <button className="sectorum-button primary small" onClick={handleSaveNote}>SAVE</button>
                <button className="sectorum-button small" onClick={() => setIsEditingNote(false)}>CANCEL</button>
              </div>
            </div>
          ) : (
            <div className="note-display">
              {note ? (
                <>
                  {note.goodSector && <span className="note-badge good">SAFE</span>}
                  {note.warningSector && <span className="note-badge warning">WARNING</span>}
                  {note.badSector && <span className="note-badge bad">DANGER</span>}
                  {note.notes && <p className="note-text">{note.notes}</p>}
                </>
              ) : (
                <p className="text-muted">No notes for this sector.</p>
              )}
              <div className="note-display-actions">
                <button className="sectorum-button small" onClick={handleEditNote}>
                  {note ? 'EDIT NOTE' : 'ADD NOTE'}
                </button>
                {note && (
                  <SectorumButton
                    variant="danger"
                    size="sm"
                    loading={isRemovingNote}
                    onClick={() => void handleRemoveNote()}
                  >
                    REMOVE NOTE
                  </SectorumButton>
                )}
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
