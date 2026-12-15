import React from 'react';
import { hasInventory, type Ship, type ShipClass } from '../../models';
import { formatShipClass } from '../../utils/formatters';
import { SectorumBadge } from '../ui/SectorumBadge';
import { SectorumModal } from '../ui/SectorumModal';
import { SectorumTabs, TabItem } from '../ui/SectorumTabs';
import { SectorumButton as Button } from '../ui/SectorumButton';
import { useDeploymentStore } from '../../stores/useDeploymentStore';
import { sectorumApi } from '../../api/client';
import { usePlayerStore, useSectorStore } from '../../state/stores';

const SHIP_IMAGE_KEYS = new Set([
  'dreadnought',
  'escapepod',
  'executiveleviathan',
  'galacticfreighter',
  'galacticmarauder',
  'gravitron',
  'huntsman',
  'imperialcruiser',
  'imperialsovereign',
  'nebulasprinter',
  'novavanguard',
  'pioneercarrier',
  'pulseexplorer',
  'rocketcruiser',
  'ship',
  'ships',
  'starstrider',
  'terransentry',
  'titancargo',
  'wayfarer',
]);

export function shipImageUrl(shipClassKey: string): string {
  const normalizedKey = shipClassKey.toLowerCase().replace(/[^a-z0-9]/g, '');
  const imageKey = normalizedKey === 'trainingdrone'
    ? 'galacticmarauder'
    : SHIP_IMAGE_KEYS.has(normalizedKey)
      ? normalizedKey
      : 'ship';
  return `/assets/images/ships/${imageKey}.png`;
}

export interface ShipStatsModalProps {
  ship: Ship;
  shipClass: ShipClass | null;
  onClose: () => void;
}

interface StatDefinition {
  label: string;
  value: string;
}

interface CapabilityDefinition {
  label: string;
  available: boolean | null;
  inventoryKey?: string;
  alternateInventoryKey?: string;
}

function formatNumber(value: number | undefined): string {
  return (value ?? 0).toLocaleString();
}

function currentMax(current: number, maximum: number): string {
  return `${formatNumber(current)} / ${formatNumber(maximum)}`;
}

function StatGrid({ stats }: { stats: StatDefinition[] }) {
  return (
    <div className="sectorum-ship-stats-grid">
      {stats.map((stat) => (
        <div className="sectorum-ship-stat" key={stat.label}>
          <span>{stat.label}</span>
          <strong className="font-mono">{stat.value}</strong>
        </div>
      ))}
    </div>
  );
}

function CapabilityValue({ capability, ship }: { capability: CapabilityDefinition; ship: Ship }) {
  const equipped = capability.available === true && Boolean(
    capability.inventoryKey && (
      hasInventory(ship, capability.inventoryKey)
      || Boolean(capability.alternateInventoryKey && hasInventory(ship, capability.alternateInventoryKey))
    ),
  );

  return (
    <div className="sectorum-ship-capability-value">
      <SectorumBadge variant={capability.available === null ? 'muted' : capability.available ? 'success' : 'danger'} size="sm">
        {capability.available === null ? 'UNKNOWN' : capability.available ? 'YES' : 'NO'}
      </SectorumBadge>
      {equipped && <SectorumBadge variant="info" size="sm">EQUIPPED</SectorumBadge>}
    </div>
  );
}

function CapabilityGrid({ capabilities, ship }: { capabilities: CapabilityDefinition[]; ship: Ship }) {
  return (
    <div className="sectorum-ship-capability-grid">
      {capabilities.map((capability) => (
        <div className="sectorum-ship-capability" key={capability.label}>
          <span>{capability.label}</span>
          <CapabilityValue capability={capability} ship={ship} />
        </div>
      ))}
    </div>
  );
}

