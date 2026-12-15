import { useState } from 'react';
import { usePlayerStore, useSectorStore } from '../../state/stores';
import { currentShipFor, hasInventory, isShipDocked, isShipLanded } from '../../models';
import { canShipClassHaveItem, getInventoryCount } from './sectorActionHelpers';
import { useDeploymentStore } from '../../stores/useDeploymentStore';
import { useMapStore } from '../../state/mapStore';
import { useMovementStore } from '../../state/movementStore';
import { useNoticeStore } from '../../state/noticeStore';
import { SectorumButton } from '../../components/ui/SectorumButton';

// Modals
import { SpectrographicScannerModal } from './SpectrographicScannerModal';
import { MineDisruptorModal } from './MineDisruptorModal';
import { PhotonMissileModal } from './PhotonMissileModal';
import { BloomMissileConfirmation } from './BloomMissileConfirmation';
import { PortReportModal } from './PortReportModal';
import { CelestialEyestoneModal } from './CelestialEyestoneModal';
import { BuildPortModal } from './BuildPortModal';
import { AttackPortModal } from './AttackPortModal';
import { SubspaceProbeModal } from './SubspaceProbeModal';
import { DeployBeaconModal } from './DeployBeaconModal';
import { DeployFightersModal } from './DeployFightersModal';
import { DeployMinesModal } from './DeployMinesModal';
import { JettisonCargoModal } from './JettisonCargoModal';
import { BuyPortConfirmation } from './BuyPortConfirmation';
import { UpgradePortModal } from './UpgradePortModal';
import { UpgradeSecurityDefenseModal } from './UpgradeSecurityDefenseModal';
import { ActivateCloakModal } from './ActivateCloakModal';

