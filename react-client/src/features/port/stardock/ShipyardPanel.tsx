import React, { useState } from 'react';
import { qualifiesForPityPulseExplorer, usePortStore } from '../../../state/portStore';
import { usePlayerStore } from '../../../state/stores';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import { ShipClassDetailsModal } from './ShipClassDetailsModal';

export const ShipyardPanel: React.FC = () => {
  const { buyingShip, buyShip } = usePortStore();
  const player = usePlayerStore((state) => state.player);
  const shipClasses = usePlayerStore((state) => state.shipClasses);

  const [selectedClass, setSelectedClass] = useState<string | null>(null);

  if (!shipClasses || Object.keys(shipClasses).length === 0) {
    return <div className="sectorum-text-muted">No ship classes available.</div>;
  }

  const selectedClassDetails = selectedClass ? shipClasses[selectedClass] : null;
  const canClaimPityShip = qualifiesForPityPulseExplorer(player);

  return (
    <div className="sectorum-shipyard-panel">
      {canClaimPityShip && (
        <div role="status" style={{ marginBottom: '1rem', padding: '1rem', border: '1px solid var(--sectorum-warning)', borderRadius: '0.25rem' }}>
          <h4 style={{ marginTop: 0 }}>ESCAPE POD RELIEF</h4>
          <p>You qualify for a free Pulse Explorer with 10 holds, 10 fighters, and 10 shields. No credits or trade-in required.</p>
          <SectorumButton
            variant="warning"
            loading={buyingShip}
            disabled={buyingShip}
            onClick={() => void buyShip('pulseexplorer', false, '', true)}
          >
            Claim Free Pulse Explorer
          </SectorumButton>
        </div>
      )}
      <div className="sectorum-stardock-grid sectorum-stardock-grid-three">
        {Object.values(shipClasses).filter((cls) => cls.purchasable).map((cls) => (
          <div key={cls.key} className={`sectorum-stardock-card ${selectedClass === cls.key ? 'active' : ''}`}>
            <h5>{cls.name}</h5>
            <p>{canClaimPityShip && cls.key.toLowerCase() === 'pulseexplorer'
              ? 'Price: FREE'
              : `Base Cost: $${cls.shipBaseCost.toLocaleString()}`}</p>
            <p>Holds: {cls.maxHolds.toLocaleString()} | Shields: {cls.maxShields.toLocaleString()} | Fighters: {cls.maxFighters.toLocaleString()}</p>
            <SectorumButton
              size="sm"
              variant={selectedClass === cls.key ? 'primary' : 'secondary'}
              onClick={() => setSelectedClass(cls.key)}
              disabled={buyingShip}
            >
              Select
            </SectorumButton>
          </div>
        ))}
      </div>

      <ShipClassDetailsModal 
        shipClass={selectedClassDetails} 
        onClose={() => setSelectedClass(null)} 
      />
    </div>
  );
};
