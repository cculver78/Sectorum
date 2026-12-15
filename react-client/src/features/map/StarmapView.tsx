import React, { useEffect, useLayoutEffect, useMemo, useRef, useState } from 'react';
import { useMapStore } from '../../state/mapStore';
import { useGalaxyStore, usePlayerStore, useSectorStore, useSessionStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { useCombatStore } from '../../stores/useCombatStore';
import { StarmapCanvas } from './StarmapCanvas';
import { buildStarmapLayout, buildOuterRimLayout } from './starmapLayout';
import { SectorInspector } from './SectorInspector';
import { StarmapControls } from './StarmapControls';
import { StarmapEnterSectorModal } from './StarmapEnterSectorModal';
import { StarmapNotesModal } from './StarmapNotesModal';
import { StarmapLegendModal } from './StarmapLegendModal';
import { StarmapMoveConfirmModal } from './StarmapMoveConfirmModal';
import { StarmapAutopilotModal } from './StarmapAutopilotModal';
import { StarmapAutopilotHaltedModal } from './StarmapAutopilotHaltedModal';
import { OuterRimHUD } from './OuterRimHUD';
import { SectorumButton, SectorumModal, SectorumPanel } from '../../components/ui';
import { useMovementStore } from '../../state/movementStore';
import { useStarNamingStore } from '../../stores/useStarNamingStore';
import type { NamedStarMapFocus, StarmapNamedStar } from './starmapTypes';
import { getContextMenuPosition } from './starmapContextMenu';
import './Starmap.css';

interface HaltedAutopilotContext {
  path: number[];
  apMode: string;
  sectorNumber: number;
  reasonText?: string;
  allowRedSectors: boolean;
  requestedDestinationSector: number;
  redSectorHalt?: boolean;
}

export interface StarmapViewProps {
  onWarpComplete?: () => void;
}

export function StarmapView({ onWarpComplete }: StarmapViewProps) {
  const { player } = usePlayerStore();
  const { activeGalaxyId, galaxies } = useGalaxyStore();
  const galaxyName = galaxies.find((galaxy) => galaxy.galaxyID === activeGalaxyId)?.galaxyName;
  const {
    visitedSectors,
    mapNotes,
    knownObjectives,
    namedStars,
    showStars,
    gateways,
    routePath,
    selectedSectorNumber,
    routeAllowRedSectors,
    selectSector,
    loadMapData,
    setShowStars,
    hasLoaded,
    loadedGalaxyId,
    pendingNamedStarFocus,
    clearNamedStarFocus,
    clearRoute,
    isLoading,
    error,
    mapMode,
    outerRimMap,
    outerRimMapRegionId,
    loadOuterRimMap
  } = useMapStore();
  const namingModeActive = useStarNamingStore((state) => state.namingModeActive);
  const creditsAvailable = useStarNamingStore((state) => state.creditsAvailable);
  const setNamingModeActive = useStarNamingStore((state) => state.setNamingModeActive);
  const namingRequestPending = useStarNamingStore((state) => state.isLoading);

  const moveShip = useMovementStore((state) => state.moveShip);
  const isMoving = useMovementStore((state) => state.moving);
  const autopilotResolution = useMovementStore((state) => state.autopilotResolution);
  const clearAutopilotHalt = useMovementStore((state) => state.clearAutopilotHalt);
  const autopilotHalt = useMovementStore((state) => state.autopilotHalt);
  const clearAutopilotResolution = useMovementStore((state) => state.clearAutopilotResolution);
  const showBattleReport = useCombatStore((state) => state.showBattleReport);

  const [contextMenu, setContextMenu] = useState<{sectorNumber: number, x: number, y: number} | null>(null);
  const [contextMenuPosition, setContextMenuPosition] = useState<{ left: number; top: number } | null>(null);
  const contextMenuRef = useRef<HTMLDivElement>(null);
  const [centerRequestedOn, setCenterRequestedOn] = useState<number | null>(null);
  const [hasCenteredOnLoad, setHasCenteredOnLoad] = useState(false);
  const [isEnterSectorOpen, setIsEnterSectorOpen] = useState(false);
  const [isNotesOpen, setIsNotesOpen] = useState(false);
  const [isLegendOpen, setIsLegendOpen] = useState(false);
  const [isMoveConfirmOpen, setIsMoveConfirmOpen] = useState(false);
  const [isAutopilotModalOpen, setIsAutopilotModalOpen] = useState(false);
  const [isAutopilotHaltedModalOpen, setIsAutopilotHaltedModalOpen] = useState(false);
  const [haltedAutopilotContext, setHaltedAutopilotContext] = useState<HaltedAutopilotContext | null>(null);
  const [pendingAutopilotAfterBattle, setPendingAutopilotAfterBattle] = useState<HaltedAutopilotContext | null>(null);
  const [zoomRequest, setZoomRequest] = useState<{ id: number; delta: number } | null>(null);
  const [selectedStar, setSelectedStar] = useState<StarmapNamedStar | null>(null);
  const [inspectedStar, setInspectedStar] = useState<StarmapNamedStar | null>(null);
  const [customStarName, setCustomStarName] = useState('');
  const [starNameError, setStarNameError] = useState('');
  const [centerOnNamedStar, setCenterOnNamedStar] = useState<NamedStarMapFocus | null>(null);
  const [outerRimTravelError, setOuterRimTravelError] = useState('');
  const [isOuterRimTraveling, setIsOuterRimTraveling] = useState(false);
  const autopilotPendingDepartureRef = React.useRef(false);

  useEffect(() => {
    if (!autopilotResolution) return;

    const context: HaltedAutopilotContext = {
      path: autopilotResolution.path,
      apMode: autopilotResolution.apMode,
      sectorNumber: autopilotResolution.sectorNumber,
      reasonText: 'Autopilot paused after resolving a sector-entry hazard.',
      allowRedSectors: autopilotResolution.allowRedSectors,
      requestedDestinationSector: autopilotResolution.requestedDestinationSector,
    };
    clearAutopilotResolution();

    if (autopilotResolution.battleReportShown) {
      setPendingAutopilotAfterBattle(context);
    } else {
      setHaltedAutopilotContext(context);
      setIsAutopilotHaltedModalOpen(true);
    }
  }, [autopilotResolution, clearAutopilotResolution]);

  useEffect(() => {
    if (showBattleReport || !pendingAutopilotAfterBattle) return;

    setHaltedAutopilotContext(pendingAutopilotAfterBattle);
    setPendingAutopilotAfterBattle(null);
    setIsAutopilotHaltedModalOpen(true);
  }, [showBattleReport, pendingAutopilotAfterBattle]);

  useEffect(() => {
    if (!autopilotPendingDepartureRef.current || !autopilotHalt?.path?.length) return;

    autopilotPendingDepartureRef.current = false;
    setHaltedAutopilotContext({
      path: autopilotHalt.path,
      apMode: autopilotHalt.apMode || 'standard',
      sectorNumber: autopilotHalt.threatSectorNumber,
      reasonText: autopilotHalt.reasonText,
      allowRedSectors: autopilotHalt.allowRedSectors ?? false,
      requestedDestinationSector: autopilotHalt.requestedDestinationSector || selectedSectorNumber || autopilotHalt.path[autopilotHalt.path.length - 1],
      redSectorHalt: autopilotHalt.kind === 'red-sector',
    });
    setIsAutopilotHaltedModalOpen(true);
    setCenterRequestedOn(autopilotHalt.currentSectorNumber);
    clearAutopilotHalt();
  }, [autopilotHalt, clearAutopilotHalt, selectedSectorNumber]);

  // Load data on mount
  useEffect(() => {
    loadMapData();
  }, [loadMapData]);

  useEffect(() => {
    if (hasLoaded && loadedGalaxyId === activeGalaxyId
      && pendingNamedStarFocus?.galaxyId === activeGalaxyId) {
      setCenterOnNamedStar(pendingNamedStarFocus);
    } else if (hasLoaded && loadedGalaxyId === activeGalaxyId
      && pendingNamedStarFocus && pendingNamedStarFocus.galaxyId !== activeGalaxyId) {
      clearNamedStarFocus();
    }
  }, [hasLoaded, loadedGalaxyId, activeGalaxyId, pendingNamedStarFocus, clearNamedStarFocus]);

  useEffect(() => {
    if (mapMode === 'OuterRim' && player?.currentOuterRimSectorNumber) {
      setCenterRequestedOn(player.currentOuterRimSectorNumber);
    } else if (mapMode === 'Core' && player?.currentSectorNumber && !hasCenteredOnLoad) {
      setCenterRequestedOn(player.currentSectorNumber);
      setHasCenteredOnLoad(true);
    }
  }, [mapMode, player?.currentSectorNumber, player?.currentOuterRimSectorNumber, hasCenteredOnLoad]);

  // Memoize layout creation so we don't rebuild 100k nodes on every React render
    const layout = useMemo(() => {
    if (!player) return null;
    
    if (mapMode === 'OuterRim') {
      if (!outerRimMap || outerRimMapRegionId !== player.currentOuterRimRegionID) return null;
      return buildOuterRimLayout(
        outerRimMap,
        player.currentOuterRimSectorNumber || 1,
        selectedSectorNumber
      );
    }

    return buildStarmapLayout(
      visitedSectors,
      player.currentSectorNumber,
      selectedSectorNumber,
      mapNotes,
      knownObjectives,
      namedStars,
      routePath,
      gateways
    );
  }, [visitedSectors, player, selectedSectorNumber, mapNotes, knownObjectives, namedStars, routePath, gateways, mapMode, outerRimMap, outerRimMapRegionId]);

  useEffect(() => {
    if (mapMode === 'OuterRim' && player?.currentOuterRimRegionID
      && outerRimMapRegionId !== player.currentOuterRimRegionID) {
      loadOuterRimMap(player.galaxyID, player.currentOuterRimRegionID);
    }
  }, [mapMode, player?.currentOuterRimRegionID, player?.galaxyID, outerRimMapRegionId, loadOuterRimMap]);

  useEffect(() => {
    selectSector(null);
    clearRoute();
    setOuterRimTravelError('');
  }, [mapMode, player?.currentOuterRimRegionID, selectSector, clearRoute]);

  const handleCenterOnShip = () => {
    if (player) {
      setCenterRequestedOn(mapMode === 'OuterRim' ? player.currentOuterRimSectorNumber ?? null : player.currentSectorNumber);
    }
  };

  const handleCenterComplete = () => {
    setCenterRequestedOn(null);
  };

  const handleSectorSelect = async (sectorNumber: number | null) => {
    if (mapMode === 'OuterRim') {
      selectSector(sectorNumber);
      return;
    }
    if (sectorNumber && sectorNumber === selectedSectorNumber && sectorNumber !== player?.currentSectorNumber) {
      // Second click on the same sector acts as "Plot Route Here"
      await useMapStore.getState().plotRoute(sectorNumber);
      handlePlotRouteComplete();
    } else {
      selectSector(sectorNumber);
    }
  };

  const handlePlotRouteComplete = () => {
    const state = useMapStore.getState();
    if (state.routePath.length === 1) {
      // Exactly 1 hop away, move directly!
      void moveShip(state.routePath[0]).then((success) => {
        if (success) {
          onWarpComplete?.();
        } else {
          const finalSector = usePlayerStore.getState().player?.currentSectorNumber;
          if (finalSector && !useMovementStore.getState().pendingDepartureWarp) {
            setCenterRequestedOn(finalSector);
          }
        }
        if (!useMovementStore.getState().pendingDepartureWarp && !useMovementStore.getState().dangerSectorPrompt) {
          state.clearRoute();
        }
      });
    } else if (state.routePath.length > 1) {
      setIsMoveConfirmOpen(true);
    }
  };

  const handleRouteToSector = async (sectorNumber: number) => {
    if (!player) return;

    if (mapMode === 'OuterRim') {
      const regionId = player.currentOuterRimRegionID;
      if (sectorNumber === player.currentOuterRimSectorNumber || !regionId) return;
      setIsOuterRimTraveling(true);
      setOuterRimTravelError('');
      try {
        const sessionGuid = useSessionStore.getState().sessionGuid;
        await sectorumApi.outerRim.moveToSector(player.galaxyID, sectorNumber, sessionGuid);
        await usePlayerStore.getState().load(player.galaxyID);
        await useMapStore.getState().loadOuterRimMap(player.galaxyID, regionId);
        setCenterRequestedOn(sectorNumber);
      } catch (error) {
        setOuterRimTravelError(error instanceof Error ? error.message : 'Outer Rim warp failed.');
      } finally {
        setIsOuterRimTraveling(false);
      }
      return;
    }

    if (sectorNumber === player.currentSectorNumber) return;

    selectSector(sectorNumber);
    await useMapStore.getState().plotRoute(sectorNumber);
    handlePlotRouteComplete();
  };

  const handleNamedStarSelect = (star: StarmapNamedStar) => {
    if (star.isNamed) {
      setInspectedStar(star);
      return;
    }
    if (!namingModeActive) return;
    if (creditsAvailable <= 0) {
      setNamingModeActive(false);
      return;
    }
    setCustomStarName('');
    setStarNameError('');
    setSelectedStar(star);
  };

  const closeNameStarModal = () => {
    if (namingRequestPending) return;
    setSelectedStar(null);
    setStarNameError('');
  };

  const submitStarName = async () => {
    const trimmedName = customStarName.trim();
    if (!player || !selectedStar || trimmedName.length < 3 || trimmedName.length > 32) {
      setStarNameError('Enter a name between 3 and 32 characters.');
      return;
    }

    setStarNameError('');
    const succeeded = await useStarNamingStore.getState().nameAStar(
      player.galaxyID,
      selectedStar.decorativeStarId,
      trimmedName,
    );
    if (!succeeded) {
      setStarNameError(useStarNamingStore.getState().error || 'The star could not be named.');
      return;
    }

    setSelectedStar(null);
    await useMapStore.getState().loadMapData();
  };

  const handleSectorRightClick = (sectorNumber: number, x: number, y: number) => {
    setContextMenu({ sectorNumber, x, y });
    setContextMenuPosition({ left: x + 5, top: y + 5 });
  };

  useLayoutEffect(() => {
    if (!contextMenu || !contextMenuRef.current) return;

    const menu = contextMenuRef.current;
    const map = menu.closest('.starmap-container');
    if (!map) return;

    const updatePosition = () => {
      const mapBounds = map.getBoundingClientRect();
      const menuBounds = menu.getBoundingClientRect();
      const position = getContextMenuPosition(
        { x: contextMenu.x, y: contextMenu.y },
        { width: menuBounds.width, height: menuBounds.height },
        { width: mapBounds.width, height: mapBounds.height },
      );
      setContextMenuPosition(position);
    };

    updatePosition();
    window.addEventListener('resize', updatePosition);
    return () => window.removeEventListener('resize', updatePosition);
  }, [contextMenu]);

  const startAutopilot = async (apMode: string, allowRedSectors: boolean) => {
    if (!selectedSectorNumber) return;

    let path = useMapStore.getState().routePath;
    if (useMapStore.getState().routeAllowRedSectors !== allowRedSectors) {
      path = await useMapStore.getState().plotRoute(selectedSectorNumber, allowRedSectors);
    }
    if (path.length > 0) {
      executeAutopilot(apMode, path, allowRedSectors, selectedSectorNumber);
    }
  };

  const executeAutopilot = (
    apMode: string,
    pathOverride?: number[],
    allowRedSectors = routeAllowRedSectors,
    requestedDestinationSector = selectedSectorNumber || 0,
  ) => {
    const path = pathOverride || routePath;
    if (!requestedDestinationSector || path.length === 0) return;
    const nextHop = path[0];
    const routeStr = path.join('_');
    const finalDestination = requestedDestinationSector;

    const movementPromise = moveShip(nextHop, false, true, routeStr, apMode, false, false, false, allowRedSectors, requestedDestinationSector);
    if (useMovementStore.getState().pendingDepartureWarp) {
      autopilotPendingDepartureRef.current = true;
    }

    void movementPromise.then((success) => {
      if (useMovementStore.getState().pendingDepartureWarp) {
        // Ship was docked/landed — PendingDepartureModal will handle the disembark + warp
        return;
      }
      const finalSector = usePlayerStore.getState().player?.currentSectorNumber;
      const movementState = useMovementStore.getState();

      if (movementState.entryPrompt) {
        setHaltedAutopilotContext({
          path,
          apMode,
          sectorNumber: movementState.entryPrompt.toSector,
          reasonText: 'Autopilot paused for a sector-entry hazard decision.',
          allowRedSectors,
          requestedDestinationSector,
        });
        return;
      }

      if (!success) {
        const halt = movementState.autopilotHalt;
        if (halt?.kind === 'red-sector') {
          setHaltedAutopilotContext({
            path,
            apMode,
            sectorNumber: halt.threatSectorNumber,
            reasonText: halt.reasonText,
            allowRedSectors,
            requestedDestinationSector,
            redSectorHalt: true,
          });
          setIsAutopilotHaltedModalOpen(true);
          setCenterRequestedOn(halt.currentSectorNumber);
          return;
        }

        if (finalSector && !useMovementStore.getState().pendingDepartureWarp && !useMovementStore.getState().dangerSectorPrompt) {
          setCenterRequestedOn(finalSector);
          clearRoute();
        }
        return;
      }

      if (success && finalSector && finalSector !== finalDestination) {
        const halt = movementState.autopilotHalt;

        // Express autopilot only halts when the backend reports an actual
        // immediate hazard. It should not reinterpret a partial response as
        // a ship/port/planet stop.
        if (apMode === 'express' && !halt) {
          const currentIdx = path.indexOf(finalSector);
          const remainingPath = currentIdx >= 0 ? path.slice(currentIdx + 1) : path;
          if (remainingPath.length > 0) {
            useMapStore.setState({ routePath: remainingPath });
            executeAutopilot(apMode, remainingPath, allowRedSectors, requestedDestinationSector);
            return;
          }
        }

        const sector = useSectorStore.getState().sector;
        const standardReasons = [
          sector?.hasPort ? 'Port detected' : '',
          sector && sector.planets.length > 0 ? 'Planet detected' : '',
          sector && sector.ships.some((otherShip) => otherShip.shipID !== usePlayerStore.getState().player?.currentShipID)
            ? 'Ship detected'
            : '',
        ].filter(Boolean);

        setHaltedAutopilotContext({
          path,
          apMode,
          sectorNumber: halt?.threatSectorNumber || finalSector,
          reasonText: halt?.reasonText || (
            standardReasons.length > 0
              ? `Autopilot stopped: ${standardReasons.join(', ')}.`
              : `Autopilot paused at Sector #${finalSector}.`
          ),
          allowRedSectors,
          requestedDestinationSector,
        });
        clearAutopilotHalt();
        setIsAutopilotHaltedModalOpen(true);
        setCenterRequestedOn(finalSector);
      } else {
        if (success) {
          onWarpComplete?.();
        } else if (finalSector && !useMovementStore.getState().pendingDepartureWarp && !useMovementStore.getState().dangerSectorPrompt) {
          setCenterRequestedOn(finalSector);
        }

        if (!useMovementStore.getState().pendingDepartureWarp && !useMovementStore.getState().dangerSectorPrompt) {
          clearRoute();
        }
      }
    });
    setIsAutopilotModalOpen(false);
  };

  const handleAutopilotContinue = (throughDanger = false) => {
    setIsAutopilotHaltedModalOpen(false);
    if (!haltedAutopilotContext || !player) {
      clearRoute();
      return;
    }
    const currentIdx = haltedAutopilotContext.path.indexOf(player.currentSectorNumber);
    let remainingPath = haltedAutopilotContext.path;
    if (currentIdx !== -1) {
      remainingPath = haltedAutopilotContext.path.slice(currentIdx + 1);
    }
    
    if (remainingPath.length > 0) {
      useMapStore.setState({ routePath: remainingPath });
      executeAutopilot(
        haltedAutopilotContext.apMode,
        remainingPath,
        throughDanger || haltedAutopilotContext.allowRedSectors,
        haltedAutopilotContext.requestedDestinationSector,
      );
    } else {
      clearRoute();
      onWarpComplete?.();
    }
  };


  if (!player || !layout) {
    return <div className="starmap-loading">INITIALIZING STARMAP...</div>;
  }

  return (
    <SectorumPanel className="starmap-container" corners blur={false} data-tour-target="starmap-container">
      {isLoading && <div className="starmap-overlay-loading">UPDATING NAV DATA...</div>}
      {error && <div className="starmap-overlay-error">{error}</div>}
      <div className="starmap-title" aria-hidden="true">
        {galaxyName ? `${galaxyName.toUpperCase()} STAR MAP` : 'STAR MAP'}
      </div>
      {namingModeActive && (
        <div className="starmap-naming-mode-banner" role="status">
          STAR NAMING MODE · Click an eligible star to name it · {creditsAvailable} credit{creditsAvailable === 1 ? '' : 's'} available
        </div>
      )}

      <StarmapCanvas
        layout={layout}
        showStars={showStars}
        namingModeActive={namingModeActive}
        onNamedStarSelect={handleNamedStarSelect}
        centerOnNamedStar={centerOnNamedStar}
        onNamedStarCenterComplete={() => {
          setCenterOnNamedStar(null);
          clearNamedStarFocus();
        }}
        onSectorSelect={handleSectorSelect}
        onMapBackgroundClick={() => selectSector(null)}
        onSectorRightClick={handleSectorRightClick}
        centerRequestedOn={centerRequestedOn}
        onCenterComplete={handleCenterComplete}
        zoomRequest={zoomRequest}
      />

      {contextMenu && (
        <>
          <div 
            style={{ position: 'fixed', top: 0, left: 0, right: 0, bottom: 0, zIndex: 100 }} 
            onClick={() => setContextMenu(null)}
            onContextMenu={(e) => { e.preventDefault(); }}
          />
          <div 
            ref={contextMenuRef}
            style={{ 
              position: 'absolute', 
              top: contextMenuPosition?.top ?? contextMenu.y + 5,
              left: contextMenuPosition?.left ?? contextMenu.x + 5,
              zIndex: 101,
              background: 'var(--sectorum-surface)',
              border: '1px solid var(--sectorum-border-bright)',
              borderRadius: '4px',
              padding: '4px 0',
              minWidth: '150px',
              boxShadow: '0 4px 12px rgba(0,0,0,0.5)'
            }}
            onContextMenu={(e) => e.preventDefault()}
          >
            <div style={{ padding: '4px 12px', fontSize: '0.75rem', color: 'var(--sectorum-text-muted)', borderBottom: '1px solid var(--sectorum-border)', marginBottom: '4px' }}>
              SECTOR #{contextMenu.sectorNumber}
            </div>
            {mapMode === 'Core' && <button
              className="sectorum-dropdown-item"
              style={{ width: '100%', textAlign: 'left', padding: '8px 12px', background: 'transparent', border: 'none', color: 'var(--sectorum-text-bright)', cursor: 'pointer', fontSize: '0.85rem' }}
              onClick={async () => {
                const target = contextMenu.sectorNumber;
                selectSector(target);
                setContextMenu(null);
                await useMapStore.getState().plotRoute(target);
                handlePlotRouteComplete();
              }}
              onMouseUp={async (e) => {
                if (e.button !== 2) return;
                const target = contextMenu.sectorNumber;
                selectSector(target);
                setContextMenu(null);
                await useMapStore.getState().plotRoute(target);
                handlePlotRouteComplete();
              }}
            >
              Plot Route Here
            </button>}
            <button 
              className="sectorum-dropdown-item"
              style={{ width: '100%', textAlign: 'left', padding: '8px 12px', background: 'transparent', border: 'none', color: 'var(--sectorum-text-bright)', cursor: 'pointer', fontSize: '0.85rem' }}
              onClick={() => {
                selectSector(contextMenu.sectorNumber);
                setContextMenu(null);
              }}
              onMouseUp={(e) => {
                if (e.button !== 2) return;
                selectSector(contextMenu.sectorNumber);
                setContextMenu(null);
              }}
            >
              View Details & Notes
            </button>
            <button 
              className="sectorum-dropdown-item"
              style={{ width: '100%', textAlign: 'left', padding: '8px 12px', background: 'transparent', border: 'none', color: 'var(--sectorum-text-bright)', cursor: 'pointer', fontSize: '0.85rem' }}
              onClick={() => {
                setCenterRequestedOn(contextMenu.sectorNumber);
                setContextMenu(null);
              }}
              onMouseUp={(e) => {
                if (e.button !== 2) return;
                setCenterRequestedOn(contextMenu.sectorNumber);
                setContextMenu(null);
              }}
            >
              Center Map
            </button>
          </div>
        </>
      )}

      <StarmapControls
        mode={mapMode}
        onCenterOnShip={handleCenterOnShip}
        onOpenEnterSector={() => setIsEnterSectorOpen(true)}
        onOpenSearchNote={() => setIsNotesOpen(true)}
        onPlotRouteClick={handlePlotRouteComplete}
        onRouteToSector={handleRouteToSector}
        onZoomIn={() => setZoomRequest({ id: Date.now(), delta: 0.2 })}
        onZoomOut={() => setZoomRequest({ id: Date.now(), delta: -0.2 })}
        showStars={showStars}
        onToggleStars={() => {
          setShowStars(!showStars);
          if (showStars) setNamingModeActive(false);
        }}
        namingModeActive={namingModeActive}
        onExitNamingMode={() => setNamingModeActive(false)}
        isTraveling={isOuterRimTraveling}
      />
      
      {selectedSectorNumber && (
        <SectorInspector
          sectorNumber={selectedSectorNumber}
          onClose={() => selectSector(null)}
          onTravel={() => handleRouteToSector(selectedSectorNumber)}
          travelDisabled={isLoading || isMoving || isOuterRimTraveling}
          isOuterRim={mapMode === 'OuterRim'}
          outerRimSectorData={mapMode === 'OuterRim'
            ? outerRimMap?.sectors.find((sector) => sector.LocalSectorNumber === selectedSectorNumber)
            : undefined}
        />
      )}

      <SectorumButton
        className="starmap-legend-button"
        variant="ghost"
        size="sm"
        style={{ position: 'absolute', bottom: '1rem', right: '1rem', zIndex: 10, fontSize: '0.75rem' }}
        onClick={() => setIsLegendOpen(true)}
        data-tour-target="starmap-legend"
      >
        LEGEND
      </SectorumButton>

      <OuterRimHUD />
      {outerRimTravelError && <div className="starmap-overlay-error" role="alert">{outerRimTravelError}</div>}

      <StarmapEnterSectorModal 
        isOpen={isEnterSectorOpen} 
        onClose={() => setIsEnterSectorOpen(false)} 
        onCenter={setCenterRequestedOn} 
        onPlotRouteClick={handlePlotRouteComplete}
      />

      <StarmapNotesModal 
        isOpen={isNotesOpen} 
        onClose={() => setIsNotesOpen(false)} 
        onCenter={setCenterRequestedOn} 
      />

      <StarmapLegendModal 
        isOpen={isLegendOpen} 
        onClose={() => setIsLegendOpen(false)} 
      />

      <SectorumModal
        isOpen={Boolean(selectedStar)}
        onClose={closeNameStarModal}
        title="Name This Star"
        eyebrow="GALAXY COSMETIC"
      >
        {selectedStar && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem' }}>
            <p style={{ margin: 0, color: 'var(--sectorum-text-secondary)' }}>
              {selectedStar.id ? `Star ${selectedStar.id}` : 'Decorative star'} in {galaxyName ?? 'this galaxy'} · Grid ({selectedStar.col}, {selectedStar.row})
            </p>
            <label style={{ display: 'flex', flexDirection: 'column', gap: '0.4rem' }}>
              <span>Star name (3–32 characters)</span>
              <input
                autoFocus
                className="sectorum-input"
                value={customStarName}
                maxLength={32}
                onChange={(event) => setCustomStarName(event.target.value)}
                placeholder="The Beacon of Hope"
                aria-invalid={Boolean(starNameError)}
              />
              <span style={{ color: 'var(--sectorum-text-muted)', fontSize: '0.75rem', textAlign: 'right' }}>
                {customStarName.length}/32
              </span>
            </label>
            {starNameError && <p role="alert" style={{ margin: 0, color: 'var(--sectorum-danger)' }}>{starNameError}</p>}
            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '0.5rem' }}>
              <SectorumButton variant="ghost" onClick={closeNameStarModal} disabled={namingRequestPending}>Cancel</SectorumButton>
              <SectorumButton
                variant="primary"
                onClick={() => void submitStarName()}
                disabled={namingRequestPending || customStarName.trim().length < 3}
              >
                {namingRequestPending ? 'Naming…' : 'Name Star · 1 Credit'}
              </SectorumButton>
            </div>
          </div>
        )}
      </SectorumModal>

      <SectorumModal
        isOpen={Boolean(inspectedStar)}
        onClose={() => setInspectedStar(null)}
        title="Celestial Monument"
        eyebrow="DECORATIVE LANDMARK"
      >
        {inspectedStar && (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '0.6rem' }}>
            <strong className="font-display" style={{ color: '#ffd86a', fontSize: '1.2rem' }}>{inspectedStar.name}</strong>
            <span>Named by {inspectedStar.originalName || 'a commander'}</span>
            <span>Coordinates: ({inspectedStar.col}, {inspectedStar.row})</span>
            <span style={{ color: 'var(--sectorum-text-muted)' }}>Decorative landmark · Social keepsake</span>
          </div>
        )}
      </SectorumModal>

      <StarmapMoveConfirmModal
        isOpen={isMoveConfirmOpen}
        onClose={() => {
          setIsMoveConfirmOpen(false);
          clearRoute();
        }}
        onSelectWormdrive={() => {
          setIsMoveConfirmOpen(false);
          if (selectedSectorNumber) {
            const routeStr = routePath.length > 0 ? routePath.join('_') : 'NONE';
            void moveShip(selectedSectorNumber, true, false, routeStr).then((success) => {
              if (success) {
                onWarpComplete?.();
              } else {
                const finalSector = usePlayerStore.getState().player?.currentSectorNumber;
                if (finalSector && !useMovementStore.getState().pendingDepartureWarp && !useMovementStore.getState().dangerSectorPrompt) {
                  setCenterRequestedOn(finalSector);
                }
              }
              if (!useMovementStore.getState().pendingDepartureWarp && !useMovementStore.getState().dangerSectorPrompt) {
                clearRoute();
              }
            });
          }
        }}
        onSelectAutopilot={() => {
          setIsMoveConfirmOpen(false);
          setIsAutopilotModalOpen(true);
        }}
      />

      <StarmapAutopilotModal
        isOpen={isAutopilotModalOpen}
        onClose={() => {
          setIsAutopilotModalOpen(false);
          clearRoute();
        }}
        onSelectExpress={(allowRedSectors) => startAutopilot('express', allowRedSectors)}
        onSelectStandard={(allowRedSectors) => startAutopilot('standard', allowRedSectors)}
      />

      <StarmapAutopilotHaltedModal
        isOpen={isAutopilotHaltedModalOpen}
        onClose={() => {
          setIsAutopilotHaltedModalOpen(false);
          setHaltedAutopilotContext(null);
          setPendingAutopilotAfterBattle(null);
          clearAutopilotHalt();
          clearRoute();
        }}
        onStop={() => {
          setIsAutopilotHaltedModalOpen(false);
          setHaltedAutopilotContext(null);
          setPendingAutopilotAfterBattle(null);
          clearAutopilotHalt();
          clearRoute();
          if (onWarpComplete) onWarpComplete();
        }}
        onContinue={handleAutopilotContinue}
        onContinueThroughDanger={() => handleAutopilotContinue(true)}
        sectorNumber={haltedAutopilotContext?.sectorNumber || player.currentSectorNumber}
        reasonText={haltedAutopilotContext?.reasonText}
        isRedSectorHalt={haltedAutopilotContext?.redSectorHalt}
      />
    </SectorumPanel>
  );
}
