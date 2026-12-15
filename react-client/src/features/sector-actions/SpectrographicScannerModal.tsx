import { useMemo, useState } from 'react';
import { useSectorActionsStore } from '../../stores/useSectorActionsStore';
import { usePlayerStore, useSectorStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { parseSector, type PlanetSummary, type Sector, type SectorItem, type Ship } from '../../models';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { getPlanetTypeLabel, sortPlanetsForDisplay } from '../planet/planetFormatting';
import { getShipStateLabels } from '../../components/game/ShipStateIndicators';
import { useQuestStore } from '../../stores/useQuestStore';
import { isCapricaQuestFinished, isCapricaQuestItem, isSectorItemVisible } from '../sector/sectorItemPresentation';
import { formatEntityKey, formatShipClass } from '../../utils/formatters';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

/** Parse a completed scanner response once so the result view can render all detected entities. */
export function parseSpectrographicScanResult(result: string): Sector | null {
  try {
    const payload = JSON.parse(result);
    if (payload === null || typeof payload !== 'object') return null;
    return parseSector(payload as Record<string, unknown>);
  } catch {
    return null;
  }
}

interface ScanEntityRowProps {
  category: string;
  name: string;
  classification?: string;
  details: string[];
}

function ScanEntityRow({ category, name, classification, details }: ScanEntityRowProps) {
  return (
    <article className="spectrographic-scan-row">
      <div className="spectrographic-scan-row-heading">
        <span className="spectrographic-scan-row-category">{category}</span>
        <strong className="text-bright">{name}</strong>
        {classification && <span className="spectrographic-scan-row-class">{classification}</span>}
      </div>
      <div className="spectrographic-scan-row-details">
        {details.map((detail) => <span key={detail}>{detail}</span>)}
      </div>
    </article>
  );
}

function formatItemName(item: SectorItem, hasCapricaQuest: boolean, isCapricaFinished: boolean): string {
  if (isCapricaQuestItem(item)) {
    return hasCapricaQuest && !isCapricaFinished ? 'CAPRICA MAP FRAGMENT' : 'MYSTERIOUS TABLET';
  }

  return formatEntityKey(item.itemKey).toUpperCase() || item.itemKey.toUpperCase();
}

function formatShipLocation(ship: Ship, sector: Sector): string {
  if (ship.currentPortID > 0) {
    const portName = sector.port?.portID === ship.currentPortID ? sector.port.portName : 'UNKNOWN PORT';
    return `AT PORT: ${portName}`;
  }

  if (ship.currentPlanetID > 0) {
    const planet = sector.planets.find((candidate) => candidate.planetID === ship.currentPlanetID);
    return `ON PLANET: ${planet?.planetName ?? 'UNKNOWN PLANET'}`;
  }

  return 'IN SPACE';
}

function getPlanetCapabilities(citadelLevel: number): string {
  const capabilities: Array<[number, string]> = [
    [1, 'VAULT'],
    [2, 'FIGHTERS'],
    [3, 'ION CANNONS'],
    [5, 'PLANETARY SHIELDS'],
    [6, 'TRACTOR BEAM'],
  ];
  const availableCapabilities = capabilities
    .filter(([level]) => citadelLevel >= level)
    .map(([, name]) => name);

  return availableCapabilities.length > 0 ? `CAPABILITIES: ${availableCapabilities.join(' • ')}` : '';
}

export function SpectrographicScannerModal({ isOpen, onClose }: Props) {
  const sector = useSectorStore(state => state.sector);
  const planetClasses = usePlayerStore(state => state.planetClasses);
  const player = usePlayerStore(state => state.player);
  const quests = useQuestStore(state => state.quests);
  const isCapricaFinished = isCapricaQuestFinished(quests, player);
  const hasCapricaQuest = quests.some(q => q.questKey === 'caprica');
  const runSpectrographicScanner = useSectorActionsStore(state => state.runSpectrographicScanner);
  const working = useSectorActionsStore(state => state.working);

  const [selectedTarget, setSelectedTarget] = useState<number | ''>('');
  const [result, setResult] = useState<string | null>(null);
  const [scannedSectorNumber, setScannedSectorNumber] = useState<number | null>(null);
  const scannedSector = useMemo(
    () => (result ? parseSpectrographicScanResult(result) : null),
    [result],
  );

  if (!sector) return null;

  const handleScan = async () => {
    if (selectedTarget === '') return;
    const res = await runSpectrographicScanner(sectorumApi, selectedTarget);
    const parsed = res ? parseSpectrographicScanResult(res) : null;
    setScannedSectorNumber(parsed?.sectorNumber ?? null);
    setResult(res);
  };

  const closeAndReset = () => {
    setResult(null);
    setScannedSectorNumber(null);
    setSelectedTarget('');
    onClose();
  };

  const visibleItems = scannedSector?.sectorItems.filter((item) =>
    isSectorItemVisible(item, isCapricaFinished),
  ) ?? [];
  const visiblePlanets = scannedSector ? sortPlanetsForDisplay(scannedSector.planets) : [];
  const visibleShips = scannedSector?.ships ?? [];
  const hasDetectedEntities = Boolean(
    scannedSector && (
      scannedSector.navHaz > 0
      || scannedSector.port
      || visiblePlanets.length > 0
      || visibleShips.length > 0
      || visibleItems.length > 0
    )
  );

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={closeAndReset}
      title={scannedSectorNumber === null ? 'Spectrographic Scan' : `Spectrographic Scan: sector ${scannedSectorNumber}`}
      eyebrow="SENSOR SYSTEM"
      maxWidth="960px"
    >
      <div className="sectorum-modal-body">
        {!result ? (
          <>
            <p className="text-muted" style={{ marginBottom: '1rem' }}>
              Select an adjacent sector to scan for elemental signatures, vessels, installations, and debris.
            </p>
            <select
              value={selectedTarget}
              onChange={(e) => setSelectedTarget(e.target.value === '' ? '' : Number(e.target.value))}
              className="sectorum-input"
              style={{ width: '100%', padding: '0.5rem', marginBottom: '1rem' }}
            >
              <option value="" disabled>Select Target Sector</option>
              {sector.warps.map(w => (
                <option key={w.warpID} value={w.sectorNumberTo}>
                  Sector {w.sectorNumberTo}
                </option>
              ))}
            </select>
            <div className="sectorum-modal-actions" style={{ justifyContent: 'flex-end' }}>
              <SectorumButton onClick={handleScan} disabled={selectedTarget === '' || working} variant="primary">
                {working ? 'SCANNING...' : 'INITIATE SCAN'}
              </SectorumButton>
            </div>
          </>
        ) : (
          <>
            {scannedSector ? (
              <div className="spectrographic-scan-result" aria-live="polite">
                <div className="spectrographic-scan-summary">
                  <span>SECTOR {scannedSector.sectorNumber}</span>
                  <span>{scannedSector.navHaz > 0 ? `NAVHAZ ${Math.min(scannedSector.navHaz, 100).toFixed(1)}%` : 'NO NAVHAZ'}</span>
                  <span>{visibleShips.length} SHIP{visibleShips.length === 1 ? '' : 'S'} DETECTED</span>
                  <span>{visiblePlanets.length} PLANET{visiblePlanets.length === 1 ? '' : 'S'}</span>
                  <span>{visibleItems.length} ITEM STACK{visibleItems.length === 1 ? '' : 'S'}</span>
                </div>

                <div className="spectrographic-scan-list">
                  {scannedSector.navHaz > 0 && (
                    <ScanEntityRow
                      category="NAVHAZ"
                      name={`${Math.min(scannedSector.navHaz, 100).toFixed(1)}%`}
                      classification="NAVIGATION HAZARD"
                      details={[
                        'ENTRY RISK: SHIP DAMAGE POSSIBLE',
                        scannedSector.navHazExplored ? 'STATUS: EXPLORED TODAY' : 'STATUS: NOT EXPLORED TODAY',
                      ]}
                    />
                  )}

                  {scannedSector.port && (
                    <ScanEntityRow
                      category="PORT"
                      name={scannedSector.port.portName}
                      classification={scannedSector.port.portClassification || 'UNKNOWN CLASS'}
                      details={[
                        `SHIPS DOCKED: ${scannedSector.port.numberOfShipsAtPort ?? scannedSector.ships.filter((ship) => ship.currentPortID === scannedSector.port?.portID).length}`,
                        `OWNING PLAYER: ${scannedSector.port.owningPlayerName || 'NONE'}`,
                        `PORT ID: ${scannedSector.port.portID}`,
                      ]}
                    />
                  )}

                  {visiblePlanets.map((planet: PlanetSummary) => {
                    const details = [
                      `OWNING PLAYER: ${planet.owningPlayerName || 'NONE'}`,
                      ...(planet.owningCorporationID > 0 || planet.owningCorporationName
                        ? [`OWNING CORPORATION: ${planet.owningCorporationName || `CORP #${planet.owningCorporationID}`}`]
                        : []),
                      `SHIPS ON GROUND: ${planet.numberOfShipsOnPlanet}`,
                    ];
                    if (planet.planetStatsHidden) {
                      details.push('PLANETARY STATS: HIDDEN BY CITADEL');
                    } else if (planet.citadelLevel !== undefined) {
                      details.push(`CITADEL LEVEL: ${planet.citadelLevel}`);
                      const capabilities = getPlanetCapabilities(planet.citadelLevel);
                      if (capabilities) details.push(capabilities);
                      if (planet.fighters !== undefined) details.push(`FIGHTERS: ${planet.fighters.toLocaleString()}`);
                      if (planet.planetaryShields !== undefined) details.push(`PLANETARY SHIELDS: ${planet.planetaryShields.toLocaleString()}`);
                    }
                    return (
                      <ScanEntityRow
                        key={planet.planetID}
                        category="PLANET"
                        name={planet.planetName}
                        classification={getPlanetTypeLabel(planet, planetClasses)}
                        details={details}
                      />
                    );
                  })}

                  {visibleShips.map((ship: Ship) => {
                    const states = getShipStateLabels(ship);
                    return (
                      <ScanEntityRow
                        key={ship.shipID}
                        category="SHIP"
                        name={ship.shipName}
                        classification={formatShipClass(ship.shipClassKey).toUpperCase()}
                        details={[
                          `OWNING PLAYER: ${ship.owningPlayerName || 'NONE'}`,
                          ...(ship.owningCorporationID > 0 || ship.owningCorporationName
                            ? [`OWNING CORPORATION: ${ship.owningCorporationName || `CORP #${ship.owningCorporationID}`}`]
                            : []),
                          `LOCATION: ${formatShipLocation(ship, scannedSector)}`,
                          ...(states.length > 0 ? [`STATUS: ${states.join(', ')}`] : []),
                        ]}
                      />
                    );
                  })}

                  {visibleItems.map((item) => (
                    <ScanEntityRow
                      key={`${item.itemKey}-${item.sectorItemID}`}
                      category="ITEM"
                      name={formatItemName(item, hasCapricaQuest, isCapricaFinished)}
                      details={[
                        `COUNT: ${item.itemCount.toLocaleString()}`,
                        ...(item.damagedCount > 0 ? [`DAMAGED: ${item.damagedCount.toLocaleString()}`] : []),
                        `OWNING PLAYER: ${item.owningPlayerName || 'NONE'}`,
                        ...(item.owningCorporationName
                          ? [`OWNING CORPORATION: ${item.owningCorporationName}`]
                          : []),
                      ]}
                    />
                  ))}

                  {!hasDetectedEntities && (
                    <p className="text-warning spectrographic-scan-empty">NOTHING DETECTED IN THIS SECTOR!</p>
                  )}
                </div>
              </div>
            ) : (
              <pre className="spectrographic-scan-raw-result">{result}</pre>
            )}
            <div className="sectorum-modal-actions">
              <SectorumButton onClick={closeAndReset}>CLOSE</SectorumButton>
            </div>
          </>
        )}
      </div>
    </SectorumModal>
  );
}
