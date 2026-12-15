import { useMemo, useState, useEffect } from 'react';
import { currentShipFor, hasInventory, isShipDocked, isShipLanded } from '../models';
import { useGalaxyStore, usePlayerStore, useSectorStore, useSessionStore, useCommunicationsStore } from '../state/stores';
import { useMovementStore } from '../state/movementStore';
import { usePlanetStore } from '../state/planetStore';
import { useMapStore } from '../state/mapStore';
import { GameShell } from './game/GameShell';
import { GravityScannerPanel } from './game/GravityScannerPanel';
import { PlanetLandingModal } from './game/PlanetLandingModal';
import { SectorumBadge } from './ui/SectorumBadge';
import { SectorumLoadingState } from './ui/SectorumLoadingState';
import { SectorumPanel } from './ui/SectorumPanel';
import { SectorumModal } from './ui/SectorumModal';
import { SectorEntityIcon } from './game/SectorEntityIcon';
import { ShipStateIndicators, getShipStateLabels } from './game/ShipStateIndicators';
import { ShipContactModal } from '../features/combat/ShipContactModal';
import { BattleReportModal } from '../features/combat/BattleReportModal';
import { BoardingModal } from '../features/ship/boarding/BoardingModal';
import { RecoverSectorItemModal } from '../features/sector-actions/RecoverSectorItemModal';
import { QuestItemModal } from '../features/quests/QuestItemModal';
import { TransferModal } from '../features/ship/transfer/TransferModal';
import { TowingModal } from '../features/ship/towing/TowingModal';
import { useCombatStore } from '../stores/useCombatStore';
import { Ship, SectorItem } from '../models';
import type { GameNavView } from './game/GameNav';
import { getPlanetOwnerLabel, getSectorItemOwnerLabel, getShipOwnerLabel } from '../features/sector/sectorOwnership';

import { createHailContact } from '../features/communications/hail/hailPresentation';
import { SectorActionsGrid } from '../features/sector-actions/SectorActionsGrid';
import { AdventureModal } from '../features/sector-actions/AdventureModal';
import { useAdventureStore, ADVENTURE_TYPE_NAMES } from '../state/adventureStore';
import { useNoticeStore } from '../state/noticeStore';
import { getSectorItemPresentation, isCapricaQuestFinished, isSectorItemVisible } from '../features/sector/sectorItemPresentation';
import { useQuestStore } from '../stores/useQuestStore';
import { getPlanetTypeLabel, sortPlanetsForDisplay } from '../features/planet/planetFormatting';
import { getShipImageUrl, isTrainingDrone } from '../features/sector/shipPresentation';
import { formatShipClass } from '../utils/formatters';

import { useTutorialStore } from '../state/tutorialStore';
import { tutorialSteps } from '../features/tutorial/tutorialSteps';


