import React, { useState } from 'react';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { SectorumButton } from '../../ui/SectorumButton';
import { SectorumConfirmModal } from '../../ui/SectorumConfirmModal';
import { usePlanetStore } from '../../../state/planetStore';
import { useNoticeStore } from '../../../state/noticeStore';
import { usePlayerStore } from '../../../state/stores';
import type { PlanetClassLevel } from '../../../models';
import { isPlanetOwnerOrCorporationCeo } from '../../../features/planet/planetAccess';

export function PlanetCitadelTab() {
  const { 
    landedPlanet, 
    buildingCitadel, buildOrUpgradeCitadel, 
    rushingCitadel, rushCitadelUpgrade, 
    validateCitadelPassword,
    validatingPassword,
    unlockedCitadels,
    transferringCredits, transferCredits,
    settingPassword, setCitadelPassword
  } = usePlanetStore();

  const player = usePlayerStore(state => state.player);
  const planetClasses = usePlayerStore(state => state.planetClasses);
  const ship = player?.ships[String(player?.currentShipID)];
  const shipCredits = ship?.credits || 0;

  const [passwordInput, setPasswordInput] = useState('');
  const [newPasswordInput, setNewPasswordInput] = useState('');
  const [transferAmount, setTransferAmount] = useState<number | ''>('');
  const [isRushConfirmOpen, setIsRushConfirmOpen] = useState(false);

  if (!landedPlanet) return null;
  const isPlanetOwner = landedPlanet.owningPlayerID === player?.playerID;
  const isCorporationMember = landedPlanet.owningCorporationID > 0
    && landedPlanet.owningCorporationID === player?.corporationID;
  const isOwner = isPlanetOwnerOrCorporationCeo(landedPlanet, player);
  const isUnlocked = unlockedCitadels[landedPlanet.planetID];
  const needsPassword = !isOwner && !isUnlocked && Boolean(landedPlanet.citadelPassword);
  
  const isInside = ship?.inCitadelOnCurrentPlanet;

  const handlePasswordSubmit = async () => {
    const success = await validateCitadelPassword(passwordInput);
    if (success) {
      setPasswordInput('');
    }
  };

  const handleUpdatePassword = () => {
    setCitadelPassword(newPasswordInput);
    setNewPasswordInput('');
  };

  const handleTransfer = (from: string, to: string) => {
    if (typeof transferAmount === 'number' && transferAmount > 0) {
      transferCredits(from, to, transferAmount);
      setTransferAmount('');
    }
  };

  const handleBuild = async () => {
    const result = await buildOrUpgradeCitadel();
    if (result !== true) {
      const errorMessages: Record<string, string> = {
        '0': 'Claim this planet before constructing a Citadel.',
        ALREADYUPGRADING: 'Citadel construction is already in progress.',
        NOTENOUGHCOLONISTS: 'The planet does not have enough colonists for this Citadel level.',
        NOTENOUGHFUEL: 'The planet does not have enough Fuel Ore for this Citadel level.',
        NOTENOUGHORGANICS: 'The planet does not have enough Organics for this Citadel level.',
        NOTENOUGHEQUIPMENT: 'The planet does not have enough Equipment for this Citadel level.',
        MAXLEVELREACHED: 'This Citadel is already at its maximum level.',
      };
      const message = typeof result === 'string'
        ? errorMessages[result] ?? result
        : 'Cannot build Citadel right now.';

      useNoticeStore.getState().addNotice({
        type: 'danger',
        title: 'CONSTRUCTION FAILED',
        message,
        raw: typeof result === 'string' ? result : undefined
      });
    }
  };

  const planetClass = planetClasses[landedPlanet.planetClassKey] || 
                      planetClasses[landedPlanet.planetClassKey.toUpperCase()] || 
                      planetClasses[landedPlanet.planetClassKey.toLowerCase()];
  const currentLvl = landedPlanet.citadelLevel;
  const nextLvl = currentLvl < 6 ? currentLvl + 1 : 6;
  const nextLvlData = planetClass?.classLevels?.find((l: PlanetClassLevel) => l.levelNumber === nextLvl);
  const rushCosts: Record<number, number> = {
    1: 25_000,
    2: 75_000,
    3: 200_000,
    4: 500_000,
    5: 1_000_000,
    6: 2_500_000,
  };
  const rushCost = rushCosts[nextLvl] ?? 0;

  const handleRushConfirm = async () => {
    const success = await rushCitadelUpgrade();
    if (success) setIsRushConfirmOpen(false);
  };
  
  const currentLevelFeatures = [
    currentLvl >= 1 ? 'Citadel Access Vault' : null,
    currentLvl >= 2 ? 'Fighter Production' : null,
    currentLvl >= 2 ? 'Defenses Tab Unlocked' : null,
    currentLvl >= 3 ? 'Ion Cannon Targeting' : null,
    currentLvl >= 4 ? 'Combat Computer' : null,
    currentLvl >= 5 ? 'Planetary Shields' : null,
    currentLvl >= 6 ? 'Red Matter Interdiction' : null,
  ].filter(Boolean);

  const nextLevelFeatures = [
    nextLvl >= 1 ? 'Citadel Access Vault' : null,
    nextLvl >= 2 ? 'Fighter Production' : null,
    nextLvl >= 2 ? 'Defenses Tab Unlocked' : null,
    nextLvl >= 3 ? 'Ion Cannon Targeting' : null,
    nextLvl >= 4 ? 'Worm Drive Planet Jump' : null,
    nextLvl >= 5 ? 'Planetary Shields' : null,
    nextLvl >= 6 ? 'Red Matter Interdiction' : null,
  ].filter(Boolean);

  const canBuild = (isPlanetOwner || isCorporationMember) && nextLvlData &&
    (landedPlanet.totalColonists || 0) >= nextLvlData.colonists &&
    landedPlanet.fuel >= nextLvlData.fuel &&
    landedPlanet.organics >= nextLvlData.organics &&
    landedPlanet.equipment >= nextLvlData.equipment;

  const citadelOperations = (
    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(300px, 1fr))', gap: '1rem', alignItems: 'stretch' }}>
      <div className="sectorum-planet-resource-card" style={{ marginBottom: 0, display: 'flex', flexDirection: 'column', textAlign: 'center', padding: '1.5rem', flex: 1 }}>
        <div style={{ flex: 1 }}>
          <div className="sectorum-section-header">Citadel Treasury</div>
          <div className="sectorum-section-subheader">
            Transfer credits between your ship and the planetary citadel vault.
          </div>
          <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '1rem', padding: '0.5rem', background: 'rgba(0,0,0,0.3)', border: '1px solid rgba(0, 255, 255, 0.1)' }}>
            <div className="text-left">
              <div className="text-muted text-xs">SHIP CREDITS</div>
              <div className="text-bright font-mono">{shipCredits.toLocaleString()}</div>
            </div>
            <div className="text-right">
              <div className="text-muted text-xs">CITADEL CREDITS</div>
              <div className="text-bright font-mono">{landedPlanet.treasury.toLocaleString()}</div>
            </div>
          </div>
        </div>

        <div style={{ display: 'flex', gap: '0.5rem', justifyContent: 'center', alignItems: 'center' }}>
          <div style={{ display: 'flex', gap: '0.25rem' }}>
            <SectorumButton
              variant="secondary"
              onClick={() => setTransferAmount(Math.max(shipCredits, landedPlanet.treasury))}
              title="Set enough to transfer all credits from either source"
              style={{ padding: '0 0.5rem' }}
            >
              MAX
            </SectorumButton>
            <input
              type="number"
              className="sectorum-input font-mono text-center"
              style={{ background: 'rgba(0, 0, 0, 0.5)', border: '1px solid rgba(0, 255, 255, 0.2)', color: '#0ff', padding: '0.5rem', width: '100px' }}
              value={transferAmount}
              onChange={e => setTransferAmount(parseInt(e.target.value) || '')}
              placeholder="Amount"
            />
          </div>
          <SectorumButton
            variant="secondary"
            loading={transferringCredits}
            onClick={() => handleTransfer('shiptreasury', 'planettreasury')}
            title="Deposit to Citadel"
          >
            DEPOSIT
          </SectorumButton>
          <SectorumButton
            variant="secondary"
            loading={transferringCredits}
            onClick={() => handleTransfer('planettreasury', 'shiptreasury')}
            title="Withdraw to Ship"
          >
            WITHDRAW
          </SectorumButton>
        </div>
      </div>

      {isOwner && (
        <div className="sectorum-planet-resource-card" style={{ marginBottom: 0, display: 'flex', flexDirection: 'column', textAlign: 'center', padding: '1.5rem', flex: 1 }}>
          <div style={{ flex: 1 }}>
            <div className="sectorum-section-header">Security Settings</div>
            <div className="font-mono text-muted text-sm" style={{ marginBottom: '1.5rem' }}>
              Update the passcode required for other players to access this Citadel.
            </div>
          </div>

          <div style={{ display: 'flex', gap: '0.5rem', justifyContent: 'center' }}>
            <input
              type="text"
              className="sectorum-input font-mono text-center"
              style={{ background: 'rgba(0, 0, 0, 0.5)', border: '1px solid rgba(0, 255, 255, 0.2)', color: '#0ff', padding: '0.5rem', width: '120px' }}
              value={newPasswordInput}
              onChange={e => setNewPasswordInput(e.target.value.toUpperCase())}
              placeholder="New Code"
            />
            <SectorumButton
              variant="secondary"
              loading={settingPassword}
              onClick={handleUpdatePassword}
            >
              Update Passcode
            </SectorumButton>
          </div>
        </div>
      )}
    </div>
  );

  return (
    <div className="sectorum-planet-tab-content">
      <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginBottom: '1rem' }}>
        <SectorumSectionHeader
          eyebrow="CITADEL // STRUCTURE"
          title={landedPlanet.citadelLevel > 0 ? `Planetary Citadel (Level ${landedPlanet.citadelLevel})` : "Planetary Citadel"}
          dot
          dotColor={landedPlanet.citadelLevel > 0 ? "info" : "amber"}
        />
        <div style={{ padding: '1rem' }}>
          
          {!isInside ? (
            <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem' }}>
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(300px, 1fr))', gap: '1rem', alignItems: 'stretch' }}>
                <div className="sectorum-planet-resource-card" style={{ marginBottom: 0, padding: '1.5rem', display: 'flex', flexDirection: 'column' }}>
                  <div className="sectorum-section-header" style={{ fontSize: '1.25rem', textAlign: 'center' }}>
                    Level {currentLvl} Citadel
                  </div>
                  <div style={{ flex: 1 }}>
                    <ul className="sectorum-section-subheader" style={{ marginTop: 'var(--sectorum-space-4)', paddingLeft: '1.5rem' }}>
                      {currentLevelFeatures.length === 0 ? <li>No advanced features installed.</li> : currentLevelFeatures.map((f, i) => <li key={i} className="text-bright" style={{ listStyleType: 'square' }}>{f}</li>)}
                    </ul>
                  </div>
                </div>

                {currentLvl < 6 && (
                  <div className="sectorum-planet-resource-card" style={{ marginBottom: 0, padding: '1.5rem', display: 'flex', flexDirection: 'column' }}>
                    <div className="sectorum-section-header" style={{ fontSize: '1.25rem', textAlign: 'center' }}>
                      Next Level ({nextLvl})
                    </div>
                    <div style={{ flex: 1, display: 'flex', flexDirection: 'column' }}>
                      <ul className="sectorum-section-subheader" style={{ marginTop: 'var(--sectorum-space-4)', paddingLeft: '1.5rem' }}>
                        {nextLevelFeatures.map((f, i) => <li key={i} className={currentLevelFeatures.includes(f) ? "text-muted" : "text-success"} style={{ listStyleType: 'square' }}>{f as string}</li>)}
                      </ul>

                      {nextLvlData && !landedPlanet.citadelUpgrading && (
                        <div className="font-mono text-sm" style={{ background: 'rgba(0,0,0,0.4)', border: '1px solid rgba(0, 255, 255, 0.1)', padding: '1rem' }}>
                          <div className="sectorum-section-header" style={{ borderBottom: '1px solid rgba(0, 255, 255, 0.1)', paddingBottom: '0.25rem' }}>BUILD REQUIREMENTS</div>
                          
                          <div style={{ display: 'flex', justifyContent: 'space-between', color: (landedPlanet.totalColonists || 0) < nextLvlData.colonists ? '#ff4444' : '#00ffff', marginTop: '0.5rem' }}>
                            <span>Colonists:</span> <span>Requires: {nextLvlData.colonists.toLocaleString()} (You have: {(landedPlanet.totalColonists || 0).toLocaleString()})</span>
                          </div>
                          <div style={{ display: 'flex', justifyContent: 'space-between', color: landedPlanet.fuel < nextLvlData.fuel ? '#ff4444' : '#00ffff' }}>
                            <span>Fuel:</span> <span>Requires: {nextLvlData.fuel.toLocaleString()} (You have: {landedPlanet.fuel.toLocaleString()})</span>
                          </div>
                          <div style={{ display: 'flex', justifyContent: 'space-between', color: landedPlanet.organics < nextLvlData.organics ? '#ff4444' : '#00ffff' }}>
                            <span>Organics:</span> <span>Requires: {nextLvlData.organics.toLocaleString()} (You have: {landedPlanet.organics.toLocaleString()})</span>
                          </div>
                          <div style={{ display: 'flex', justifyContent: 'space-between', color: landedPlanet.equipment < nextLvlData.equipment ? '#ff4444' : '#00ffff' }}>
                            <span>Equipment:</span> <span>Requires: {nextLvlData.equipment.toLocaleString()} (You have: {landedPlanet.equipment.toLocaleString()})</span>
                          </div>
                          <div style={{ display: 'flex', justifyContent: 'space-between', color: '#888', marginTop: '0.5rem' }}>
                            <span>Duration:</span> <span>{nextLvlData.daysToConstruct} days</span>
                          </div>
                        </div>
                      )}
                    </div>

                    {landedPlanet.citadelUpgrading ? (
                      <div className="text-center" style={{ marginTop: 'var(--sectorum-space-4)' }}>
                        <div className="font-mono" style={{ color: 'var(--sectorum-info, #17a2b8)', marginBottom: 'var(--sectorum-space-4)' }}>Construction in progress... {landedPlanet.citadelUpgradeDaysRemaining} days remaining.</div>
                        <SectorumButton
                          variant="secondary"
                          loading={rushingCitadel}
                          disabled={landedPlanet.citadelRushedToday || shipCredits < rushCost}
                          onClick={() => setIsRushConfirmOpen(true)}
                          title={shipCredits < rushCost ? `Requires $${rushCost.toLocaleString()} ship credits.` : undefined}
                        >
                          {landedPlanet.citadelRushedToday ? 'Already Rushed Today' : 'Rush Construction'}
                        </SectorumButton>
                      </div>
                    ) : (
                      <div className="text-center" style={{ marginTop: 'var(--sectorum-space-4)' }}>
                        {!(isPlanetOwner || isCorporationMember) && (
                          <div className="font-mono text-amber text-sm" style={{ marginBottom: 'var(--sectorum-space-3)' }}>
                            CLAIM THIS PLANET TO BEGIN CITADEL CONSTRUCTION
                          </div>
                        )}
                        <SectorumButton
                          variant="primary"
                          loading={buildingCitadel}
                          onClick={handleBuild}
                          disabled={!canBuild}
                          title={!(isPlanetOwner || isCorporationMember) ? 'Planetary sovereignty is required to construct a Citadel.' : undefined}
                        >
                          {currentLvl === 0 ? 'Build Citadel' : 'Upgrade Citadel'}
                        </SectorumButton>
                      </div>
                    )}
                  </div>
                )}

                {landedPlanet.citadelLevel > 0 && needsPassword && (
                  <div className="sectorum-planet-resource-card" style={{ marginBottom: 0, display: 'flex', flexDirection: 'column', textAlign: 'center', padding: '1.5rem', flex: 1 }}>
                    <div style={{ flex: 1 }}>
                      <div className="sectorum-section-header">Citadel Access Vault</div>
                      <div className="font-mono text-muted text-sm" style={{ marginBottom: '1.5rem' }}>
                        This Citadel is protected by a security code.
                      </div>
                    </div>
                    
                    <div style={{ display: 'flex', gap: '0.5rem', justifyContent: 'center' }}>
                      {needsPassword && (
                        <input
                          type="text"
                          className="sectorum-input font-mono"
                          style={{ background: 'rgba(0, 0, 0, 0.5)', border: '1px solid rgba(0, 255, 255, 0.2)', color: '#0ff', padding: '0.5rem', width: '120px' }}
                          value={passwordInput}
                          onChange={e => setPasswordInput(e.target.value.toUpperCase())}
                          placeholder="Passcode"
                        />
                      )}
                      <SectorumButton
                        variant="secondary"
                        loading={validatingPassword}
                        onClick={handlePasswordSubmit}
                      >
                        Unlock Citadel
                      </SectorumButton>
                    </div>
                  </div>
                )}
              </div>
              {!needsPassword && landedPlanet.citadelLevel > 0 && citadelOperations}
            </div>
          ) : (
            citadelOperations
          )}

        </div>
      </SectorumPanel>

      <SectorumConfirmModal
        isOpen={isRushConfirmOpen}
        onClose={() => setIsRushConfirmOpen(false)}
        onConfirm={() => void handleRushConfirm()}
        title="CONFIRM CITADEL RUSH"
        message={`Rush Level ${nextLvl} construction by one day? This immediately deducts $${rushCost.toLocaleString()} from the active ship.\n\nShip credits after rush: $${Math.max(0, shipCredits - rushCost).toLocaleString()}`}
        confirmText={`SPEND $${rushCost.toLocaleString()}`}
        confirmVariant="warning"
        loading={rushingCitadel}
      />
    </div>
  );
}
