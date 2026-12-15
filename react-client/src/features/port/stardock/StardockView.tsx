import React, { useEffect, useState } from 'react';
import type { PortSummary, Ship } from '../../../models';
import { usePortStore } from '../../../state/portStore';
import { EquipmentPurchasePanel } from './EquipmentPurchasePanel';
import { ShipyardPanel } from './ShipyardPanel';
import { ServicesPanel } from './ServicesPanel';
import { BankPanel } from './BankPanel';
import { PolicePanel } from './PolicePanel';
import { CasinoView } from '../../../features/casino/CasinoView';
import { CasinoPanel as LoansPanel } from './CasinoPanel';
import { TavernWallView } from '../../communications/tavern/TavernWallView';
import { SectorumPanel } from '../../../components/ui/SectorumPanel';
import { SectorumSectionHeader } from '../../../components/ui/SectorumSectionHeader';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import type { PortFacilities } from '../utils/portFacilities';
import { EQUIPMENT_CATALOG, getStardockEquipmentLimit, summarizeInventory } from '../utils/stardockEquipment';
import { usePlayerStore, useGalaxyStore } from '../../../state/stores';

export interface StardockViewProps {
  port: PortSummary;
  ship: Ship;
  facilities: PortFacilities;
}

type TabType = 'UPGRADES' | 'EQUIPMENT' | 'SHIPYARD' | 'SERVICES' | 'BANK' | 'CASINO' | 'LOANS' | 'POLICE' | 'TAVERN';

function getDefaultTab(facilities: PortFacilities): TabType {
  if (facilities.hasUpgrades) return 'UPGRADES';
  if (facilities.hasEquipment) return 'EQUIPMENT';
  if (facilities.hasShipyard) return 'SHIPYARD';
  if (facilities.hasBank) return 'BANK';
  if (facilities.hasCasino) return 'CASINO';
  return 'SERVICES';
}

function isTabAvailable(tab: TabType, facilities: PortFacilities): boolean {
  return (tab === 'UPGRADES' && facilities.hasUpgrades)
    || (tab === 'EQUIPMENT' && facilities.hasEquipment)
    || (tab === 'SHIPYARD' && facilities.hasShipyard)
    || (tab === 'SERVICES' && facilities.hasRepairs)
    || (tab === 'BANK' && facilities.hasBank)
    || (tab === 'CASINO' && facilities.hasCasino)
    || (tab === 'LOANS' && facilities.hasCasino)
    || (tab === 'POLICE' && facilities.hasPolice)
    || (tab === 'TAVERN' && facilities.hasTavern);
}

