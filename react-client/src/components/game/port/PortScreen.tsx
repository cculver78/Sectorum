import React from 'react';
import { Activity, Crosshair, Shield } from 'lucide-react';
import type { PortSummary, Ship } from '../../../models';
import { usePortStore } from '../../../state/portStore';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumCard } from '../../ui/SectorumCard';
import { SectorumButton } from '../../ui/SectorumButton';
import { SectorumBadge } from '../../ui/SectorumBadge';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { SectorumEmptyState } from '../../ui/SectorumEmptyState';
import { StardockView } from '../../../features/port/stardock/StardockView';
import { VoidMarketView } from '../../../features/port/special/VoidMarketView';
import { RepoDepotView } from '../../../features/port/special/RepoDepotView';
import { ArtifactExchangeView } from '../../../features/port/special/ArtifactExchangeView';
import { PortActionsGrid } from '../../../features/port/PortActionsGrid';
import { getPortFacilities } from '../../../features/port/utils/portFacilities';
import { getPendingPortUpgradeDaysRemaining } from '../../../features/port/utils/portStatus';
import { usePlayerStore, useGalaxyStore, useSectorStore } from '../../../state/stores';



function getReductionReasonText(reason: string): string {
  switch (reason) {
    case 'SHIP_CREDIT_LIMIT':
      return 'Insufficient credits to purchase requested amount';
    case 'SHIP_CARGO_SPACE_LIMIT':
      return 'Insufficient cargo holds available on ship';
    case 'SHIP_CARGO_QUANTITY_LIMIT':
      return 'Insufficient cargo on ship to sell requested amount';
    case 'PORT_INVENTORY_LIMIT':
      return 'Port lacks sufficient inventory to fulfill order';
    case 'PORT_CAPACITY_LIMIT':
      return 'Port lacks sufficient capacity to buy requested amount';
    default:
      return reason || 'LIMIT REACHED';
  }
}

export interface PortScreenProps {
  port: PortSummary;
  ship: Ship;
  playerTurns: number;
  onLeave?: () => void;
}

