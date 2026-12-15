import React, { useState, useEffect } from 'react';
import type { PlanetSummary, Ship } from '../../../models';
import { usePlanetStore } from '../../../state/planetStore';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumButton } from '../../ui/SectorumButton';
import { SectorumBadge } from '../../ui/SectorumBadge';
import { SectorumStat } from '../../ui/SectorumStat';
import { SectorumTabs, type TabItem } from '../../ui/SectorumTabs';
import { PlanetOverviewTab } from './PlanetOverviewTab';
import { PlanetProductionTab } from './PlanetProductionTab';
import { PlanetAdminTab } from './PlanetAdminTab';
import { PlanetCitadelTab } from './PlanetCitadelTab';
import { PlanetDefensesTab } from './PlanetDefensesTab';
import { PlanetAdvancedTab } from './PlanetAdvancedTab';
import { PlanetTelemetryPanel } from './PlanetTelemetryPanel';
import { hasInventory } from '../../../models';
import { usePlayerStore } from '../../../state/stores';
import { formatPlanetClass } from '../../../utils/formatters';
import { formatPlanetDisplayName, formatPlanetTypeDisplayLabel, sortPlanetsForDisplay } from '../../../features/planet/planetFormatting';
import { isPlanetOwnerOrCorporationCeo } from '../../../features/planet/planetAccess';

export interface PlanetScreenProps {
  planetSummary: PlanetSummary;
  allPlanets?: PlanetSummary[];
  onSelectPlanet?: (id: number) => void;
  ship: Ship;
  playerTurns: number;
  onLeave?: () => void;
}