export function ShipStatsModal({ ship, shipClass, onClose }: ShipStatsModalProps) {
  const [activeTab, setActiveTab] = React.useState<'vessel' | 'deployments'>('vessel');
  const usedHolds = ship.fuelHolds + ship.organicsHolds + ship.equipmentHolds + ship.colonistHolds;
  const deploymentStore = useDeploymentStore();
  const api = sectorumApi;
  const player = usePlayerStore((state) => state.player);
  const sector = useSectorStore((state) => state.sector);
  const [fighterCount, setFighterCount] = React.useState(1);
  const [fighterMode, setFighterMode] = React.useState('defensive');
  const [ownership, setOwnership] = React.useState('personal');
  const [mineCount, setMineCount] = React.useState(1);
  const [beaconMessage, setBeaconMessage] = React.useState('');

  const handleDeployFighters = async () => {
    const count = Math.min(ship.fighters, Math.max(1, Math.floor(fighterCount)));
    if (count <= 0) return;
    await deploymentStore.deployFighters(api, count, ownership, fighterMode);
  };

  const handleDeployMine = async (type: 'itemTrackingMine' | 'itemSentryMine') => {
    const inventory = ship.inventory.find((item) => item.itemKey === type);
    const count = Math.min(inventory?.count ?? 0, Math.max(1, Math.floor(mineCount)));
    if (count > 0) {
      await deploymentStore.deployMines(api, type, count, ownership);
    }
  };

  const markerBeacon = ship.inventory.find((item) => item.itemKey === 'itemMarkerBeacon' && item.count > 0);
  const beaconAlreadyDeployed = (sector?.sectorItems ?? []).some((item) =>
    item.itemKey.toLowerCase().includes('markerbeacon') && item.itemCount > 0,
  );
  const recoverableItems = (sector?.sectorItems ?? []).filter((item) =>
    (item.itemKey === 'fighters' || item.itemKey === 'itemSentryMine' || item.itemKey === 'itemTrackingMine')
    && (item.owningPlayerName === player?.playerName
      || (Boolean(player?.corporationName) && item.owningCorporationName === player?.corporationName)),
  );

  const tabs: TabItem<'vessel' | 'deployments'>[] = [
    { id: 'vessel', label: 'VESSEL TELEMETRY' },
    { id: 'deployments', label: 'TACTICAL DEPLOYMENTS' }
  ];
  const className = shipClass?.name || formatShipClass(ship.shipClassKey) || 'Unknown Class';
  const classStats: StatDefinition[] = shipClass
    ? [
        { label: 'Initial Holds', value: formatNumber(shipClass.minHolds) },
        { label: 'Maximum Holds', value: formatNumber(shipClass.maxHolds) },
        { label: 'Max Fighters', value: formatNumber(shipClass.maxFighters) },
        { label: 'Max Shields', value: formatNumber(shipClass.maxShields) },
        { label: 'Max Fighters / Attack', value: formatNumber(shipClass.maxFightersPerAttack) },
        { label: 'Offensive Odds', value: `${shipClass.offensiveOdds}:1` },
        { label: 'Defensive Odds', value: `${shipClass.offensiveOdds}:1` },
        { label: 'Turns Per Warp', value: formatNumber(shipClass.turnsPerWarp) },
        { label: 'Transport Range', value: formatNumber(shipClass.maxTransporterRange) },
        { label: 'Mine Max', value: formatNumber(shipClass.maxMines) },
        { label: 'Beacon Max', value: formatNumber(shipClass.maxMarkerBeacons) },
        { label: 'Bloom Max', value: formatNumber(shipClass.maxBloomMissiles) },
        { label: 'Red Matter Max', value: formatNumber(shipClass.maxRedMatterDevices) },
      ]
    : [];
  const capabilities: CapabilityDefinition[] = [
    {
      label: 'Long Range Scan',
      available: shipClass?.longRangeScan ?? null,
      inventoryKey: 'itemGravityScanner',
      alternateInventoryKey: 'itemSpectrographicScanner',
    },
    { label: 'Planet Scanner', available: shipClass?.planetScanner ?? null, inventoryKey: 'itemPlanetScanner' },
    { label: 'Worm Drive', available: shipClass?.wormDrive ?? null, inventoryKey: 'itemWormDrive' },
    { label: 'Photon Missiles', available: shipClass?.photonMissiles ?? null, inventoryKey: 'itemPhotonMissile' },
    { label: 'Escape Pod Support', available: shipClass?.defaultEscapePod ?? null, inventoryKey: 'itemEscapePod' },
    { label: 'Stealth Capable', available: shipClass?.stealthCapable ?? null },
    { label: 'Can Tow', available: shipClass?.canTow ?? null },
  ];

  return (
    <SectorumModal
      isOpen
      onClose={onClose}
      eyebrow="VESSEL PROFILE // CLASS TELEMETRY"
      title={ship.shipName}
      maxWidth="980px"
    >
      <div className="sectorum-ship-modal-overview">
        <div className="sectorum-ship-art-frame">
          <img
            src={shipImageUrl(ship.shipClassKey)}
            alt={`${ship.shipName} — ${className}`}
            className="sectorum-ship-art"
          />
        </div>
        <div className="sectorum-ship-modal-identity">
          <span className="sectorum-eyebrow">COMMAND PROFILE</span>
          <h3>{className}</h3>
          <p>{formatShipClass(ship.shipClassKey)} · HULL #{ship.shipID}</p>
          <SectorumBadge variant={ship.disabled ? 'danger' : 'success'} size="sm" dot>
            {ship.disabled ? 'DISABLED' : 'OPERATIONAL'}
          </SectorumBadge>
        </div>
      </div>

      <div style={{ margin: '1rem 0' }}>
        <SectorumTabs tabs={tabs} activeTab={activeTab} onChange={setActiveTab} variant="pills" />
      </div>

      {activeTab === 'vessel' && (
        <div className="sectorum-ship-modal-columns">
          <section className="sectorum-ship-modal-section" aria-labelledby="ship-current-stats">
            <h3 id="ship-current-stats" className="sectorum-ship-modal-section-title">CURRENT VESSEL STATUS</h3>
            <StatGrid
              stats={[
                { label: 'Shields', value: currentMax(ship.shields, shipClass?.maxShields ?? ship.shields) },
                { label: 'Fighters', value: currentMax(ship.fighters, shipClass?.maxFighters ?? ship.fighters) },
                { label: 'Cargo Holds', value: currentMax(usedHolds, ship.totalHolds) },
                { label: 'Fuel Ore', value: formatNumber(ship.fuelHolds) },
                { label: 'Organics', value: formatNumber(ship.organicsHolds) },
                { label: 'Equipment', value: formatNumber(ship.equipmentHolds) },
                { label: 'Colonists', value: formatNumber(ship.colonistHolds) },
                { label: 'Credits', value: formatNumber(ship.credits) },
              ]}
            />
          </section>

          <section className="sectorum-ship-modal-section" aria-labelledby="ship-class-stats">
            <h3 id="ship-class-stats" className="sectorum-ship-modal-section-title">CLASS CAPABILITIES</h3>
            {shipClass ? (
              <StatGrid stats={classStats} />
            ) : (
              <p className="text-muted" style={{ padding: '2rem 0', textAlign: 'center' }}>
                Class telemetry unavailable.
              </p>
            )}
          </section>

          <section className="sectorum-ship-modal-section sectorum-ship-modal-section-full" aria-labelledby="ship-systems">
            <h3 id="ship-systems" className="sectorum-ship-modal-section-title">ONBOARD SYSTEMS</h3>
            <CapabilityGrid capabilities={capabilities} ship={ship} />
          </section>
        </div>
      )}

      {activeTab === 'deployments' && (() => {
        const isFedspace = sector?.territoryID === 1 || sector?.safeZone;
        const sentryCount = ship.inventory.find((item) => item.itemKey === 'itemSentryMine')?.count || 0;
        const trackingCount = ship.inventory.find((item) => item.itemKey === 'itemTrackingMine')?.count || 0;
        const beaconCount = markerBeacon?.count || 0;
        const working = deploymentStore.working;

        return (
          <div className="sectorum-deployments sectorum-deployments-compact">
            {isFedspace && (
              <div className="sectorum-fedspace-banner">
                ⛔ Deployments are unavailable in Federation space.
              </div>
            )}

            <div className="sectorum-deployment-controls">
              <label className="sectorum-form-label">
                Ownership
                <select className="sectorum-form-control" value={ownership} onChange={(event) => setOwnership(event.target.value)}>
                  <option value="personal">Personal</option>
                  {player?.corporationID ? <option value="corporate">Corporate</option> : null}
                </select>
              </label>
            </div>

            <div className="sectorum-stardock-card sectorum-deploy-card-compact">
              <div className="sectorum-deploy-row">
                <div className="sectorum-deploy-info">
                  <h5>Fighters</h5>
                  <span className="sectorum-deploy-count font-mono">{ship.fighters.toLocaleString()} on board</span>
                </div>
                <div className="sectorum-deploy-actions">
                  <input className="sectorum-form-control sectorum-deploy-input" type="number" min={1} max={ship.fighters} value={fighterCount} onChange={(event) => setFighterCount(Number(event.target.value) || 1)} />
                  <select className="sectorum-form-control sectorum-deploy-input sectorum-deploy-mode-input" value={fighterMode} onChange={(event) => setFighterMode(event.target.value)}>
                    <option value="defensive">Defensive</option>
                    <option value="offensive">Offensive</option>
                    <option value="toll">Toll</option>
                  </select>
                  <Button size="sm" onClick={handleDeployFighters} disabled={working || ship.fighters <= 0 || !!isFedspace} title={isFedspace ? 'Cannot deploy in Federation space' : ship.fighters <= 0 ? 'No fighters on board' : undefined}>
                    DEPLOY
                  </Button>
                </div>
              </div>
            </div>

            <div className="sectorum-stardock-card sectorum-deploy-card-compact">
              <div className="sectorum-deploy-row">
                <div className="sectorum-deploy-info">
                  <h5>Mines</h5>
                  <span className="sectorum-deploy-count font-mono">Sentry: {sentryCount.toLocaleString()} · Tracking: {trackingCount.toLocaleString()}</span>
                </div>
                <div className="sectorum-deploy-actions">
                  <input className="sectorum-form-control sectorum-deploy-input" type="number" min={1} value={mineCount} onChange={(event) => setMineCount(Number(event.target.value) || 1)} />
                  <Button size="sm" onClick={() => void handleDeployMine('itemSentryMine')} disabled={working || sentryCount <= 0 || !!isFedspace} title={isFedspace ? 'Cannot deploy in Federation space' : sentryCount <= 0 ? 'No sentry mines on board' : undefined}>
                    SENTRY
                  </Button>
                  <Button size="sm" onClick={() => void handleDeployMine('itemTrackingMine')} disabled={working || trackingCount <= 0 || !!isFedspace} title={isFedspace ? 'Cannot deploy in Federation space' : trackingCount <= 0 ? 'No tracking mines on board' : undefined}>
                    TRACKING
                  </Button>
                  <Button size="sm" variant="secondary" onClick={() => void deploymentStore.removeTrackingMine(api)} disabled={working || !ship.trackerAttached} title={!ship.trackerAttached ? 'No tracker attached to your ship' : undefined}>
                    REMOVE TRACKER
                  </Button>
                </div>
              </div>
            </div>

            <div className="sectorum-stardock-card sectorum-deploy-card-compact">
              <div className="sectorum-deploy-row">
                <div className="sectorum-deploy-info">
                  <h5>Marker Beacon</h5>
                  <span className="sectorum-deploy-count font-mono">{beaconCount.toLocaleString()} on board</span>
                </div>
                <div className="sectorum-deploy-actions">
                  <input className="sectorum-form-control sectorum-deploy-input" value={beaconMessage} maxLength={120} onChange={(event) => setBeaconMessage(event.target.value)} placeholder="Beacon message" />
                  <Button size="sm" onClick={() => markerBeacon && void deploymentStore.deployMarkerBeacon(api, markerBeacon.inventoryID, beaconMessage.trim())} disabled={working || !markerBeacon || beaconAlreadyDeployed || !beaconMessage.trim() || !!isFedspace} title={isFedspace ? 'Cannot deploy in Federation space' : beaconAlreadyDeployed ? 'A beacon is already deployed in this sector' : !markerBeacon ? 'No beacons on board' : undefined}>
                    DEPLOY
                  </Button>
                </div>
              </div>
            </div>

            <div className="sectorum-stardock-card sectorum-deploy-card-compact">
              <div className="sectorum-deploy-row">
                <div className="sectorum-deploy-info">
                  <h5>Recover Deployments</h5>
                </div>
              </div>
              {recoverableItems.length === 0 ? (
                <p className="sectorum-deploy-empty">No recoverable fighters or mines detected in this sector.</p>
              ) : recoverableItems.map((item) => (
                <div className="sectorum-deployment-recovery" key={item.sectorItemID}>
                  <span>{item.itemKey} · {item.itemCount.toLocaleString()}</span>
                  {item.itemKey === 'fighters' ? (
                    <Button size="sm" variant="secondary" onClick={() => void deploymentStore.recoverFighters(api, item.sectorItemID, item.itemCount)} disabled={working}>
                      RECOVER
                    </Button>
                  ) : (
                    <Button size="sm" variant="secondary" onClick={() => void deploymentStore.recoverMines(api, item.sectorItemID)} disabled={working}>
                      RECOVER
                    </Button>
                  )}
                </div>
              ))}
            </div>
          </div>
        );
      })()}
    </SectorumModal>
  );
}
