import React from 'react';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { SectorumLoadingState } from '../../ui/SectorumLoadingState';
import { usePlanetStore } from '../../../state/planetStore';
import { PlanetCommoditiesTransfer } from './PlanetCommoditiesTransfer';
import { usePlayerStore } from '../../../state/stores';
import { PlanetInventoryTransfer } from './PlanetInventoryTransfer';

export function PlanetOverviewTab() {
  const {
    landedPlanet,
    loadingLandedPlanet,
  } = usePlanetStore();

  const player = usePlayerStore(state => state.player);
  const ship = player?.ships[String(player.currentShipID)];
  const canManageInventory = Boolean(player && landedPlanet && (
    landedPlanet.owningPlayerID === player.playerID
    || (landedPlanet.owningCorporationID > 0 && landedPlanet.owningCorporationID === player.corporationID)
  ));

  if (loadingLandedPlanet) {
    return (
      <SectorumPanel className="sectorum-entity-section-panel" corners>
        <SectorumLoadingState message="READING PLANETARY CITADEL TELEMETRY…" size="md" />
      </SectorumPanel>
    );
  }

  if (!landedPlanet || !ship) return null;

  return (
    <div className="sectorum-planet-tab-content">
      <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginBottom: '1rem' }}>
        <SectorumSectionHeader
          eyebrow="LOGISTICS // SURFACE TRANSFER"
          title="Ship & Surface Cargo"
          dot
          dotColor="amber"
        />
        <div className="sectorum-planet-details-grid" style={{ padding: '1rem' }}>
          
          <PlanetCommoditiesTransfer ship={ship} planet={landedPlanet} />
          {canManageInventory && <PlanetInventoryTransfer ship={ship} planet={landedPlanet} />}
        </div>
      </SectorumPanel>
    </div>
  );
}
