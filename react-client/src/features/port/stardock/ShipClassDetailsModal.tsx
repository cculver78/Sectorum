import React, { useState } from 'react';
import type { ShipClass } from '../../../models';
import { SectorumModal } from '../../../components/ui/SectorumModal';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import { qualifiesForPityPulseExplorer, usePortStore } from '../../../state/portStore';
import { usePlayerStore } from '../../../state/stores';
import { SHIP_DESCRIPTIONS } from '../utils/shipDescriptions';
import { shipImageUrl } from '../../../components/game/ShipStatsModal';

export interface ShipClassDetailsModalProps {
  shipClass: ShipClass | null;
  onClose: () => void;
}

export const ShipClassDetailsModal: React.FC<ShipClassDetailsModalProps> = ({ shipClass, onClose }) => {
  const { buyShip, buyingShip } = usePortStore();
  const player = usePlayerStore((state) => state.player);
  const [withTradeIn, setWithTradeIn] = useState(false);
  const [transferItems, setTransferItems] = useState(true);

  if (!shipClass) return null;

  const handlePurchase = async () => {
    if (withTradeIn && !window.confirm(
      'Trade in your current vessel and complete this purchase? The trade-in permanently surrenders your current ship.'
    )) {
      return;
    }
    const success = await buyShip(shipClass.key, withTradeIn, '', transferItems);
    if (success) {
      onClose();
    }
  };

  const desc = SHIP_DESCRIPTIONS[shipClass.key.toLowerCase()] || 'No description available for this vessel.';
  const imgSrc = shipImageUrl(shipClass.key);
  const isPityPulseExplorer = shipClass.key.toLowerCase() === 'pulseexplorer'
    && qualifiesForPityPulseExplorer(player);

  return (
    <SectorumModal isOpen={!!shipClass} onClose={onClose} title={shipClass.name} maxWidth="800px">
      <div style={{ display: 'flex', flexDirection: 'column', gap: '1.5rem', padding: '1rem', color: '#ccc' }}>
        
        {/* Top Header Section */}
        <div style={{ display: 'flex', gap: '2rem', alignItems: 'flex-start' }}>
          
          <div style={{ flex: '1' }}>
            {/* Costs Section */}
            <div style={{ marginBottom: '1.5rem' }}>
              <h6 style={{ color: '#0dcaf0', marginBottom: '0.5rem', letterSpacing: '1px' }}>SHIP COSTS:</h6>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '0.25rem 1rem', fontSize: '0.85rem' }}>
                <div><strong style={{ color: '#fff' }}>{isPityPulseExplorer ? 'Your recovery price:' : 'Base Cost:'}</strong> {isPityPulseExplorer ? 'FREE' : shipClass.shipBaseCost.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Computer Cost:</strong> {shipClass.computerCost.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Hull Cost:</strong> {shipClass.shipHullCost.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Base Hold Cost:</strong> {shipClass.basicHoldCost.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Main Drive Cost:</strong> {shipClass.mainDriveCost.toLocaleString()}</div>
              </div>
            </div>

            {/* Capabilities Section */}
            <div>
              <h6 style={{ color: '#0dcaf0', marginBottom: '0.5rem', letterSpacing: '1px' }}>CAPABILITIES:</h6>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '0.25rem 1rem', fontSize: '0.85rem' }}>
                <div><strong style={{ color: '#fff' }}>Initial Holds:</strong> {shipClass.minHolds.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Maximum Holds:</strong> {shipClass.maxHolds.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Max Fighters:</strong> {shipClass.maxFighters.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Max Figs Per Attack:</strong> {shipClass.maxFightersPerAttack.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Offensive Odds:</strong> {shipClass.offensiveOdds}:1</div>
                <div><strong style={{ color: '#fff' }}>Defensive Odds:</strong> {shipClass.offensiveOdds}:1</div>
                <div><strong style={{ color: '#fff' }}>Maximum Shields:</strong> {shipClass.maxShields.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Photon Missiles:</strong> {shipClass.photonMissiles ? 'Yes' : 'No'}</div>
                <div><strong style={{ color: '#fff' }}>Mine Max:</strong> {shipClass.maxMines.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Beacon Max:</strong> {shipClass.maxMarkerBeacons.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Long Range Scan:</strong> {shipClass.longRangeScan ? 'Yes' : 'No'}</div>
                <div><strong style={{ color: '#fff' }}>Worm Drive:</strong> {shipClass.wormDrive ? 'Yes' : 'No'}</div>
                <div><strong style={{ color: '#fff' }}>Planet Scanner:</strong> {shipClass.planetScanner ? 'Yes' : 'No'}</div>
                <div><strong style={{ color: '#fff' }}>Transport Range:</strong> {shipClass.maxTransporterRange.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Bloom Max:</strong> {shipClass.maxBloomMissiles.toLocaleString()}</div>
                <div><strong style={{ color: '#fff' }}>Escape Pod:</strong> {shipClass.defaultEscapePod ? 'Yes' : 'No'}</div>
                <div><strong style={{ color: '#fff' }}>Stealth Capable:</strong> {shipClass.stealthCapable ? 'Yes' : 'No'}</div>
                <div><strong style={{ color: '#fff' }}>Turns Per Warp:</strong> {shipClass.turnsPerWarp.toLocaleString()}</div>
              </div>
            </div>
          </div>

          <div style={{ 
            width: '240px', 
            height: '240px', 
            borderRadius: '8px', 
            overflow: 'hidden',
            border: '2px solid rgba(13, 202, 240, 0.3)',
            boxShadow: '0 0 20px rgba(13, 202, 240, 0.1)',
            flexShrink: 0
          }}>
            <img 
              src={imgSrc} 
              alt={shipClass.name} 
              style={{ width: '100%', height: '100%', objectFit: 'cover' }}
              onError={(e) => {
                if (e.currentTarget.src.includes('/assets/images/ships/ship.png')) return;
                e.currentTarget.src = '/assets/images/ships/ship.png';
              }} 
            />
          </div>

        </div>

        {/* Description Section */}
        <div style={{ 
          background: 'rgba(0, 0, 0, 0.3)', 
          border: '1px solid rgba(255, 255, 255, 0.1)', 
          padding: '1rem', 
          borderRadius: '6px',
          fontSize: '0.9rem',
          lineHeight: '1.5'
        }}>
          {desc}
        </div>

        {/* Purchase Options */}
        <div style={{ 
          display: 'flex', 
          justifyContent: 'space-between', 
          alignItems: 'center', 
          background: 'rgba(13, 202, 240, 0.05)', 
          padding: '1rem', 
          borderRadius: '6px',
          border: '1px solid rgba(13, 202, 240, 0.2)'
        }}>
          <div style={{ display: 'flex', flexDirection: 'column', gap: '0.5rem' }}>
            <label style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', cursor: 'pointer' }}>
              <input type="checkbox" checked={withTradeIn} onChange={(e) => setWithTradeIn(e.target.checked)} disabled={buyingShip} />
              Trade in current ship
            </label>
            <label style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', cursor: 'pointer' }}>
              <input type="checkbox" checked={transferItems} onChange={(e) => setTransferItems(e.target.checked)} disabled={buyingShip} />
              Transfer inventory and equipment
            </label>
          </div>
          <div style={{ display: 'flex', gap: '1rem' }}>
            <SectorumButton variant="secondary" onClick={onClose} disabled={buyingShip}>
              Cancel
            </SectorumButton>
            <SectorumButton variant="primary" onClick={handlePurchase} disabled={buyingShip}>
              {buyingShip ? 'Purchasing...' : 'Purchase Ship'}
            </SectorumButton>
          </div>
        </div>

      </div>
    </SectorumModal>
  );
};