export function PlanetScreen({ planetSummary, allPlanets, onSelectPlanet, ship, playerTurns, onLeave }: PlanetScreenProps) {
  const isLanded = ship.currentPlanetID === planetSummary.planetID;

  const {
    land,
    launch,
    landing,
    launching,
    landedPlanet,
    loadingLandedPlanet,
    loadLandedPlanet,
  } = usePlanetStore();

  const player = usePlayerStore(state => state.player);
  const planetClasses = usePlayerStore(state => state.planetClasses);
  const orderedPlanets = allPlanets ? sortPlanetsForDisplay(allPlanets) : [];
  const isOwnedByPlayer = Boolean(player && (
    (planetSummary.owningPlayerID > 0 && planetSummary.owningPlayerID === player.playerID) ||
    (planetSummary.owningCorporationID > 0 && planetSummary.owningCorporationID === player.corporationID)
  ));
  const isFriendly = isOwnedByPlayer || planetSummary.planetName.toUpperCase() === 'TERRA';
  const canManageDefenses = isPlanetOwnerOrCorporationCeo(planetSummary, player);
  const hasScanner = hasInventory(ship, 'itemPlanetScanner');
  const canRequestPlanetTelemetry = isLanded || isFriendly || hasScanner;

  const displayedPlanet = landedPlanet?.planetID === planetSummary.planetID
    ? landedPlanet
    : planetSummary;
  const telemetryHidden = canRequestPlanetTelemetry
    && !isLanded
    && !isFriendly
    && displayedPlanet.planetStatsHidden === true;
  const canSeeStats = canRequestPlanetTelemetry && !telemetryHidden;

  useEffect(() => {
    if (canRequestPlanetTelemetry && !loadingLandedPlanet && (!landedPlanet || landedPlanet.planetID !== planetSummary.planetID)) {
      loadLandedPlanet(planetSummary.planetID);
    }
  }, [canRequestPlanetTelemetry, landedPlanet, planetSummary.planetID, loadingLandedPlanet, loadLandedPlanet]);

  const citadelLvl = landedPlanet?.citadelLevel ?? planetSummary.citadelLevel ?? 0;
  const fullPlanet = landedPlanet?.planetID === planetSummary.planetID ? landedPlanet : null;
  const planetClass = planetClasses[planetSummary.planetClassKey]
    || planetClasses[planetSummary.planetClassKey.toUpperCase()]
    || planetClasses[planetSummary.planetClassKey.toLowerCase()];

  const [activeTab, setActiveTab] = useState<string>('overview');

  const tabs: TabItem[] = [
    { id: 'overview', label: 'Overview' },
    { id: 'production', label: 'Production' },
    { id: 'administration', label: 'Administration' },
    { id: 'citadel', label: 'Citadel' },
    {
      id: 'defenses',
      label: 'Defenses',
      disabled: citadelLvl < 2 || !canManageDefenses,
      tooltip: citadelLvl < 2
        ? 'Citadel Level 2 Required'
        : !canManageDefenses
        ? 'Planet owner or corporation CEO access required'
        : undefined,
    },
    { id: 'advanced', label: 'Advanced' },
  ];

  const calcTotal = (p: PlanetSummary) => {
    if (p.totalColonists !== undefined) return p.totalColonists;
    return (p.colonistsOnFuel || 0) + (p.colonistsOnOrganics || 0) + (p.colonistsOnEquipment || 0) + (p.unassignedColonists || 0);
  };
  
  const colonists = landedPlanet?.totalColonists ?? calcTotal(planetSummary);
  const fighters = landedPlanet?.fighters ?? planetSummary.fighters ?? 0;
  const shields = landedPlanet?.planetaryShields ?? planetSummary.planetaryShields ?? 0;

  return (
    <div className="sectorum-planet-screen-root">
      {/* Planet Selector (if multiple planets in sector and not landed) */}
      {allPlanets && allPlanets.length > 1 && !isLanded && (
        <div className="sectorum-planet-selector" aria-label="Planets in this sector, sorted A to Z">
          {orderedPlanets.map(p => (
            <SectorumButton
              key={p.planetID}
              variant={p.planetID === planetSummary.planetID ? 'primary' : 'secondary'}
              size="sm"
              className="sectorum-planet-selector-button"
              onClick={() => onSelectPlanet?.(p.planetID)}
            >
              <span>{formatPlanetDisplayName(p)}</span>
              <span className="sectorum-planet-selector-type">{formatPlanetTypeDisplayLabel(p, planetClasses)}</span>
            </SectorumButton>
          ))}
        </div>
      )}

      {/* Planet Banner & Telemetry */}
      <SectorumPanel className="sectorum-planet-main-panel" corners>
        <div className="sectorum-planet-banner">
          <div className="sectorum-planet-banner-left">
            <span className="sectorum-eyebrow">ASTRONOMICAL BODY // PLANETARY SURFACE</span>
            <div className="sectorum-planet-title-row">
              <h2 className="sectorum-sector-name">{formatPlanetDisplayName(planetSummary)}</h2>
              <SectorumBadge variant="purple" size="md">
                {formatPlanetClass(planetSummary.planetClassKey)} - CLASS: {planetSummary.planetClassKey || 'M'}
              </SectorumBadge>
              <SectorumBadge variant={isLanded ? 'success' : 'muted'} size="md" dot={isLanded}>
                {isLanded ? 'VESSEL TOUCHED DOWN' : 'ORBITAL HIGH APPROACH'}
              </SectorumBadge>
            </div>
            <p className="sectorum-entity-subtitle">
              {displayedPlanet.owningPlayerName
                ? `Colonized by: ${displayedPlanet.owningPlayerName}`
                : displayedPlanet.owningCorporationID > 0
                ? `Corporation Territory${'owningCorporationName' in displayedPlanet && displayedPlanet.owningCorporationName ? `: ${displayedPlanet.owningCorporationName}` : ` #${displayedPlanet.owningCorporationID}`}`
                : 'Unclaimed Wilderness World'}
            </p>
          </div>

          <div className="sectorum-planet-banner-actions">
            {!isLanded ? (
              <SectorumButton
                variant="primary"
                size="md"
                disabled={landing || playerTurns < 1}
                loading={landing}
                onClick={() => void land(planetSummary)}
              >
                Initiate Landing
              </SectorumButton>
            ) : (
              <SectorumButton
                variant="primary"
                size="md"
                className="sectorum-planet-launch-button"
                disabled={launching || playerTurns < 1}
                loading={launching}
                onClick={async () => {
                  const success = await launch();
                  if (success && onLeave) {
                    onLeave();
                  }
                }}
              >
                LEAVE PLANET
              </SectorumButton>
            )}
          </div>
        </div>

        {/* Surface Overview Stats */}
        <div className="sectorum-planet-vitals-row">
          <SectorumStat
            label="Citadel Status"
            value={citadelLvl > 0 ? `Level ${citadelLvl}` : 'Unfortified'}
          />
          <SectorumStat
            label="Total Colonists"
            value={canSeeStats ? colonists.toLocaleString() : 'Sensors Inactive'}
          />
          <SectorumStat
            label="Defensive Fighters"
            value={canSeeStats ? fighters.toLocaleString() : 'Unknown'}
          />
          <SectorumStat
            label="Planetary Shields"
            value={canSeeStats ? shields.toLocaleString() : 'None'}
            variant={canSeeStats && shields > 0 ? 'success' : 'default'}
          />
        </div>
      </SectorumPanel>

      {!isLanded && telemetryHidden && (
        <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginTop: '1rem' }}>
          <div style={{ padding: '1rem' }}>
            <div className="sectorum-section-subheader">ORBITAL TELEMETRY RESTRICTED</div>
            <div className="font-mono text-muted text-sm" style={{ marginTop: '0.5rem' }}>
              Level 5+ planetary shields are masking surface intelligence. Land on the planet or establish ownership to inspect its defenses and inventories.
            </div>
          </div>
        </SectorumPanel>
      )}

      {!isLanded && canSeeStats && fullPlanet && (
        <PlanetTelemetryPanel
          planet={fullPlanet}
          planetClass={planetClass}
          ownerDetails={isOwnedByPlayer}
        />
      )}

      {/* Tabbed Content */}
      {isLanded && (
        <div style={{ marginTop: '1rem' }}>
          <SectorumTabs
            tabs={tabs}
            activeTab={activeTab}
            onChange={setActiveTab}
            variant="nav"
          />
          <div style={{ marginTop: '1rem' }}>
            {activeTab === 'overview' && (
              <PlanetOverviewTab />
            )}
            {activeTab === 'production' && <PlanetProductionTab />}
            {activeTab === 'administration' && <PlanetAdminTab />}
            {activeTab === 'citadel' && <PlanetCitadelTab />}
            {activeTab === 'defenses' && <PlanetDefensesTab />}
            {activeTab === 'advanced' && <PlanetAdvancedTab />}
          </div>
        </div>
      )}
    </div>
  );
}