export function PortScreen({ port, ship, playerTurns, onLeave }: PortScreenProps) {
  const isDocked = ship.currentPortID === port.portID;
  const isLanded = ship.currentPlanetID > 0;
  const player = usePlayerStore(state => state.player);
  const isOwner = player && player.playerID > 0 && player.playerID === port.owningPlayerID;

  const sector = useSectorStore(state => state.sector);
  const galaxy = useGalaxyStore(state => state.galaxies.find(g => g.galaxyID === state.activeGalaxyId));
  const loadSector = useSectorStore(state => state.load);

  const {
    dock,
    disembark,
    docking,
    undocking,
    activeCommodity,
    tradeDirection,
    tradeQuantity,
    quote,
    quoteLoading,
    quoteError,
    submittingTrade,
    setActiveCommodity,
    setTradeQuantity,
    fetchQuote,
    submitTrade,
  } = usePortStore();

  const facilities = getPortFacilities(port);

  const classStr = (port.portClassification || 'III').toUpperCase();
  const getStance = (index: number) => classStr.length > index ? classStr[index] : 'I';

  const commodities = [
    {
      key: 'fuel' as const,
      name: 'Fuel Ore',
      supply: port.fuelOnPort,
      holds: ship.fuelHolds,
      stance: getStance(0),
      max: port.fuelMaxHolds,
    },
    {
      key: 'organics' as const,
      name: 'Organics',
      supply: port.organicsOnPort,
      holds: ship.organicsHolds,
      stance: getStance(1),
      max: port.organicsMaxHolds,
    },
    {
      key: 'equipment' as const,
      name: 'Equipment',
      supply: port.equipmentOnPort,
      holds: ship.equipmentHolds,
      stance: getStance(2),
      max: port.equipmentMaxHolds,
    },
  ];

  const totalEmptyHolds = Math.max(
    0,
    ship.totalHolds - (ship.fuelHolds + ship.organicsHolds + ship.equipmentHolds + ship.colonistHolds),
  );

  const buildDaysRemaining = port.portBuildDaysRemaining ?? 0;
  const pendingUpgradeDays = getPendingPortUpgradeDaysRemaining(port);
  const portStatus = buildDaysRemaining > 0
    ? 'UNDER CONSTRUCTION'
    : pendingUpgradeDays > 0
      ? 'UPGRADING'
      : 'OPERATIONAL';
  const constructionStatusText = buildDaysRemaining > 0
    ? `CONSTRUCTION · ${buildDaysRemaining.toLocaleString()} DAYS`
    : '';
  const pendingUpgradeStatusText = pendingUpgradeDays > 0
    ? `UPGRADING · ${pendingUpgradeDays.toLocaleString()} DAYS`
    : '';
  const upgradeStatusText = [constructionStatusText, pendingUpgradeStatusText].filter(Boolean).join(' / ') || 'OPERATIONAL';
  const portStatusDetail = buildDaysRemaining > 0
    ? `Commissioning completes in ${buildDaysRemaining.toLocaleString()} day${buildDaysRemaining === 1 ? '' : 's'}.${pendingUpgradeDays > 0 ? ` Capacity upgrades complete in ${pendingUpgradeDays.toLocaleString()} day${pendingUpgradeDays === 1 ? '' : 's'}.` : ''}`
    : pendingUpgradeDays > 0
      ? `Capacity upgrades complete in ${pendingUpgradeDays.toLocaleString()} day${pendingUpgradeDays === 1 ? '' : 's'}.`
      : 'Port systems are online and accepting inbound vessels.';
  const dockingUnavailable = buildDaysRemaining > 0 || (!isLanded && playerTurns < 1);
  const dockingClearance = isLanded
    ? 'LEAVE PLANET REQUIRED BEFORE DOCKING'
    : buildDaysRemaining > 0
    ? 'PORT UNDER CONSTRUCTION'
    : playerTurns < 1
      ? 'INSUFFICIENT TURNS'
      : 'READY FOR REQUEST';

  return (
    <div className="sectorum-port-screen-root">
      {/* Port Header & Telemetry */}
      <SectorumPanel className="sectorum-port-main-panel" corners>
        <div className="sectorum-port-banner">
          <div className="sectorum-port-banner-left">
            <span className="sectorum-eyebrow">ORBITAL STARPORT // COMMERCE & LOGISTICS</span>
            <div className="sectorum-port-title-row">
              <h2 className="sectorum-sector-name">{port.portName}</h2>
              <SectorumBadge variant="info" size="md">
                {port.portClassification || 'CLASS A STARPORT'}
              </SectorumBadge>
              <SectorumBadge variant={isDocked ? 'success' : 'muted'} size="md" dot={isDocked}>
                {isDocked ? 'DOCKED AT BERTH' : 'ORBITAL PROXIMITY'}
              </SectorumBadge>
              {buildDaysRemaining > 0 ? (
                <SectorumBadge variant="danger" size="md">
                  UNDER CONSTRUCTION: {buildDaysRemaining.toLocaleString()} DAYS
                </SectorumBadge>
              ) : null}
              {pendingUpgradeDays > 0 ? (
                <SectorumBadge variant="warning" size="md">
                  UPGRADING: {pendingUpgradeDays.toLocaleString()} DAYS
                </SectorumBadge>
              ) : null}
            </div>
            {port.owningPlayerName && (
              <p className="sectorum-entity-subtitle">Port Control: {port.owningPlayerName}</p>
            )}
          </div>

          <div className="sectorum-port-banner-actions">
            {!isDocked ? (
              <SectorumButton
                variant="primary"
                size="md"
                disabled={docking || dockingUnavailable}
                loading={docking}
                onClick={() => void dock()}
              >
                Dock Vessel
              </SectorumButton>
            ) : (
              <SectorumButton
                variant="secondary"
                size="md"
                disabled={undocking || playerTurns < 1}
                loading={undocking}
                onClick={async () => {
                  const success = await disembark();
                  if (success && onLeave) {
                    onLeave();
                  }
                }}
              >
                Disengage Port
              </SectorumButton>
            )}
          </div>
        </div>

        {/* Port Status Overview */}
        <div className="sectorum-port-stats-bar">
          <div className="sectorum-port-stat-item">
            <span className="text-muted font-mono">SHIP CREDITS</span>
            <strong className="text-amber">${ship.credits.toLocaleString()}</strong>
          </div>
          <div className="sectorum-port-stat-item">
            <span className="text-muted font-mono">EMPTY HOLDS</span>
            <strong className="text-primary">{totalEmptyHolds.toLocaleString()} / {ship.totalHolds.toLocaleString()}</strong>
          </div>
          <div className="sectorum-port-stat-item">
            <span className="text-muted font-mono">PILOT TURNS</span>
            <strong className="text-bright">{playerTurns.toLocaleString()}</strong>
          </div>
          <div className="sectorum-port-stat-item">
            <span className="text-muted font-mono">UPGRADE STATUS</span>
            <strong className={buildDaysRemaining > 0 ? 'text-amber' : pendingUpgradeDays > 0 ? 'text-amber' : 'text-primary'}>
              {upgradeStatusText}
            </strong>
          </div>
          {isOwner && port.ownerProfitCredits !== undefined && (
            <>
              <div className="sectorum-port-stat-item">
                <span className="text-muted font-mono" style={{ color: '#4CAF50' }}>OWNER PROFIT</span>
                <strong style={{ color: '#4CAF50' }}>
                  ${port.ownerProfitCredits.toLocaleString()}
                </strong>
              </div>
              <div className="sectorum-port-stat-item">
                <span className="text-muted font-mono">PRODUCTIVITY</span>
                <strong className="text-bright">{port.productivityPct}%</strong>
              </div>
            </>
          )}
        </div>
      </SectorumPanel>

      {!isDocked ? (
        <SectorumPanel className="sectorum-port-approach-panel" corners>
          <div className="sectorum-port-approach-header">
            <div>
              <span className="sectorum-eyebrow">APPROACH TELEMETRY // PORT AUTHORITY UPLINK</span>
              <h3 className="sectorum-port-approach-title">Port Status</h3>
              <p className="sectorum-entity-subtitle">
                Review station telemetry before requesting a berth.
              </p>
            </div>
            <SectorumBadge variant={buildDaysRemaining > 0 ? 'warning' : pendingUpgradeDays > 0 ? 'warning' : 'success'} size="md" dot>
              {portStatus}
            </SectorumBadge>
          </div>

          <div className="sectorum-port-status-grid">
            <div className="sectorum-port-status-card sectorum-port-status-card-primary">
              <Activity aria-hidden="true" />
              <div>
                <span className="sectorum-port-status-label">STATION STATUS</span>
                <strong>{portStatus}</strong>
                <p>{portStatusDetail}</p>
              </div>
            </div>
            <div className="sectorum-port-status-card">
              <Shield aria-hidden="true" />
              <div>
                <span className="sectorum-port-status-label">SECURITY LEVEL</span>
                <strong>{(port.portSecurityLevel ?? 0).toLocaleString()}</strong>
                <p>Port authority and enforcement readiness.</p>
              </div>
            </div>
            <div className="sectorum-port-status-card">
              <Crosshair aria-hidden="true" />
              <div>
                <span className="sectorum-port-status-label">DEFENSE LEVEL</span>
                <strong>{(port.portDefenseLevel ?? 0).toLocaleString()}</strong>
                <p>Automated defensive capability reported.</p>
              </div>
            </div>
          </div>

          {facilities.hasCommodities && (
            <div className="sectorum-port-stock-section">
              <div className="sectorum-port-stock-heading">
                <div>
                  <span className="sectorum-port-status-label">COMMODITY EXCHANGE</span>
                  <h4>Market Stock</h4>
                </div>
                <span className="sectorum-port-stock-legend">ON PORT / CAPACITY</span>
              </div>
              <div className="sectorum-port-stock-grid">
                {commodities.map((item) => {
                  const portBuys = item.stance === 'B';
                  const portSells = item.stance === 'S';
                  const isEmpty = portSells && item.supply <= 0;
                  const isFull = portBuys && item.max > 0 && item.supply >= item.max;
                  const stockPercent = item.max > 0
                    ? Math.min(100, Math.max(0, (item.supply / item.max) * 100))
                    : 0;
                  const price = item.key === 'fuel'
                    ? port.fuelPrice
                    : item.key === 'organics'
                      ? port.organicsPrice
                      : port.equipmentPrice;
                  const state = isEmpty ? 'EMPTY' : isFull ? 'FULL' : 'AVAILABLE';
                  const stateVariant = isEmpty ? 'danger' : isFull ? 'warning' : 'success';

                  return (
                    <div className="sectorum-port-stock-card" key={item.key}>
                      <div className="sectorum-port-stock-card-header">
                        <div>
                          <strong>{item.name}</strong>
                          <span>{portBuys ? 'PORT BUYING' : portSells ? 'PORT SELLING' : 'MARKET INACTIVE'}</span>
                        </div>
                        <SectorumBadge variant={stateVariant} size="sm">
                          {state}
                        </SectorumBadge>
                      </div>
                      <div className="sectorum-port-stock-quantity">
                        <strong>{item.supply.toLocaleString()}</strong>
                        <span>/ {item.max.toLocaleString()}</span>
                      </div>
                      <div
                        className={`sectorum-port-stock-meter ${isEmpty ? 'is-empty' : ''} ${isFull ? 'is-full' : ''}`}
                        role="progressbar"
                        aria-label={`${item.name} stock`}
                        aria-valuenow={item.supply}
                        aria-valuemin={0}
                        aria-valuemax={item.max}
                      >
                        <span style={{ width: `${stockPercent}%` }} />
                      </div>
                      <span className="sectorum-port-stock-price">
                        {price !== undefined && price > 0 ? `$${price.toLocaleString()} / UNIT` : 'PRICE UNAVAILABLE'}
                      </span>
                    </div>
                  );
                })}
              </div>
            </div>
          )}

          <div className="sectorum-port-clearance-row">
            <div>
              <span className="sectorum-port-status-label">DOCKING CLEARANCE</span>
              <strong className={dockingUnavailable ? 'text-amber' : 'text-primary'}>
                {dockingClearance}
              </strong>
            </div>
            <SectorumButton
              variant="primary"
              size="md"
              disabled={docking || dockingUnavailable}
              loading={docking}
              onClick={() => void dock()}
            >
              {isLanded ? 'LEAVE PLANET & DOCK' : 'Dock Vessel Now'}
            </SectorumButton>
          </div>
        </SectorumPanel>
      ) : facilities.hasVoidMarket ? (
        <VoidMarketView port={port} ship={ship} onDisembark={disembark} />
      ) : facilities.hasRepoDepot ? (
        <RepoDepotView port={port} ship={ship} />
      ) : facilities.hasArtifactExchange ? (
        <ArtifactExchangeView port={port} ship={ship} />
      ) : facilities.specialFacility === 'stardock' || facilities.specialFacility === 'class-0' || facilities.hasShipyard || facilities.hasRepairs ? (
        <StardockView port={port} ship={ship} facilities={facilities} />
      ) : facilities.hasCommodities ? (
        <div className="sectorum-port-layout-grid">
          <SectorumPanel className="sectorum-entity-section-panel" corners>
          <SectorumSectionHeader
            eyebrow="COMMODITY EXCHANGE // SPOT MARKET"
            title="Standard Commodities"
            dot
            dotColor="info"
          />

          <div className="sectorum-commodities-grid">
            {commodities.map((item) => {
              const isSelected = activeCommodity === item.key;
              const isEmpty = item.stance === 'S' && item.supply <= 0;
              const isFull = item.stance === 'B' && item.supply >= item.max && item.max > 0;
              const portBuys = item.stance === 'B';
              const portSells = item.stance === 'S';

              return (
                <SectorumCard
                  key={item.key}
                  className={`sectorum-commodity-card ${isSelected ? 'sectorum-card-active' : ''}`}
                >
                  <div className="sectorum-commodity-header">
                    <div>
                      <h4 className="sectorum-entity-title">{item.name}</h4>
                      <p className="sectorum-entity-subtitle font-mono">
                        Cargo Holds: <strong>{item.holds.toLocaleString()}</strong>
                      </p>
                    </div>
                    {isEmpty ? (
                      <SectorumBadge variant="danger" size="sm">
                        EMPTY
                      </SectorumBadge>
                    ) : isFull ? (
                      <SectorumBadge variant="warning" size="sm">
                        FULL
                      </SectorumBadge>
                    ) : (
                      <SectorumBadge variant="info" size="sm">
                        STOCK: {item.supply.toLocaleString()}
                      </SectorumBadge>
                    )}
                  </div>

                  <div className="sectorum-commodity-actions">
                    {portSells && (
                      <SectorumButton
                        variant={isSelected && tradeDirection === 'BUY' ? 'primary' : 'secondary'}
                        size="sm"
                        disabled={isEmpty}
                        onClick={() => setActiveCommodity(item.key, 'BUY')}
                      >
                        Buy from Port
                      </SectorumButton>
                    )}
                    {portBuys && (
                      <SectorumButton
                        variant={isSelected && tradeDirection === 'SELL' ? 'primary' : 'secondary'}
                        size="sm"
                        disabled={item.holds <= 0 || isFull}
                        onClick={() => setActiveCommodity(item.key, 'SELL')}
                      >
                        Sell to Port
                      </SectorumButton>
                    )}
                    {!portBuys && !portSells && (
                      <span className="font-mono text-muted" style={{ fontSize: '0.7rem' }}>
                        NOT TRADED
                      </span>
                    )}
                  </div>
                </SectorumCard>
              );
            })}
          </div>

          {/* Active Trade Interface */}
          {activeCommodity && (
            <div className="sectorum-trade-desk-panel">
              <div className="sectorum-trade-desk-header">
                <h3 className="sectorum-entity-title font-display">
                  {tradeDirection === 'BUY' ? 'PURCHASE' : 'SELL'}{' '}
                  {activeCommodity.toUpperCase()}
                </h3>
                <SectorumButton
                  variant="quiet"
                  size="sm"
                  onClick={() => setActiveCommodity(null)}
                >
                  Cancel
                </SectorumButton>
              </div>

              <div className="sectorum-trade-input-row">
                <div className="sectorum-trade-qty-field">
                  {(() => {
                    const maxAllowed = tradeDirection === 'BUY'
                      ? Math.min(
                          totalEmptyHolds,
                          port[
                            activeCommodity === 'fuel'
                              ? 'fuelOnPort'
                              : activeCommodity === 'organics'
                              ? 'organicsOnPort'
                              : 'equipmentOnPort'
                          ],
                        )
                      : ship[
                          activeCommodity === 'fuel'
                            ? 'fuelHolds'
                            : activeCommodity === 'organics'
                            ? 'organicsHolds'
                            : 'equipmentHolds'
                        ];

                    return (
                      <>
                        <label htmlFor="trade-qty" className="font-mono text-muted">
                          TRANSACTION UNITS (MAX: {maxAllowed}):
                  </label>
                  <div className="sectorum-trade-stepper">
                    <input
                      id="trade-qty"
                      type="number"
                      min={0}
                      max={maxAllowed}
                      className="sectorum-input font-mono"
                      value={tradeQuantity || ''}
                      placeholder="0"
                      onChange={(e) => {
                        let val = Number(e.target.value) || 0;
                        if (val > maxAllowed) val = maxAllowed;
                        setTradeQuantity(val);
                      }}
                    />
                    <div className="sectorum-trade-quick-buttons">
                      <button
                        type="button"
                        className="sectorum-quick-btn font-mono"
                        onClick={() => setTradeQuantity(maxAllowed)}
                      >
                        MAX
                      </button>
                      <button
                        type="button"
                        className="sectorum-quick-btn font-mono"
                        onClick={() => setTradeQuantity(0)}
                      >
                        CLEAR
                      </button>
                    </div>
                  </div>
                  <SectorumButton
                    variant="secondary"
                    size="sm"
                    disabled={quoteLoading || tradeQuantity <= 0}
                    loading={quoteLoading}
                    onClick={() => void fetchQuote(tradeQuantity)}
                  >
                    Request Quote
                  </SectorumButton>
                </>
              );
            })()}
          </div>

                {/* Authoritative Quote Display */}
                <div className="sectorum-trade-quote-card">
                  {quoteLoading ? (
                    <div className="sectorum-quote-loading font-mono text-muted">
                      Requesting authoritative server quote…
                    </div>
                  ) : quoteError ? (
                    <div className="sectorum-quote-error text-danger font-mono">
                      {quoteError}
                    </div>
                  ) : quote ? (
                    <div className="sectorum-quote-details">
                      <div className="sectorum-quote-line">
                        <span className="text-muted font-mono">ESTIMATED TOTAL:</span>
                        <strong className="sectorum-quote-total font-mono text-amber">
                          ${quote.totalPrice.toLocaleString()} credits
                        </strong>
                      </div>
                      <div className="sectorum-quote-line">
                        <span className="text-muted font-mono">AVERAGE UNIT PRICE:</span>
                        <span className="font-mono text-bright">
                          ${quote.averageUnitPrice.toLocaleString()} / unit
                        </span>
                      </div>
                      {quote.type === 'REDUCED_QUOTE' && (
                        <div className={`sectorum-quote-reduced-note font-mono ${quote.maximumQuantity === 0 ? 'text-danger' : 'text-warning'}`}>
                          {quote.maximumQuantity === 0 
                            ? `Trade Rejected: ${getReductionReasonText(quote.reductionReason || '')}`
                            : `Quote reduced to ${quote.maximumQuantity.toLocaleString()} units (${getReductionReasonText(quote.reductionReason || '')})`
                          }
                        </div>
                      )}
                    </div>
                  ) : (
                    <div className="sectorum-quote-idle font-mono text-dim">
                      Enter commodity units, then request an authoritative trade quote.
                    </div>
                  )}
                </div>
              </div>

              <div className="sectorum-trade-submit-row">
                <SectorumButton
                  variant="primary"
                  size="md"
                  disabled={
                    submittingTrade ||
                    !quote ||
                    quote.maximumQuantity <= 0 ||
                    tradeQuantity <= 0 ||
                    quoteLoading
                  }
                  loading={submittingTrade}
                  onClick={() => void submitTrade()}
                >
                  {tradeDirection === 'BUY' ? 'Execute Purchase' : 'Execute Sale'}
                </SectorumButton>
              </div>
            </div>
          )}
          </SectorumPanel>
          {player && sector && galaxy && (
            <PortActionsGrid
              player={player}
              ship={ship}
              port={port}
              sector={sector}
              galaxy={galaxy}
              onRefreshPort={() => {
                void loadSector(galaxy.galaxyID, ship.currentSectorNumber);
              }}
            />
          )}
        </div>
      ) : (
        <SectorumPanel className="sectorum-placeholder-panel" corners>
          <SectorumEmptyState
            title="FACILITIES NOT YET AVAILABLE"
            description="This special port does not yet have a React client facility screen."
          />
        </SectorumPanel>
      )}
    </div>
  );
}
