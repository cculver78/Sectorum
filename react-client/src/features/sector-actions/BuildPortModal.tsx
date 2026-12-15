import { useState } from 'react';
import { useSectorActionsStore } from '../../stores/useSectorActionsStore';
import { useSectorStore, usePlayerStore, useGalaxyStore } from '../../state/stores';
import { currentShipFor } from '../../models';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

const PORT_CLASSIFICATION_MAP: Record<number, string> = {
  1: 'SBB', 2: 'BSB', 3: 'BBS', 4: 'SSB', 5: 'SBS', 6: 'BSS', 7: 'SSS', 8: 'BBB',
};

const BUILD_DAYS = [6, 7, 8, 5, 4, 3, 2, 10];

export function BuildPortModal({ isOpen, onClose }: Props) {
  const [startClassification, setStartClassification] = useState(1);
  const [startProductivity, setStartProductivity] = useState(1);
  const [startCreditsSlider, setStartCreditsSlider] = useState(1);
  
  const buildPort = useSectorActionsStore(state => state.buildPort);
  const working = useSectorActionsStore(state => state.working);
  const sector = useSectorStore(state => state.sector);
  const player = usePlayerStore(state => state.player);
  const galaxyId = useGalaxyStore(state => state.activeGalaxyId);
  const galaxy = useGalaxyStore(state => state.galaxies.find(g => g.galaxyID === galaxyId));

  if (!sector || !player || !galaxy) return null;
  const ship = currentShipFor(player);
  if (!ship) return null;

  const classStr = PORT_CLASSIFICATION_MAP[startClassification];
  const startingFuel = classStr[0] === 'B' ? 175 : 250;
  const startingOrganics = classStr[1] === 'B' ? 175 : 250;
  const startingEquipment = classStr[2] === 'B' ? 175 : 250;
  const startCredits = startCreditsSlider * 50;

  const totalBuildCost = 10000 + 
    (startingFuel * galaxy.fuelBasePrice) + 
    (startingOrganics * galaxy.organicsBasePrice) + 
    (startingEquipment * galaxy.equipmentBasePrice) + 
    (startProductivity * 35000) + 
    startCredits;

  const buildDays = BUILD_DAYS[startClassification - 1];
  const canAfford = totalBuildCost <= ship.credits;
  const hasTurns = player.turnsLeft >= galaxy.turnsToBuildPort;

  const handleBuild = async () => {
    const res = await buildPort(sectorumApi, startClassification, startProductivity, startCredits);
    if (res && res.startsWith('SUCCESS')) {
      onClose();
    }
  };

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={onClose}
      title={`BUILD PORT - SECTOR #${sector.sectorNumber}`}
      eyebrow="ENGINEERING"
      maxWidth="800px"
    >
      <div className="sectorum-modal-body" style={{ display: 'flex', flexDirection: 'column', gap: '2rem' }}>
        <div>
          <h4 style={{ marginBottom: '1rem', color: '#888' }}>PORT CLASS (FUEL/ORG/EQUIP)</h4>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(4, 1fr)', gap: '8px' }}>
          {[1,2,3,4,5,6,7,8].map(pc => {
            const cs = PORT_CLASSIFICATION_MAP[pc];
            const f = cs[0] === 'B' ? 175 : 250;
            const o = cs[1] === 'B' ? 175 : 250;
            const e = cs[2] === 'B' ? 175 : 250;
            const fM = cs[0] === 'B' ? 1750 : 2500;
            const oM = cs[1] === 'B' ? 1750 : 2500;
            const eM = cs[2] === 'B' ? 1750 : 2500;
            return (
              <div 
                key={pc} 
                onClick={() => setStartClassification(pc)}
                style={{ 
                  display: 'flex', alignItems: 'center', gap: '10px', 
                  padding: '8px', cursor: 'pointer',
                  background: startClassification === pc ? 'rgba(76, 175, 80, 0.2)' : 'transparent',
                  border: `1px solid ${startClassification === pc ? '#4CAF50' : 'transparent'}`,
                  borderRadius: '4px'
                }}
              >
                <div style={{ flexShrink: 0, width: '16px', height: '16px', border: '2px solid #666', borderRadius: '4px', background: startClassification === pc ? '#4CAF50' : 'transparent' }} />
                <div style={{ color: '#fff', display: 'flex', flexDirection: 'column' }}>
                  <span style={{ fontSize: '14px', fontWeight: 'bold' }}>{cs} Class</span>
                  <span style={{ fontSize: '11px', opacity: 0.7 }}>
                    {f}/{o}/{e}
                    <br />
                    Max {fM.toLocaleString()}/{oM.toLocaleString()}/{eM.toLocaleString()}
                  </span>
                </div>
              </div>
            );
          })}
          </div>
        </div>
        <div>
          <div style={{ display: 'flex', gap: '2rem', marginBottom: '2rem' }}>
            <div style={{ flex: 1 }}>
              <h4 style={{ marginBottom: '1rem', color: '#888' }}>PRODUCTIVITY PCT</h4>
              <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
                <input 
                  type="range" 
                  min="1" max="15" 
                  value={startProductivity} 
                  onChange={e => setStartProductivity(Number(e.target.value))}
                  style={{ flex: 1 }}
                />
                <span style={{ fontSize: '16px', fontWeight: 'bold' }}>{startProductivity}%</span>
              </div>
            </div>

            <div style={{ flex: 1 }}>
              <h4 style={{ marginBottom: '1rem', color: '#888' }}>STARTING CREDITS</h4>
              <div style={{ display: 'flex', alignItems: 'center', gap: '10px' }}>
                <input 
                  type="range" 
                  min="1" max="100" 
                  value={startCreditsSlider} 
                  onChange={e => setStartCreditsSlider(Number(e.target.value))}
                  style={{ flex: 1 }}
                />
                <span style={{ fontSize: '16px', fontWeight: 'bold' }}>${startCredits.toLocaleString()}</span>
              </div>
            </div>
          </div>

          <div style={{ background: '#111', padding: '1rem', border: '1px solid #333', fontSize: '14px', lineHeight: '1.6' }}>
            <div style={{ display: 'flex', justifyContent: 'space-between' }}><span>BASE COST:</span><span>$10,000</span></div>
            <div style={{ display: 'flex', justifyContent: 'space-between' }}><span>STARTING FUEL:</span><span>${(startingFuel * galaxy.fuelBasePrice).toLocaleString()}</span></div>
            <div style={{ display: 'flex', justifyContent: 'space-between' }}><span>STARTING ORGANICS:</span><span>${(startingOrganics * galaxy.organicsBasePrice).toLocaleString()}</span></div>
            <div style={{ display: 'flex', justifyContent: 'space-between' }}><span>STARTING EQUIPMENT:</span><span>${(startingEquipment * galaxy.equipmentBasePrice).toLocaleString()}</span></div>
            <div style={{ display: 'flex', justifyContent: 'space-between' }}><span>PRODUCTIVITY COST:</span><span>${(startProductivity * 35000).toLocaleString()}</span></div>
            <div style={{ display: 'flex', justifyContent: 'space-between' }}><span>START CREDITS:</span><span>${startCredits.toLocaleString()}</span></div>
            <div style={{ display: 'flex', justifyContent: 'space-between' }}><span>BUILD TIME:</span><span>{buildDays} DAYS</span></div>
            <div style={{ display: 'flex', justifyContent: 'space-between' }}><span>TURN COST:</span><span>{galaxy.turnsToBuildPort.toLocaleString()} TURNS</span></div>
            <hr style={{ borderColor: '#333', margin: '10px 0' }} />
            <div style={{ display: 'flex', justifyContent: 'space-between', color: canAfford ? '#4CAF50' : '#f44336', fontWeight: 'bold', fontSize: '16px' }}>
              <span>TOTAL BUILD COST:</span><span>${totalBuildCost.toLocaleString()}</span>
            </div>
          </div>
        </div>
      </div>
      <div className="sectorum-modal-actions" style={{ justifyContent: 'center', marginTop: '1rem' }}>
        <SectorumButton 
          onClick={handleBuild} 
          disabled={!canAfford || !hasTurns || working} 
          variant="primary"
        >
          {working ? 'BUILDING...' : 'BUILD'}
        </SectorumButton>
        <SectorumButton onClick={onClose}>CANCEL</SectorumButton>
      </div>
      {!canAfford && <div style={{ color: '#f44336', textAlign: 'center', marginTop: '10px' }}>NOT ENOUGH CREDITS.</div>}
      {canAfford && !hasTurns && <div style={{ color: '#f44336', textAlign: 'center', marginTop: '10px' }}>NOT ENOUGH TURNS REMAINING.</div>}
    </SectorumModal>
  );
}
