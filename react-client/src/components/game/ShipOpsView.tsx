import React, { useState } from 'react';
import type { InventoryItem, Player, Ship } from '../../models';
import { sectorumApi } from '../../api/client';
import { useMapStore } from '../../state/mapStore';
import { useShipOpsStore } from '../../stores/useShipOpsStore';
import { formatItemDetails } from '../../utils/formatters';
import { CelestialCompassModal } from '../../features/ship/CelestialCompassModal';
import { SectorumBadge } from '../ui/SectorumBadge';
import { SectorumButton } from '../ui/SectorumButton';
import { SectorumCard } from '../ui/SectorumCard';
import { SectorumEmptyState } from '../ui/SectorumEmptyState';
import { SectorumPanel } from '../ui/SectorumPanel';
import { SectorumSectionHeader } from '../ui/SectorumSectionHeader';
import { SectorumTabs } from '../ui/SectorumTabs';
import { canManageShipPassword } from '../../features/ship/shipSecurity';

type ShipOpsTab = 'inventory' | 'security';

interface ShipOpsViewProps {
  ship: Ship;
  player: Player;
  securityRequest?: number;
  onCompassComplete: () => void;
}

export function ShipOpsView({ ship, player, securityRequest = 0, onCompassComplete }: ShipOpsViewProps) {
  const [activeTab, setActiveTab] = useState<ShipOpsTab>(() => securityRequest > 0 ? 'security' : 'inventory');
  const [compassOpen, setCompassOpen] = useState(false);
  const [passwordDraft, setPasswordDraft] = useState('');
  const lastSecurityRequest = React.useRef(securityRequest);
  const visitedSectors = useMapStore((state) => state.visitedSectors);
  const shipOps = useShipOpsStore();
  const hasShipPassword = Boolean(ship.password);
  const isCorporateShip = ship.owningCorporationID > 0;
  const canManagePassword = canManageShipPassword(ship, player);

  React.useEffect(() => {
    if (securityRequest !== lastSecurityRequest.current) {
      lastSecurityRequest.current = securityRequest;
      if (securityRequest > 0) setActiveTab('security');
    }
  }, [securityRequest]);

  const deduped = Array.from(
    new Map(ship.inventory.map((item) => [item.inventoryID, item])).values(),
  );
  const hardware = deduped.filter((item) => item.itemKey.toLowerCase().startsWith('item'));
  const crew = deduped.filter((item) => item.itemKey.toLowerCase().startsWith('crew'));
  const artifacts = deduped.filter((item) => item.itemKey.toLowerCase().startsWith('artifact'));
  const other = deduped.filter(
    (item) => !item.itemKey.toLowerCase().startsWith('item')
      && !item.itemKey.toLowerCase().startsWith('crew')
      && !item.itemKey.toLowerCase().startsWith('artifact'),
  );

  const renderGroup = (title: string, items: InventoryItem[]) => {
    if (items.length === 0) return null;

    const sortedItems = [...items].sort((a, b) => {
      const nameA = formatItemDetails(a.itemKey, a.itemDetails).name.toLowerCase();
      const nameB = formatItemDetails(b.itemKey, b.itemDetails).name.toLowerCase();
      return nameA.localeCompare(nameB);
    });

    return (
      <div className="sectorum-inventory-group">
        <h3 className="sectorum-inventory-group-title font-display">{title}</h3>
        <div className="sectorum-inventory-grid">
          {sortedItems.map((item) => {
            const { name, description, species, power } = formatItemDetails(item.itemKey, item.itemDetails);
            return (
              <SectorumCard key={item.inventoryID} className="sectorum-inventory-card">
                <div className="sectorum-entity-header">
                  <div>
                    <h4 className="sectorum-entity-title">{name}</h4>
                    <p className="sectorum-entity-subtitle">{description}</p>
                    {species && <span className="sectorum-species-tag font-mono">{species}</span>}
                    {power && <span className="sectorum-species-tag font-mono">{power}</span>}
                  </div>
                  <SectorumBadge variant="info" size="sm">
                    COUNT: {item.count}
                  </SectorumBadge>
                </div>
              </SectorumCard>
            );
          })}
        </div>
      </div>
    );
  };

  const updatePassword = async () => {
    const normalized = passwordDraft.trim();
    if (!canManagePassword || !normalized) return;
    const success = await shipOps.setShipPassword(sectorumApi, normalized);
    if (success) setPasswordDraft('');
  };

  const clearPassword = async () => {
    if (!canManagePassword) return;
    if (!window.confirm('Clear the ship password? Other captains will no longer need an access code to board or tow this vessel.')) {
      return;
    }
    const success = await shipOps.setShipPassword(sectorumApi, 'CLEAR');
    if (success) setPasswordDraft('');
  };

  return (
    <SectorumPanel className="sectorum-placeholder-panel" corners>
      <SectorumSectionHeader
        eyebrow="VESSEL SYSTEMS // SHIP OPS"
        title={`${ship.shipName} Ship Operations`}
        dot
      />

      <SectorumTabs
        variant="pills"
        activeTab={activeTab}
        onChange={setActiveTab}
        tabs={[
          { id: 'inventory', label: 'Inventory' },
          { id: 'security', label: 'Security', badge: hasShipPassword ? 'Protected' : 'Action Required' },
        ]}
      />

      {activeTab === 'inventory' && (
        <>
          {ship.inventory.some((item) => item.itemKey === 'artifactCelestialCompass' && item.count > 0) && (
            <div className="sectorum-ship-ops-artifact-action">
              <div>
                <div className="sectorum-eyebrow">NAVIGATION ARTIFACT</div>
                <strong>Celestial Compass</strong>
                <p className="text-muted">Instantly reach any sector already recorded in your visited map.</p>
              </div>
              <SectorumButton
                variant="primary"
                onClick={() => setCompassOpen(true)}
                disabled={ship.currentPortID > 0 || ship.currentPlanetID > 0 || Boolean(ship.towingShipID) || Boolean(ship.beingTowedByShipID)}
                title={ship.currentPortID > 0 || ship.currentPlanetID > 0
                  ? 'Disembark or launch before using the Celestial Compass.'
                  : 'The Celestial Compass cannot be used while towing or being towed.'}
              >
                ACTIVATE CELESTIAL COMPASS
              </SectorumButton>
            </div>
          )}

          {deduped.length === 0 ? (
            <SectorumEmptyState
              title="NO EQUIPMENT OR ARTIFACTS INSTALLED"
              description="Your cargo holds and equipment bay have no items loaded currently."
            />
          ) : (
            <div className="sectorum-inventory-layout">
              {renderGroup('Ship Hardware & Upgrades', hardware)}
              {renderGroup('Crew Roster', crew)}
              {renderGroup('Alien Artifacts', artifacts)}
              {renderGroup('Miscellaneous Cargo', other)}
            </div>
          )}
        </>
      )}

      {activeTab === 'security' && (
        <div className="sectorum-ship-security-layout">
          <section className="sectorum-ship-security-card" aria-labelledby="ship-security-title">
            <div className="sectorum-ship-security-header">
              <div>
                <div className="sectorum-eyebrow">VESSEL ACCESS CONTROL</div>
                <h3 id="ship-security-title">Ship Password</h3>
              </div>
              <SectorumBadge variant={hasShipPassword ? 'success' : 'danger'} dot>
                {hasShipPassword ? 'PROTECTED' : 'NOT SET'}
              </SectorumBadge>
            </div>

            <p>
              A ship password protects this vessel from unauthorized boarding and towing. Your password is never displayed here.
            </p>

            {!hasShipPassword && (
              <div className="sectorum-ship-security-warning" role="alert">
                WARNING: THIS SHIP HAS NO PASSWORD. SET ONE TO PROTECT THE VESSEL.
              </div>
            )}

            {isCorporateShip && !canManagePassword && (
              <div className="sectorum-ship-security-note" role="note">
                Only the corporation CEO can change or clear this corporate ship password.
              </div>
            )}

            <form
              className="sectorum-ship-security-form"
              onSubmit={(event) => {
                event.preventDefault();
                void updatePassword();
              }}
            >
              <label className="sectorum-label" htmlFor="ship-password-input">
                {hasShipPassword ? 'New password' : 'Password'}
              </label>
              <input
                id="ship-password-input"
                className="sectorum-input"
                type="password"
                value={passwordDraft}
                onChange={(event) => setPasswordDraft(event.target.value)}
                disabled={!canManagePassword || shipOps.working}
                maxLength={10}
                autoComplete="new-password"
                placeholder={hasShipPassword ? 'Enter a replacement password' : 'Set a password'}
              />
              <div className="sectorum-ship-security-actions">
                <SectorumButton
                  type="submit"
                  variant="primary"
                  disabled={!canManagePassword || shipOps.working || !passwordDraft.trim()}
                  loading={shipOps.working}
                >
                  {hasShipPassword ? 'CHANGE PASSWORD' : 'SET PASSWORD'}
                </SectorumButton>
                <SectorumButton
                  type="button"
                  variant="danger"
                  disabled={!canManagePassword || shipOps.working || !hasShipPassword}
                  onClick={() => void clearPassword()}
                >
                  CLEAR PASSWORD
                </SectorumButton>
              </div>
              <span className="sectorum-form-help">Maximum 10 characters.</span>
            </form>
          </section>
        </div>
      )}

      {compassOpen && (
        <CelestialCompassModal
          ship={ship}
          visitedSectors={visitedSectors}
          onClose={() => setCompassOpen(false)}
          onComplete={onCompassComplete}
        />
      )}
    </SectorumPanel>
  );
}