export function SectorScreen() {
  const logout = useSessionStore((state) => state.logout);
  const galaxyId = useGalaxyStore((state) => state.activeGalaxyId);
  const galaxy = useGalaxyStore((state) => state.galaxies.find((item) => item.galaxyID === state.activeGalaxyId));
  const leaveGalaxy = useGalaxyStore((state) => state.leave);
  const player = usePlayerStore((state) => state.player);
  const planetClasses = usePlayerStore((state) => state.planetClasses);
  const sector = useSectorStore((state) => state.sector);
  const scanResult = useSectorStore((state) => state.scanResult);
  const visitedSectors = useMapStore(state => state.visitedSectors);
  const mapHasLoaded = useMapStore(state => state.hasLoaded);
  const loadMapData = useMapStore(state => state.loadMapData);
  const orderedPlanets = useMemo(
    () => sortPlanetsForDisplay(sector?.planets ?? []),
    [sector?.planets],
  );

  useEffect(() => {
    if (!mapHasLoaded) {
      loadMapData();
    }
  }, [mapHasLoaded, loadMapData]);

  // Domain Store hooks
  const {
    moveShip,
  } = useMovementStore();



  const {
    landing,
    landingWarning,
    land,
    clearLandingWarning,
  } = usePlanetStore();

  const [activeView, setActiveView] = useState<GameNavView>('sector');
  const [scannerModalOpen, setScannerModalOpen] = useState(false);
  const [selectedContactShip, setSelectedContactShip] = useState<Ship | null>(null);
  const [selectedSectorItem, setSelectedSectorItem] = useState<SectorItem | null>(null);
  const [selectedQuestItem, setSelectedQuestItem] = useState<SectorItem | null>(null);
  const [boardingShip, setBoardingShip] = useState<Ship | null>(null);
  const [transferShip, setTransferShip] = useState<Ship | null>(null);
  const [towingShip, setTowingShip] = useState<Ship | null>(null);
  const [selectedPlanetId, setSelectedPlanetId] = useState<number | null>(null);

  const combatStore = useCombatStore();
  const openAdventure = useAdventureStore((s) => s.openAdventure);
  const adventureType = useAdventureStore((s) => s.adventureType);
  const isNavHazExploredThisSession = useAdventureStore((s) => s.isNavHazExploredThisSession);
  const isCapricaFinished = useQuestStore((state) => isCapricaQuestFinished(state.quests, player));
  const hasCapricaQuest = useQuestStore((state) => state.quests.some((quest) => quest.questKey === 'caprica'));

  const { isActive, currentStepIndex } = useTutorialStore();

  useEffect(() => {
    if (isActive) {
      const step = tutorialSteps[currentStepIndex];
      if (step && step.route) {
        setActiveView(step.route as GameNavView);
      }
    }
  }, [isActive, currentStepIndex]);

  useEffect(() => {
    if (scanResult) {
      setScannerModalOpen(true);
    }
  }, [scanResult]);

  const ship = useMemo(() => (player ? currentShipFor(player) : null), [player]);
  const hasPlanetScanner = hasInventory(ship, 'itemPlanetScanner');

  const isDocked = isShipDocked(ship);
  const isLanded = isShipLanded(ship);

  // Sync navigation view with ship state changes
  useEffect(() => {
    if (isDocked) {
      setActiveView('port');
    } else if (isLanded) {
      setActiveView('planet');
    }
  }, [isDocked, isLanded]);


  const handleLeaveGalaxy = () => {
    void leaveGalaxy();
  };

  const handleWarp = async (toSectorNumber: number) => {
    const success = await moveShip(toSectorNumber);
    if (success) {
      setActiveView('sector');
    }
  };

  const renderLocationShipOverlay = (locationShips: Ship[]) => {
    if (locationShips.length === 0) return undefined;

    return (
      <div className="sectorum-location-ship-overlay" aria-label="Ships at this location">
        {locationShips.map((locationShip) => {
          const isCurrentShip = locationShip.shipID === player?.currentShipID;
          const image = (
            <img
              src={getShipImageUrl(locationShip)}
              alt={locationShip.shipName || 'Ship'}
              onError={(event) => {
                if (!event.currentTarget.src.endsWith('/assets/images/ships/ship.png')) {
                  event.currentTarget.src = '/assets/images/ships/ship.png';
                }
              }}
            />
          );

          if (isCurrentShip) {
            return (
              <span
                className="sectorum-location-ship-current"
                key={locationShip.shipID}
                title={`YOUR CURRENT SHIP${getShipStateLabels(locationShip).length > 0 ? ` — ${getShipStateLabels(locationShip).join(', ')}` : ''}`}
              >
                {image}
              </span>
            );
          }

          return (
            <button
              type="button"
              className="sectorum-location-ship"
              key={locationShip.shipID}
              title={`Open contact for ${locationShip.shipName || 'ship'}${getShipStateLabels(locationShip).length > 0 ? ` — ${getShipStateLabels(locationShip).join(', ')}` : ''}`}
              aria-label={`Open contact for ${locationShip.shipName || 'ship'}${getShipStateLabels(locationShip).length > 0 ? `; status: ${getShipStateLabels(locationShip).join(', ')}` : ''}`}
              onClick={(event) => {
                event.stopPropagation();
                setSelectedContactShip(locationShip);
              }}
            >
              {image}
            </button>
          );
        })}
      </div>
    );
  };

  if (!player || !sector || !ship || !galaxyId) {
    return (
      <main className="sectorum-game-experience">
        <div className="login-backdrop" aria-hidden="true" />
        <div className="login-vignette" aria-hidden="true" />
        <div className="sectorum-loading-centered">
          <SectorumPanel corners className="sectorum-loading-card">
            <SectorumLoadingState
              message="ESTABLISHING QUANTUM LINK…"
              hint="Loading sector telemetry and ship systems"
              size="lg"
            />
          </SectorumPanel>
        </div>
      </main>
    );
  }

  // Calculate disruption timer if applicable
  const now = new Date();
  const disruptionEnds = sector.photonMissileDisruptionEnds ? new Date(sector.photonMissileDisruptionEnds) : null;
  const isDisrupted = disruptionEnds && disruptionEnds > now;
  const isFedspaceSector = sector.territoryID === 1 || sector.homeSector || sector.sectorNumber <= 10;
  const fedspaceShipLimit = 10;
  const shipsInOpenSpace = (sector.ships ?? []).filter(
    (s) => !s.cloaked && s.currentPortID === 0 && s.currentPlanetID === 0,
  );
  const isSectorAtCapacity = isFedspaceSector && shipsInOpenSpace.length >= fedspaceShipLimit;

  return (
    <>
      <GameShell
        galaxyName={galaxy?.galaxyName}
        player={player}
        ship={ship}
        sector={sector}
        onLogout={logout}
        onLeaveGalaxy={handleLeaveGalaxy}
        activeView={activeView}
        onChangeView={setActiveView}
        selectedPlanetId={selectedPlanetId}
        onSelectPlanetId={setSelectedPlanetId}
      >
        <div className="sectorum-sector-view-root">

          {/* Sector Overview Panel */}
          <SectorumPanel className="sectorum-sector-main-panel" corners>
            {/* Sector Header */}
            <div className="sectorum-sector-banner" data-tour-target="sector-banner">
              <div className="sectorum-sector-banner-left">
                <span className="sectorum-eyebrow">
                  {galaxy?.galaxyName ?? 'GALAXY'} // DEEP SPACE SECTOR
                </span>
                <div className="sectorum-sector-title-row">
                  <h2 className="sectorum-sector-name">SECTOR {sector.sectorNumber}</h2>
                  {sector.safeZone && (
                    <SectorumBadge variant="success" size="md" dot>
                      PROTECTED ZONE
                    </SectorumBadge>
                  )}
                  {sector.homeSector && (
                    <SectorumBadge variant="purple" size="md">
                      FEDERATION SECTOR
                    </SectorumBadge>
                  )}
                  {isDocked && (
                    <SectorumBadge variant="success" size="md" dot>
                      DOCKED AT PORT
                    </SectorumBadge>
                  )}
                  {isLanded && (
                    <SectorumBadge variant="success" size="md" dot>
                      LANDED ON PLANET
                    </SectorumBadge>
                  )}
                  {isDisrupted && (
                    <SectorumBadge variant="danger" size="md" dot>
                      SENSORS DISRUPTED
                    </SectorumBadge>
                  )}
                </div>
              </div>

              <div className="sectorum-sector-banner-tags">
                <SectorumBadge variant="muted" size="sm">
                  TERRITORY #{sector.territoryID}
                </SectorumBadge>
                <SectorumBadge variant="muted" size="sm">
                  CLASS {sector.sectorType}
                </SectorumBadge>

                <SectorumBadge variant={sector.safeZone ? 'success' : 'muted'} size="sm">
                  {sector.safeZone ? 'FEDERATION PEACE' : 'UNREGULATED'}
                </SectorumBadge>

                {isFedspaceSector && (
                  <SectorumBadge
                    variant={isSectorAtCapacity ? 'warning' : 'muted'}
                    size="sm"
                    dot={isSectorAtCapacity}
                    title={isSectorAtCapacity ? 'Federation space regulations limit open space to 10 ships. Excess unpiloted ships are subject to traffic-control relocation.' : undefined}
                  >
                    {isSectorAtCapacity
                      ? `FEDSPACE HIGH TRAFFIC (${shipsInOpenSpace.length}/${fedspaceShipLimit} SHIPS)`
                      : `FEDSPACE SHIPS: ${shipsInOpenSpace.length}/${fedspaceShipLimit}`}
                  </SectorumBadge>
                )}
              </div>
            </div>

            {/* Entity Icon Grid (Moved INSIDE SectorumPanel) */}
            <div className="sectorum-entity-icon-grid">
              
              {/* BEACONS (Always First) */}
              {sector.sectorItems
                .filter(item => item.itemKey.toLowerCase().includes('markerbeacon'))
                .map((item, idx) => (
                  <SectorEntityIcon
                    key={`beacon-${idx}`}
                    title="MARKERBEACON"
                    subtitle={item.itemData || 'BEACON'}
                    extra=""
                    imageUrl="/assets/images/markerbeacon.png"
                    onClick={() => setSelectedSectorItem(item)}
                  />
                ))}

              {/* PORT */}
              {sector.port && (
                <div data-tour-target="port-icon" style={{ display: 'contents' }}>
                  <SectorEntityIcon
                    title={sector.port.portClassification && sector.port.portClassification !== 'SPECIAL' ? `PORT (${sector.port.portClassification.toUpperCase()})` : "PORT"}
                    subtitle={sector.port.portName}
                    extra={sector.port.owningPlayerName ? `(${sector.port.owningPlayerName})` : ''}
                    imageUrl="/assets/images/port.png"
                    onClick={() => {
                      setActiveView('port');
                    }}
                    overlay={renderLocationShipOverlay(
                      sector.ships.filter((candidate) => candidate.currentPortID === sector.port?.portID),
                    )}
                  />
                </div>
              )}

              {/* PLANETS */}
              {orderedPlanets.map((planet) => {
                const ownerLabel = getPlanetOwnerLabel(planet);
                const shipsOnPlanet = sector.ships.filter(
                  (candidate) => candidate.currentPlanetID === planet.planetID
                    && (hasPlanetScanner || candidate.shipID === player.currentShipID),
                );
                return (
                  <SectorEntityIcon
                    key={planet.planetID}
                    title="PLANET"
                    subtitle={planet.planetName}
                    extra={
                      <>
                        <span className="sectorum-entity-icon-extra-line">{getPlanetTypeLabel(planet, planetClasses)}</span>
                        {ownerLabel && <span className="sectorum-entity-icon-extra-line">({ownerLabel})</span>}
                      </>
                    }
                    imageUrl={`/assets/images/map/class${(planet.planetClassKey || 'm').toLowerCase()}.png`}
                    onClick={() => {
                      usePlanetStore.setState({ landedPlanet: null }); // Ensure fresh state if just looking
                      setSelectedPlanetId(planet.planetID);
                      setActiveView('planet');
                    }}
                    overlay={renderLocationShipOverlay(shipsOnPlanet)}
                  />
                );
              })}

              {/* SHIPS */}
              {sector.ships
                .filter((s) => !s.cloaked && s.shipID !== player.currentShipID && s.currentPortID === 0 && s.currentPlanetID === 0)
                .map((contactShip) => {
                return (
                  <SectorEntityIcon
                    key={contactShip.shipID}
                    title={contactShip.shipName || 'UNKNOWN VESSEL'}
                    subtitle={isTrainingDrone(contactShip) ? 'TRAINING DRONE' : formatShipClass(contactShip.shipClassKey) || 'UNKNOWN CLASS'}
                    extra={isTrainingDrone(contactShip) ? 'UNOWNED' : getShipOwnerLabel(contactShip, player.playerID)}
                    imageUrl={getShipImageUrl(contactShip)}
                    statusIndicators={isTrainingDrone(contactShip) ? undefined : <ShipStateIndicators ship={contactShip} />}
                    onClick={() => setSelectedContactShip(contactShip)}
                  />
                );
                })}

              {/* OTHER SECTOR ITEMS (Fighters, Mines, etc.) */}
            {sector.sectorItems
              .filter(item => !item.itemKey.toLowerCase().includes('markerbeacon'))
              .filter(item => isSectorItemVisible(item, isCapricaFinished))
              .map((item, idx) => {
                const k = item.itemKey.toLowerCase();
                const ownerLabel = getSectorItemOwnerLabel(item);
                const questPresentation = getSectorItemPresentation(item, hasCapricaQuest, isCapricaFinished);
                let img = 'planets.png';
                if (k.includes('fighter')) img = 'fighters.png';
                else if (k.includes('trackingmine')) img = 'trackingmine.png';
                else if (k.includes('sentrymine')) img = 'sentrymine.png';
                else if (k.includes('minedisruptor')) img = 'minedisruptor.png';

                return (
                  <SectorEntityIcon
                    key={idx}
                    title={questPresentation?.title ?? item.itemKey.toUpperCase().replace(/^ITEM/, '')}
                    subtitle={questPresentation?.subtitle ?? item.itemCount.toLocaleString()}
                    extra={questPresentation?.extra ?? (ownerLabel ? `(${ownerLabel})` : '')}
                    imageUrl={questPresentation?.imageUrl ?? `/assets/images/${img}`}
                    onClick={() => {
                      if (questPresentation?.isQuestItem) {
                        setSelectedQuestItem(item);
                      } else {
                        setSelectedSectorItem(item);
                      }
                    }}
                  />
                );
              })}

              {/* ADVENTURES (non-navhaz) */}
              {sector.adventureType && sector.adventureType !== '' && (
                <SectorEntityIcon
                  title={ADVENTURE_TYPE_NAMES[sector.adventureType]?.toUpperCase() ?? 'ADVENTURE'}
                  subtitle="EXPLORE"
                  imageUrl={`/assets/images/adventures/${sector.adventureType}.png`}
                  onClick={() => openAdventure(sector.adventureType)}
                />
              )}

              {/* NAVHAZ EXPLORE */}
              {sector.navHaz > 0 && (
                <SectorEntityIcon
                  title="NAVHAZ"
                  subtitle={`${sector.navHaz > 100 ? '100.0' : sector.navHaz.toFixed(1)}%${sector.navHazExplored || isNavHazExploredThisSession(sector.sectorNumber) ? ' (✓)' : ''}`}
                  imageUrl="/assets/images/spacedebris.png"
                  onClick={() => {
                    if (sector.navHazExplored || isNavHazExploredThisSession(sector.sectorNumber)) {
                      useNoticeStore.getState().addNotice({
                        type: 'info',
                        title: 'ALREADY EXPLORED',
                        message: 'YOU HAVE ALREADY EXPLORED THE NAVHAZ IN THIS SECTOR TODAY. YOU MAY TRY AGAIN TOMORROW.',
                      });
                    } else {
                      openAdventure('navhaz');
                    }
                  }}
                />
              )}
          </div>
        </SectorumPanel>

        {/* Lower Two-Column Section: Warps & Actions */}
        <div className="sectorum-sector-lower-grid">
          {/* Warps Panel */}
          <SectorumPanel className="sectorum-sector-warps-panel" corners data-tour-target="warps-panel">
            <div className="sectorum-eyebrow" style={{ marginBottom: '1rem' }}>WARP CONDUITS</div>
            {sector.warps.length === 0 ? (
              <p className="text-muted font-mono" style={{ padding: '2rem', textAlign: 'center' }}>NO WARP CONDUITS DETECTED</p>
            ) : (
              <div className="sectorum-entity-icon-grid sectorum-entity-icon-grid-small">
                {sector.warps.map((warp) => {
                  let variant: 'wormhole' | 'explored' | 'unexplored' = 'unexplored';
                  if (warp.warpType === 3) {
                    variant = 'wormhole';
                  } else if (!mapHasLoaded || visitedSectors.some(vs => vs.sectorNumber === warp.sectorNumberTo)) {
                    variant = 'explored';
                  }

                  return (
                    <SectorEntityIcon
                      key={warp.warpID || warp.sectorNumberTo}
                      title=""
                      subtitle={String(warp.sectorNumberTo)}
                      imageUrl="/assets/images/map/warpindicator.png"
                      variant={variant}
                      onClick={() => handleWarp(warp.sectorNumberTo)}
                    />
                  );
                })}
              </div>
            )}
          </SectorumPanel>

          {/* Sector Actions Panel */}
          <SectorumPanel className="sectorum-sector-actions-panel" corners>
            <div className="sectorum-eyebrow" style={{ marginBottom: '1rem' }}>SECTOR ACTIONS</div>
            <SectorActionsGrid />
          </SectorumPanel>
        </div>

        <SectorumModal
          isOpen={scannerModalOpen}
          onClose={() => {
            setScannerModalOpen(false);
            useSectorStore.setState({ scanResult: '' });
          }}
          title="Gravimetric Analysis"
          eyebrow="SENSOR TELEMETRY"
          maxWidth="960px"
        >
          <GravityScannerPanel
            scanResult={scanResult}
            currentSectorNumber={sector.sectorNumber}
          />
        </SectorumModal>
        </div>
      </GameShell>

      {/* Planet Landing Warning Modal */}
      {landingWarning && (
        <PlanetLandingModal
          warning={landingWarning}
          landing={landing}
          onConfirm={async () => {
            const success = await land(landingWarning.planet, true);
            if (success) {
              setActiveView('planet');
            }
          }}
          onCancel={clearLandingWarning}
        />
      )}

      {selectedContactShip && (
        <ShipContactModal
          ship={selectedContactShip}
          onClose={() => setSelectedContactShip(null)}
          onBoard={() => {
            setBoardingShip(selectedContactShip);
            setSelectedContactShip(null);
          }}
          onTransfer={() => {
            setTransferShip(selectedContactShip);
            setSelectedContactShip(null);
          }}
          onTow={() => {
            setTowingShip(selectedContactShip);
            setSelectedContactShip(null);
          }}
          onHail={() => {
            useCommunicationsStore.getState().openHailContact(createHailContact(selectedContactShip));
            setActiveView('comms');
            setSelectedContactShip(null);
          }}
        />
      )}

      {boardingShip && (
        <BoardingModal
          ship={boardingShip}
          onClose={() => setBoardingShip(null)}
        />
      )}

      {transferShip && (
        <TransferModal
          ship={transferShip}
          onClose={() => setTransferShip(null)}
        />
      )}

      {towingShip && (
        <TowingModal
          ship={towingShip}
          onClose={() => setTowingShip(null)}
        />
      )}

      {combatStore.targetShipId !== undefined && combatStore.showBattleReport && combatStore.lastReport && (
        <BattleReportModal
          report={combatStore.lastReport}
          onClose={() => combatStore.clearReport()}
          onBoard={
            combatStore.lastReport.targetDisabled 
              ? () => {
                  combatStore.clearReport();
                  if (combatStore.targetShipId) {
                    const disabledShip = sector?.ships.find(s => s.shipID === combatStore.targetShipId);
                    if (disabledShip) setBoardingShip(disabledShip);
                  }
                } 
              : undefined
          }
        />
      )}

      <RecoverSectorItemModal
        isOpen={!!selectedSectorItem}
        onClose={() => setSelectedSectorItem(null)}
        item={selectedSectorItem}
      />

      <QuestItemModal
        isOpen={!!selectedQuestItem}
        onClose={() => setSelectedQuestItem(null)}
        onViewQuests={() => {
          setSelectedQuestItem(null);
          setActiveView('quests');
        }}
        item={selectedQuestItem}
      />

      {adventureType && <AdventureModal />}
    </>
  );
}