export const StardockView: React.FC<StardockViewProps> = ({ port, ship, facilities }) => {
  const {
    activeCommodity,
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

  const shipClasses = usePlayerStore(state => state.shipClasses);
  const shipClass = shipClasses[(ship.shipClassKey || '').toLowerCase()];
  const activeGalaxyId = useGalaxyStore(state => state.activeGalaxyId);
  const galaxies = useGalaxyStore(state => state.galaxies);
  const galaxy = galaxies.find(g => g.galaxyID === activeGalaxyId);

  const [activeTab, setActiveTab] = useState<TabType>(() => getDefaultTab(facilities));

  useEffect(() => {
    if (!isTabAvailable(activeTab, facilities)) {
      setActiveTab(getDefaultTab(facilities));
    }
  }, [activeTab, facilities]);

  const handleUpgradeSelect = (type: 'hold' | 'shield' | 'fighter') => {
    setActiveCommodity(type, 'BUY');
  };

  const handleUpgradeQuote = (qty: number) => {
    const currentQty = isNaN(tradeQuantity) ? 0 : tradeQuantity;
    const newQty = Math.min(maxUpgradeQuantity, currentQty + qty);
    setTradeQuantity(newQty);
  };

  const activeType = activeCommodity as string;
  const isUpgrading = activeType === 'hold' || activeType === 'shield' || activeType === 'fighter';
  const maxUpgradeQuantity = activeType === 'hold'
    ? Math.max(0, (shipClass?.maxHolds ?? ship.totalHolds) - ship.totalHolds)
    : activeType === 'shield'
      ? Math.max(0, (shipClass?.maxShields ?? ship.shields) - ship.shields)
      : activeType === 'fighter'
        ? Math.max(0, (shipClass?.maxFighters ?? ship.fighters) - ship.fighters)
        : 0;

  const tabCount = [
    facilities.hasUpgrades, facilities.hasEquipment, facilities.hasShipyard, facilities.hasRepairs,
    facilities.hasBank, facilities.hasPolice, facilities.hasTavern
  ].filter(Boolean).length;

  return (
    <div className="sectorum-stardock-view" style={{ height: '100%', display: 'flex', flexDirection: 'column' }}>
      <SectorumPanel corners className="sectorum-entity-section-panel" style={{ flex: 1, display: 'flex', flexDirection: 'column', minHeight: 0 }}>
        <SectorumSectionHeader eyebrow="SPECIAL PORT FACILITIES" title={port.portName} />

        {tabCount > 1 && (
          <div className="sectorum-tabs" style={{ marginBottom: '1.5rem', borderBottom: '1px solid var(--sectorum-border)', paddingBottom: '0.5rem', display: 'flex', flexWrap: 'wrap', gap: '0.5rem' }}>
            {facilities.hasUpgrades && (
              <SectorumButton
                variant={activeTab === 'UPGRADES' ? 'primary' : 'quiet'}
                size="sm"
                onClick={() => setActiveTab('UPGRADES')}
              >
                Ship Upgrades
              </SectorumButton>
            )}
            {facilities.hasEquipment && (
              <SectorumButton
                variant={activeTab === 'EQUIPMENT' ? 'primary' : 'quiet'}
                size="sm"
                onClick={() => setActiveTab('EQUIPMENT')}
              >
                Hardware & Equipment
              </SectorumButton>
            )}
            {facilities.hasShipyard && (
              <SectorumButton
                variant={activeTab === 'SHIPYARD' ? 'primary' : 'quiet'}
                size="sm"
                onClick={() => setActiveTab('SHIPYARD')}
              >
                Shipyard
              </SectorumButton>
            )}
            {facilities.hasRepairs && (
              <SectorumButton
                variant={activeTab === 'SERVICES' ? 'primary' : 'quiet'}
                size="sm"
                onClick={() => setActiveTab('SERVICES')}
              >
                Services & Drydock
              </SectorumButton>
            )}
            {facilities.hasBank && (
              <SectorumButton
                variant={activeTab === 'BANK' ? 'primary' : 'quiet'}
                size="sm"
                onClick={() => setActiveTab('BANK')}
              >
                Bank
              </SectorumButton>
            )}
            {facilities.hasCasino && (
              <SectorumButton
                variant={activeTab === 'CASINO' ? 'primary' : 'quiet'}
                size="sm"
                onClick={() => setActiveTab('CASINO')}
              >
                Casino
              </SectorumButton>
            )}
            {facilities.hasCasino && (
              <SectorumButton
                variant={activeTab === 'LOANS' ? 'primary' : 'quiet'}
                size="sm"
                onClick={() => setActiveTab('LOANS')}
              >
                Loans
              </SectorumButton>
            )}
            {facilities.hasPolice && (
              <SectorumButton
                variant={activeTab === 'POLICE' ? 'primary' : 'quiet'}
                size="sm"
                onClick={() => setActiveTab('POLICE')}
              >
                Police HQ
              </SectorumButton>
            )}
            {facilities.hasTavern && (
              <SectorumButton
                variant={activeTab === 'TAVERN' ? 'primary' : 'quiet'}
                size="sm"
                onClick={() => setActiveTab('TAVERN')}
              >
                Tavern
              </SectorumButton>
            )}
          </div>
        )}

        {activeTab === 'UPGRADES' && facilities.hasUpgrades && (
          <div className="sectorum-tab-content">
            <div className="sectorum-stardock-grid sectorum-stardock-grid-three">
              <div className={`sectorum-stardock-card ${activeType === 'hold' ? 'active' : ''}`}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <h5>Cargo Holds</h5>
                  <span className="sectorum-stardock-price" style={{ fontSize: '0.9rem' }}>~${Number(galaxy?.properties?.['holdsBasePrice'] || 0).toLocaleString()} ea</span>
                </div>
                <p>Increase maximum cargo capacity. Current: {ship.totalHolds.toLocaleString()}</p>
                <SectorumButton size="sm" variant={activeType === 'hold' ? 'primary' : 'secondary'} onClick={() => handleUpgradeSelect('hold')}>
                  Buy Holds
                </SectorumButton>
              </div>
              <div className={`sectorum-stardock-card ${activeType === 'shield' ? 'active' : ''}`}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <h5>Shield Nodes</h5>
                  <span className="sectorum-stardock-price" style={{ fontSize: '0.9rem' }}>~${Number(galaxy?.properties?.['shieldsBasePrice'] || 0).toLocaleString()} ea</span>
                </div>
                <p>Enhance defensive shielding. Current: {ship.shields.toLocaleString()}</p>
                <SectorumButton size="sm" variant={activeType === 'shield' ? 'primary' : 'secondary'} onClick={() => handleUpgradeSelect('shield')}>
                  Buy Shields
                </SectorumButton>
              </div>
              <div className={`sectorum-stardock-card ${activeType === 'fighter' ? 'active' : ''}`}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <h5>Fighters</h5>
                  <span className="sectorum-stardock-price" style={{ fontSize: '0.9rem' }}>~${Number(galaxy?.properties?.['fightersBasePrice'] || 0).toLocaleString()} ea</span>
                </div>
                <p>Hire combat fighter pilots. Current: {ship.fighters.toLocaleString()}</p>
                <SectorumButton size="sm" variant={activeType === 'fighter' ? 'primary' : 'secondary'} onClick={() => handleUpgradeSelect('fighter')}>
                  Buy Fighters
                </SectorumButton>
              </div>
            </div>

            {isUpgrading && (
              <div className="sectorum-stardock-card sectorum-stardock-purchase active" style={{ marginTop: '1.5rem' }}>
                  <h5>Purchase {activeCommodity}s (capacity available: {maxUpgradeQuantity.toLocaleString()})</h5>
                  <div className="sectorum-stardock-actions">
                    <SectorumButton size="sm" variant="secondary" onClick={() => handleUpgradeQuote(10)} disabled={quoteLoading}>+10</SectorumButton>
                    <SectorumButton size="sm" variant="secondary" onClick={() => handleUpgradeQuote(50)} disabled={quoteLoading}>+50</SectorumButton>
                    <SectorumButton size="sm" variant="secondary" onClick={() => handleUpgradeQuote(100)} disabled={quoteLoading}>+100</SectorumButton>

                    <input
                      type="number"
                      className="sectorum-form-control sectorum-stardock-quantity"
                      value={tradeQuantity || ''}
                      onChange={(e) => setTradeQuantity(Math.min(maxUpgradeQuantity, Number(e.target.value)))}
                      placeholder="Custom"
                      min="1"
                      max={maxUpgradeQuantity}
                    />
                    <SectorumButton size="sm" variant="primary" onClick={() => fetchQuote(tradeQuantity)} disabled={quoteLoading || tradeQuantity <= 0}>
                      Get Quote
                    </SectorumButton>
                  </div>

                  {quoteLoading && <div className="sectorum-text-muted">Calculating market price...</div>}
                  {quoteError && <div className="sectorum-form-error">{quoteError}</div>}
                  
                  {quote && quote.type === 'REDUCED_QUOTE' && !quoteLoading && quote.maximumQuantity === 0 && (
                    <div className="sectorum-form-error">
                      Ship is already maxed out on this item.
                    </div>
                  )}

                  {quote && quote.type === 'REDUCED_QUOTE' && !quoteLoading && quote.maximumQuantity > 0 && (
                    <div className="sectorum-stardock-quote">
                      <div className="sectorum-stardock-quote-content">
                        <div>
                          <div className="sectorum-text-muted">REDUCED QUOTE (Max Available)</div>
                          <div className="sectorum-stardock-price">${quote.totalPrice.toLocaleString()}</div>
                          <div className="sectorum-text-muted">{quote.maximumQuantity.toLocaleString()} units</div>
                        </div>
                        <SectorumButton
                          variant="primary"
                          onClick={() => void submitTrade()}
                          loading={submittingTrade}
                          disabled={submittingTrade || ship.credits < quote.totalPrice}
                        >
                          Confirm Purchase
                        </SectorumButton>
                      </div>
                    </div>
                  )}

                  {quote && quote.type === 'FULL_QUOTE' && !quoteLoading && (
                    <div className="sectorum-stardock-quote">
                      <div className="sectorum-stardock-quote-content">
                        <div>
                          <div className="sectorum-text-muted">AUTHORIZATION QUOTE</div>
                          <div className="sectorum-stardock-price">${quote.totalPrice.toLocaleString()}</div>
                          <div className="sectorum-text-muted">{quote.requestedQuantity.toLocaleString()} units</div>
                        </div>
                        <SectorumButton
                          variant="primary"
                          onClick={() => void submitTrade()}
                          loading={submittingTrade}
                          disabled={submittingTrade || ship.credits < quote.totalPrice}
                        >
                          Confirm Purchase
                        </SectorumButton>
                      </div>
                    </div>
                  )}
              </div>
            )}
          </div>
        )}

        {activeTab === 'EQUIPMENT' && facilities.hasEquipment && (
          <div className="sectorum-tab-content">
            <div className="sectorum-stardock-grid sectorum-stardock-grid-two">
              {EQUIPMENT_CATALOG.map(item => {
                const inventorySummary = summarizeInventory(ship, item.itemKey);
                const equipmentLimit = getStardockEquipmentLimit(item.itemKey, shipClass, ship, item.purchaseLimit);
                const price = Number(galaxy?.properties?.[item.itemKey]) || 0;

                return (
                  <div key={item.itemKey}>
                    <EquipmentPurchasePanel
                      itemKey={item.itemKey}
                      name={item.name}
                      description={item.description}
                      maxAmount={equipmentLimit.hardLimit ?? 0}
                      hasHardLimit={equipmentLimit.hardLimit !== null}
                      purchaseLimit={equipmentLimit.purchaseLimit}
                      supported={equipmentLimit.supported}
                      purchaseAllowed={equipmentLimit.purchaseAllowed}
                      disabledReason={equipmentLimit.disabledReason}
                      currentAmount={inventorySummary.currentAmount}
                      inventoryAmount={inventorySummary.saleInventory?.totalCount}
                      inventoryID={inventorySummary.saleInventory?.inventoryID}
                      price={price}
                      playerCredits={ship.credits}
                    />
                  </div>
                );
              })}
            </div>
          </div>
        )}

        {activeTab === 'SHIPYARD' && facilities.hasShipyard && (
          <div className="sectorum-tab-content">
            <ShipyardPanel />
          </div>
        )}

        {activeTab === 'SERVICES' && facilities.hasRepairs && (
          <div className="sectorum-tab-content">
            <ServicesPanel
              ship={ship}
              renamePrice={Number(galaxy?.properties?.['itemReregisterShip']) || 0}
            />
          </div>
        )}

        {activeTab === 'BANK' && facilities.hasBank && (
          <div className="sectorum-tab-content">
            <BankPanel />
          </div>
        )}

        {activeTab === 'CASINO' && facilities.hasCasino && (
          <div className="sectorum-tab-content">
            <CasinoView onGoToBank={() => setActiveTab('BANK')} />
          </div>
        )}

        {activeTab === 'LOANS' && facilities.hasCasino && (
          <div className="sectorum-tab-content">
            <LoansPanel onGoToBank={() => setActiveTab('BANK')} />
          </div>
        )}

        {activeTab === 'POLICE' && facilities.hasPolice && (
          <div className="sectorum-tab-content">
            <PolicePanel />
          </div>
        )}

        {activeTab === 'TAVERN' && facilities.hasTavern && (
          <div className="sectorum-tab-content" style={{ display: 'flex', flexDirection: 'column' }}>
            <TavernWallView />
          </div>
        )}
      </SectorumPanel>
    </div>
  );
};
