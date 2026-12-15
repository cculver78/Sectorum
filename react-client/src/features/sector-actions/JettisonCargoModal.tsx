import React, { useState } from 'react';
import { useSectorActionsStore } from '../../stores/useSectorActionsStore';
import { usePlayerStore } from '../../state/stores';
import { currentShipFor, InventoryItem } from '../../models';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { sectorumApi } from '../../api/client';
import { formatEntityKey, formatItemDetails } from '../../utils/formatters';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

export const JettisonCargoModal: React.FC<Props> = ({ isOpen, onClose }) => {
  const player = usePlayerStore(state => state.player);
  const currentShip = player ? currentShipFor(player) : undefined;
  const isDeploying = useSectorActionsStore(state => state.working);
  const jettisonCargo = useSectorActionsStore(state => state.jettisonCargo);

  // We store amounts for each key in local state
  const [amounts, setAmounts] = useState<Record<string, number>>({});

  if (!currentShip) return null;

  const handleAmountChange = (key: string, val: number) => {
    setAmounts(prev => ({ ...prev, [key]: val }));
  };

  const handleJettison = async (name: string, key: string, inventoryId: number, maxAmount: number) => {
    const amt = amounts[key] || 0;
    if (amt <= 0 || amt > maxAmount) return;
    
    if (!window.confirm(`JETTISON ${name.toUpperCase()} (${amt})?`)) return;

    await jettisonCargo(sectorumApi, key, inventoryId, amt);
    
    // reset amount input
    setAmounts(prev => ({ ...prev, [key]: 0 }));
  };

  const renderJettisonRow = (name: string, key: string, inventoryId: number, maxAmount: number, warning?: string) => {
    if (maxAmount <= 0) return null;

    const amt = amounts[key] || 0;

    return (
      <div key={key} style={{ display: 'flex', flexDirection: 'column', gap: '0.5rem', padding: '1rem', backgroundColor: 'rgba(0,0,0,0.4)', border: '1px solid var(--sectorum-border)' }}>
        <div>
          <strong style={{ color: 'var(--sectorum-text-bright)' }}>{name.toUpperCase()}</strong> <span style={{ color: 'var(--sectorum-text-muted)' }}>(MAX: {maxAmount})</span>
          {warning && <div style={{ color: 'var(--sectorum-danger)', fontSize: '0.8rem', marginTop: '0.25rem' }}>{warning}</div>}
        </div>
        
        <div style={{ display: 'flex', alignItems: 'center', gap: '1rem' }}>
          <input 
            type="range" 
            className="sectorum-input"
            style={{ flexGrow: 1 }}
            min="0" 
            max={maxAmount} 
            value={amt}
            onChange={e => handleAmountChange(key, Number(e.target.value))}
          />
          <input 
            type="number" 
            className="sectorum-input text-center" 
            style={{ width: '80px' }}
            min="0" 
            max={maxAmount}
            value={amt}
            onChange={e => handleAmountChange(key, Number(e.target.value))}
          />
        </div>
        
        <div style={{ marginTop: '0.5rem' }}>
          <SectorumButton 
            variant="danger" 
            onClick={() => handleJettison(name, key, inventoryId, maxAmount)}
            disabled={isDeploying || amt <= 0 || amt > maxAmount}
          >
            JETTISON
          </SectorumButton>
        </div>
      </div>
    );
  };

  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="JETTISON CARGO" maxWidth="800px">
      <div style={{ padding: '1rem', maxHeight: '70vh', overflowY: 'auto', display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '1rem' }}>
        {renderJettisonRow('Fuel', 'fuel', 0, currentShip.fuelHolds)}
        {renderJettisonRow('Organics', 'organics', 0, currentShip.organicsHolds)}
        {renderJettisonRow('Equipment', 'equipment', 0, currentShip.equipmentHolds)}
        {renderJettisonRow('Shields', 'shields', 0, currentShip.shields)}
        {renderJettisonRow('Fighters', 'fighters', 0, currentShip.fighters)}
        {renderJettisonRow('Colonists', 'colonists', 0, currentShip.colonistHolds, '(JETTISONING COLONISTS HURTS ALIGNMENT!!!!)')}
        
        {currentShip.inventory.map((inv: InventoryItem) => {
          const formatted = formatItemDetails(inv.itemKey, inv.itemDetails);
          const finalName = formatted.name || formatEntityKey(inv.itemKey);
          return renderJettisonRow(finalName, inv.itemKey, inv.inventoryID, inv.count);
        })}
      </div>
    </SectorumModal>
  );
};