export function SectorActionsGrid() {
  const player = usePlayerStore(state => state.player);
  const shipClasses = usePlayerStore(state => state.shipClasses);
  const sector = useSectorStore(state => state.sector);
  
  const scanStatus = useSectorStore(state => state.scanStatus);
  const runGravityScan = useSectorStore(state => state.runGravityScan);
  
  const isDeploying = useDeploymentStore(state => state.working);

  const [isSpectrographicModalOpen, setIsSpectrographicModalOpen] = useState(false);
  const [isMineDisruptorModalOpen, setIsMineDisruptorModalOpen] = useState(false);
  const [isPhotonMissileModalOpen, setIsPhotonMissileModalOpen] = useState(false);
  const [isBloomMissileModalOpen, setIsBloomMissileModalOpen] = useState(false);
  const [isPortReportModalOpen, setIsPortReportModalOpen] = useState(false);
  const [isCelestialEyestoneModalOpen, setIsCelestialEyestoneModalOpen] = useState(false);
  const [isBuildPortModalOpen, setIsBuildPortModalOpen] = useState(false);
  const [isAttackPortModalOpen, setIsAttackPortModalOpen] = useState(false);
  const [isSubspaceProbeModalOpen, setIsSubspaceProbeModalOpen] = useState(false);

  const [isDeployBeaconModalOpen, setIsDeployBeaconModalOpen] = useState(false);
  const [isDeployFightersModalOpen, setIsDeployFightersModalOpen] = useState(false);
  const [isDeployMinesModalOpen, setIsDeployMinesModalOpen] = useState(false);
  const [mineType, setMineType] = useState<'itemSentryMine' | 'itemTrackingMine'>('itemSentryMine');
  const [isJettisonCargoModalOpen, setIsJettisonCargoModalOpen] = useState(false);

  // Port Ownership Modals
  const [isBuyPortModalOpen, setIsBuyPortModalOpen] = useState(false);
  const [isUpgradePortModalOpen, setIsUpgradePortModalOpen] = useState(false);
  const [isUpgradeSecurityModalOpen, setIsUpgradeSecurityModalOpen] = useState(false);
  const [isUpgradeDefenseModalOpen, setIsUpgradeDefenseModalOpen] = useState(false);

  const [isActivateCloakModalOpen, setIsActivateCloakModalOpen] = useState(false);

  if (!player || !sector) return null;

  const ship = currentShipFor(player);
  if (!ship) return null;

  const shipClass = shipClasses[ship.shipClassKey?.toLowerCase()];
  
  const isDocked = isShipDocked(ship);
  const isLanded = isShipLanded(ship);
  const isAtPortOrPlanet = isDocked || isLanded;
  const port = sector.port;
  const isDockedAtSectorPort = Boolean(port && ship.currentPortID === port.portID);
  const isStandardPort = port?.portType === 1;
  const isPortReady = Boolean(port && (port.portBuildDaysRemaining ?? 0) === 0);

  const canGravityScan = hasInventory(ship, 'itemGravityScanner') || hasInventory(ship, 'itemSpectrographicScanner');
  const hasAnySubspaceProbe = hasInventory(ship, 'itemSubspaceProbeMini') ||
                              hasInventory(ship, 'itemSubspaceProbeCarbon') ||
                              hasInventory(ship, 'itemSubspaceProbeNitro') ||
                              hasInventory(ship, 'itemSubspaceProbeBlade');

  const hasBeacon = getInventoryCount(ship, 'itemMarkerBeacon') > 0;
  const sentryMinesCount = getInventoryCount(ship, 'itemSentryMine');
  const trackingMinesCount = getInventoryCount(ship, 'itemTrackingMine');
  const fightersCount = ship.fighters;

  const handleOpenMines = (type: 'itemSentryMine' | 'itemTrackingMine') => {
    setMineType(type);
    setIsDeployMinesModalOpen(true);
  };

  return (
    <>
      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(160px, 1fr))', gap: '8px' }}>

        {/* 1. Deploy Marker Beacon */}
        <SectorumButton size="sm" 
          onClick={() => setIsDeployBeaconModalOpen(true)} 
          disabled={isDeploying || !hasBeacon}
          title={!hasBeacon ? "Requires Marker Beacon" : undefined}
        >
          DEPLOY BEACON
        </SectorumButton>

        {/* 2. Deploy Sentry Mines */}
        {shipClass && shipClass.maxMines > 0 && (
          <SectorumButton size="sm" 
            onClick={() => handleOpenMines('itemSentryMine')} 
            disabled={isDeploying || sentryMinesCount === 0}
            title={sentryMinesCount === 0 ? "Requires Sentry Mines" : undefined}
          >
            DEPLOY SENTRY MINES
          </SectorumButton>
        )}

        {/* 3. Deploy Tracking Mines */}
        {shipClass && shipClass.maxMines > 0 && (
          <SectorumButton size="sm" 
            onClick={() => handleOpenMines('itemTrackingMine')} 
            disabled={isDeploying || trackingMinesCount === 0}
            title={trackingMinesCount === 0 ? "Requires Tracking Mines" : undefined}
          >
            DEPLOY TRACKING MINES
          </SectorumButton>
        )}

        {/* 4. Deploy Fighters */}
        <SectorumButton size="sm" 
          onClick={() => setIsDeployFightersModalOpen(true)} 
          disabled={isDeploying || fightersCount === 0}
          title={fightersCount === 0 ? "Requires Fighters" : undefined}
        >
          DEPLOY FIGHTERS
        </SectorumButton>

        {/* 5. Gravity Scanner */}
        {(canShipClassHaveItem(shipClass, 'itemGravityScanner') || canGravityScan) && (
          <SectorumButton size="sm" 
            variant="primary"
            onClick={() => void runGravityScan()} 
            disabled={!canGravityScan || scanStatus === 'loading'}
            title="Authoritative gravimetric sector density & anomaly analysis"
          >
            {scanStatus === 'loading' ? 'SCANNING...' : 'GRAVITY SCAN'}
          </SectorumButton>
        )}

        {/* 6. Spectrographic Scanner */}
        {canShipClassHaveItem(shipClass, 'itemSpectrographicScanner') && (
          <SectorumButton size="sm" 
            onClick={() => setIsSpectrographicModalOpen(true)}
            disabled={!hasInventory(ship, 'itemSpectrographicScanner')}
            title={!hasInventory(ship, 'itemSpectrographicScanner') ? "Requires Spectrographic Scanner" : undefined}
          >
            SPECTROGRAPHIC SCAN
          </SectorumButton>
        )}

        {/* 7. Mine Disruptors */}
        <SectorumButton size="sm" 
          onClick={() => setIsMineDisruptorModalOpen(true)}
          disabled={!hasInventory(ship, 'itemMineDisruptor')}
          title={!hasInventory(ship, 'itemMineDisruptor') ? "Requires Mine Disruptors" : undefined}
        >
          MINE DISRUPTOR
        </SectorumButton>

        {/* 8. Photon Missiles */}
        {canShipClassHaveItem(shipClass, 'itemPhotonMissile') && (
          <SectorumButton size="sm" 
            onClick={() => setIsPhotonMissileModalOpen(true)}
            disabled={!hasInventory(ship, 'itemPhotonMissile')}
            title={!hasInventory(ship, 'itemPhotonMissile') ? "Requires Photon Missiles" : undefined}
          >
            PHOTON MISSILES
          </SectorumButton>
        )}

        {/* 9. Bloom Missile */}
        <SectorumButton size="sm" 
          onClick={() => setIsBloomMissileModalOpen(true)}
          disabled={!hasInventory(ship, 'itemBloomMissile')}
          title={!hasInventory(ship, 'itemBloomMissile') ? "Requires Bloom Missile" : undefined}
        >
          BLOOM MISSILE
        </SectorumButton>

        {/* 10. Subspace Probe */}
        <SectorumButton size="sm" 
          onClick={() => setIsSubspaceProbeModalOpen(true)}
          disabled={!hasAnySubspaceProbe}
          title={!hasAnySubspaceProbe ? "Requires Subspace Probe" : undefined}
        >
          SUBSPACE PROBE
        </SectorumButton>

        {/* 11. Build Port */}
        {!sector.hasPort && (
          <SectorumButton size="sm" onClick={() => setIsBuildPortModalOpen(true)}>
            BUILD PORT
          </SectorumButton>
        )}

        {/* 12. Attack Port */}
        {sector.hasPort && sector.port?.portBuildDaysRemaining === 0 && (
          <SectorumButton size="sm" onClick={() => setIsAttackPortModalOpen(true)} variant="danger">
            ATTACK PORT
          </SectorumButton>
        )}

        {/* 13. Jettison Cargo */}
        {!isAtPortOrPlanet && (
          <SectorumButton size="sm" onClick={() => setIsJettisonCargoModalOpen(true)} disabled={isDeploying}>
            JETTISON CARGO
          </SectorumButton>
        )}

        {/* 14. Port Report */}
        <SectorumButton size="sm" onClick={() => setIsPortReportModalOpen(true)}>
          PORT REPORT
        </SectorumButton>

        {/* 15. Celestial Eyestone */}
        {hasInventory(ship, 'artifactCelestialEyestone') && (
          <SectorumButton size="sm" onClick={() => setIsCelestialEyestoneModalOpen(true)}>
            CELESTIAL EYESTONE
          </SectorumButton>
        )}

        {/* 16. Cloaking Device */}
        {hasInventory(ship, 'itemCloakingDevice') && !ship.beingTowedByShipID && (
          <SectorumButton size="sm" onClick={() => setIsActivateCloakModalOpen(true)}>
            USE CLOAK DEVICE
          </SectorumButton>
        )}

        {/* 17. Port Ownership Actions */}
        {sector.hasPort && isDockedAtSectorPort && isStandardPort && isPortReady && (
          <>
            <SectorumButton size="sm" onClick={() => setIsUpgradePortModalOpen(true)}>
              UPGRADE PORT CAPACITIES
            </SectorumButton>
            {port?.owningPlayerID === player.playerID && (
              <>
                <SectorumButton size="sm" onClick={() => setIsUpgradeSecurityModalOpen(true)}>
                  UPGRADE PORT SECURITY
                </SectorumButton>
                <SectorumButton size="sm" onClick={() => setIsUpgradeDefenseModalOpen(true)}>
                  UPGRADE PORT DEFENSE
                </SectorumButton>
              </>
            )}
          </>
        )}

        {sector.hasPort && isDockedAtSectorPort && isStandardPort && isPortReady
          && port?.owningPlayerID === 0 && !sector.safeZone && sector.territoryID !== 1 && (
          <SectorumButton size="sm" variant="primary" onClick={() => setIsBuyPortModalOpen(true)}>
            BUY PORT
          </SectorumButton>
        )}

        {/* 18. Next Unexplored */}
        <SectorumButton size="sm"
          variant="primary"
          onClick={() => {
            const target = useMapStore.getState().findNextUnexplored(sector.sectorNumber);
            if (target !== null) {
              useMovementStore.getState().moveShip(target);
            } else {
              useNoticeStore.getState().addNotice({
                type: 'info',
                title: 'FULLY EXPLORED',
                message: 'No reachable unexplored sectors found from your current position.',
              });
            }
          }}
        >
          NEXT UNEXPLORED
        </SectorumButton>

      </div>

      <SpectrographicScannerModal isOpen={isSpectrographicModalOpen} onClose={() => setIsSpectrographicModalOpen(false)} />
      <MineDisruptorModal isOpen={isMineDisruptorModalOpen} onClose={() => setIsMineDisruptorModalOpen(false)} />
      <PhotonMissileModal isOpen={isPhotonMissileModalOpen} onClose={() => setIsPhotonMissileModalOpen(false)} />
      <BloomMissileConfirmation isOpen={isBloomMissileModalOpen} onClose={() => setIsBloomMissileModalOpen(false)} />
      <PortReportModal isOpen={isPortReportModalOpen} onClose={() => setIsPortReportModalOpen(false)} />
      <CelestialEyestoneModal isOpen={isCelestialEyestoneModalOpen} onClose={() => setIsCelestialEyestoneModalOpen(false)} />
      <BuildPortModal isOpen={isBuildPortModalOpen} onClose={() => setIsBuildPortModalOpen(false)} />
      <AttackPortModal isOpen={isAttackPortModalOpen} onClose={() => setIsAttackPortModalOpen(false)} />
      <SubspaceProbeModal isOpen={isSubspaceProbeModalOpen} onClose={() => setIsSubspaceProbeModalOpen(false)} />

      <DeployBeaconModal isOpen={isDeployBeaconModalOpen} onClose={() => setIsDeployBeaconModalOpen(false)} />
      <DeployFightersModal isOpen={isDeployFightersModalOpen} onClose={() => setIsDeployFightersModalOpen(false)} />
      <DeployMinesModal isOpen={isDeployMinesModalOpen} onClose={() => setIsDeployMinesModalOpen(false)} mineType={mineType} />
      <JettisonCargoModal isOpen={isJettisonCargoModalOpen} onClose={() => setIsJettisonCargoModalOpen(false)} />

      <BuyPortConfirmation isOpen={isBuyPortModalOpen} onClose={() => setIsBuyPortModalOpen(false)} />
      <UpgradePortModal isOpen={isUpgradePortModalOpen} onClose={() => setIsUpgradePortModalOpen(false)} />
      <UpgradeSecurityDefenseModal isOpen={isUpgradeSecurityModalOpen} onClose={() => setIsUpgradeSecurityModalOpen(false)} type="security" />
      <UpgradeSecurityDefenseModal
        isOpen={isUpgradeDefenseModalOpen}
        onClose={() => setIsUpgradeDefenseModalOpen(false)}
        type="defense"
      />

      <ActivateCloakModal
        isOpen={isActivateCloakModalOpen}
        onClose={() => setIsActivateCloakModalOpen(false)}
      />
    </>
  );
}
