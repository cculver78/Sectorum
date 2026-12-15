import React, { useState, useEffect } from 'react';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { SectorumButton } from '../../ui/SectorumButton';
import { usePlanetStore } from '../../../state/planetStore';
import { usePlayerStore } from '../../../state/stores';
import { isPlanetOwnerOrCorporationCeo } from '../../../features/planet/planetAccess';

export function PlanetDefensesTab() {
  const { 
    landedPlanet, 
    settingIonCannon, setIonCannonMode,
    settingCombatComputer, setCombatComputerPct
  } = usePlanetStore();

  const [combatPct, setCombatPct] = useState(0);
  const [ionSectorPct, setIonSectorPct] = useState(0);
  const [ionGroundPct, setIonGroundPct] = useState(0);

  const player = usePlayerStore(state => state.player);

  useEffect(() => {
    if (landedPlanet) {
      setCombatPct(landedPlanet.combatComputerPct);
      setIonSectorPct(landedPlanet.ionCannonSectorPct);
      setIonGroundPct(landedPlanet.ionCannonGroundPct);
    }
  }, [landedPlanet]);

  if (!landedPlanet) return null;

  const handleUpdateCombatComputer = () => {
    setCombatComputerPct(combatPct);
  };

  const handleUpdateIonCannon = () => {
    setIonCannonMode(ionSectorPct, ionGroundPct);
  };

  const citadelLevel = landedPlanet.citadelLevel;
  const canManageDefenses = isPlanetOwnerOrCorporationCeo(landedPlanet, player);

  if (citadelLevel < 2) {
    return (
      <div className="sectorum-planet-tab-content">
        <SectorumPanel className="sectorum-entity-section-panel" corners>
          <div style={{ padding: '2rem', textAlign: 'center' }}>
            <div className="text-muted font-mono">
              Advanced planetary defenses require a Citadel of Level 2 or higher.
            </div>
          </div>
        </SectorumPanel>
      </div>
    );
  }

  if (!canManageDefenses) {
    return (
      <div className="sectorum-planet-tab-content">
        <SectorumPanel className="sectorum-entity-section-panel" corners>
          <div style={{ padding: '2rem', textAlign: 'center' }}>
            <div className="text-muted font-mono">
              Planet defenses are restricted to the personal owner or corporation CEO.
            </div>
          </div>
        </SectorumPanel>
      </div>
    );
  }

  return (
    <div className="sectorum-planet-tab-content">
      {/* Combat Computer */}
      {citadelLevel >= 2 && (
        <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginBottom: '1rem' }}>
          <SectorumSectionHeader
            eyebrow="CITADEL DEFENSE // LEVEL 2+"
            title="Combat Computer"
            dot
            dotColor="info"
          />
          <div style={{ padding: '1rem' }}>
            <div className="sectorum-section-subheader">
              Set the percentage of planetary fighters that will attack ships entering this sector. 0% keeps all fighters defensive; higher aggression commits more fighters to the attack.
            </div>
            <div className="sectorum-planet-resource-card" style={{ marginBottom: '1rem', display: 'flex', flexDirection: 'column', textAlign: 'center', padding: '1.5rem' }}>
              <div>
                <div className="sectorum-section-header">Combat Computer Aggression</div>
                <div className="font-mono text-muted text-sm" style={{ marginBottom: '1.5rem' }}>
                  Current aggression level: {landedPlanet.combatComputerPct}%
                </div>
              </div>
              <div style={{ display: 'flex', gap: '1rem', justifyContent: 'center', alignItems: 'center' }}>
                <input
                  type="range"
                  min="0"
                  max="100"
                  value={combatPct}
                  onChange={(e) => setCombatPct(parseInt(e.target.value))}
                  style={{ width: '200px' }}
                />
                <span className="font-mono text-bright" style={{ minWidth: '40px' }}>{combatPct}%</span>
                <SectorumButton
                  variant="primary"
                  onClick={handleUpdateCombatComputer}
                  disabled={combatPct === landedPlanet.combatComputerPct}
                  loading={settingCombatComputer}
                >
                  Update Aggression
                </SectorumButton>
              </div>
            </div>
          </div>
        </SectorumPanel>
      )}

      {/* Ion Cannon */}
      {citadelLevel >= 3 && (
        <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginBottom: '1rem' }}>
          <SectorumSectionHeader
            eyebrow="CITADEL DEFENSE // LEVEL 3+"
            title="Ion Cannon Control"
            dot
            dotColor="amber"
          />
          <div style={{ padding: '1rem' }}>
            <div className="sectorum-section-subheader">
              Configure your Ion Cannon arrays. Sector Fire targets ships entering your sector. Ground Fire targets ships attempting to land on the planet. Setting these higher consumes more Planetary Energy per shot.
            </div>
            
            <div className="sectorum-planet-resource-card" style={{ marginBottom: '1rem', display: 'flex', flexDirection: 'column', textAlign: 'center', padding: '1.5rem' }}>
              <div>
                <div className="sectorum-section-header">Ion Cannon Arrays</div>
                <div className="font-mono text-muted text-sm" style={{ marginBottom: '1.5rem' }}>
                  Sector fire chance: {landedPlanet.ionCannonSectorPct}% | Atmospheric fire chance: {landedPlanet.ionCannonGroundPct}%
                </div>
              </div>
              <div style={{ display: 'flex', gap: '2rem', justifyContent: 'center', alignItems: 'center' }}>
                <div style={{ display: 'flex', gap: '1rem', alignItems: 'center' }}>
                  <div className="font-mono text-muted text-sm">SECTOR</div>
                  <input
                    type="range"
                    min="0"
                    max="100"
                    value={ionSectorPct}
                    onChange={(e) => setIonSectorPct(parseInt(e.target.value))}
                    style={{ width: '120px' }}
                  />
                  <span className="font-mono text-bright" style={{ minWidth: '40px' }}>{ionSectorPct}%</span>
                </div>
                <div style={{ display: 'flex', gap: '1rem', alignItems: 'center' }}>
                  <div className="font-mono text-muted text-sm">ATMOSPHERE</div>
                  <input
                    type="range"
                    min="0"
                    max="100"
                    value={ionGroundPct}
                    onChange={(e) => setIonGroundPct(parseInt(e.target.value))}
                    style={{ width: '120px' }}
                  />
                  <span className="font-mono text-bright" style={{ minWidth: '40px' }}>{ionGroundPct}%</span>
                </div>
                <SectorumButton
                  variant="primary"
                  onClick={handleUpdateIonCannon}
                  disabled={ionSectorPct === landedPlanet.ionCannonSectorPct && ionGroundPct === landedPlanet.ionCannonGroundPct}
                  loading={settingIonCannon}
                >
                  Update Arrays
                </SectorumButton>
              </div>
            </div>
          </div>
        </SectorumPanel>
      )}

      {/* Fighter Beacon Deployment */}

    </div>
  );
}
