import React from 'react';
import type { InventoryItem, Planet, Ship } from '../../../models';
import {
  getTransferItemCategoryLabel,
  getTransferItemPresentation,
  groupTransferableItems,
  isTransferableInventoryItem,
} from '../../../features/ship/transfer/transferWorkflow';
import { usePlanetStore } from '../../../state/planetStore';
import { SectorumButton } from '../../ui/SectorumButton';

export function PlanetInventoryTransfer({ ship, planet }: { ship: Ship; planet: Planet }) {
  const transferInventory = usePlanetStore(state => state.transferInventory);
  const working = usePlanetStore(state => state.transferringInventory);
  const [shipSource, setShipSource] = React.useState(true);
  const [selected, setSelected] = React.useState<InventoryItem | null>(null);
  const [amount, setAmount] = React.useState(1);
  const sourceName = shipSource ? ship.shipName : planet.planetName;
  const destinationName = shipSource ? planet.planetName : ship.shipName;
  const sourceItems = (shipSource ? ship.inventory : planet.inventory)
    .filter(item => item.count > 0 && isTransferableInventoryItem(item.itemKey));
  const transferGroups = groupTransferableItems(sourceItems);

  const choose = (item: InventoryItem) => {
    setSelected(item);
    setAmount(Math.min(100, item.count));
  };

  return (
    <div className="sectorum-planet-resource-card" style={{ gridColumn: '1 / -1' }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', gap: '1rem', alignItems: 'center' }}>
        <div>
          <h4 className="sectorum-section-title">Stored Inventory</h4>
          <div className="font-mono text-muted text-sm">From {sourceName} to {destinationName}</div>
        </div>
        <SectorumButton size="sm" variant="secondary" disabled={working} onClick={() => { setShipSource(value => !value); setSelected(null); }}>
          Reverse Direction
        </SectorumButton>
      </div>
      <div className="sectorum-transfer-list sectorum-panel sectorum-panel-solid" style={{ marginTop: '1rem' }}>
        {sourceItems.length === 0 && <div className="sectorum-transfer-empty">NO TRANSFERABLE STORED INVENTORY</div>}
        {transferGroups.map(({ category, items }) => (
          <div
            key={category}
            className={`sectorum-transfer-group sectorum-transfer-group-${category}`}
            role="group"
            aria-label={getTransferItemCategoryLabel(category)}
          >
            <div className="sectorum-transfer-group-heading">
              <span>{getTransferItemCategoryLabel(category)}</span>
              <span>{items.length} {items.length === 1 ? 'TYPE' : 'TYPES'}</span>
            </div>
            {items.map(item => {
              const presentation = getTransferItemPresentation(item);
              const isSelected = selected?.itemKey === item.itemKey && selected.inventoryID === item.inventoryID;
              return (
                <button
                  type="button"
                  className={`sectorum-transfer-item sectorum-transfer-item-${category}${isSelected ? ' is-selected' : ''}`}
                  key={`${item.itemKey}-${item.inventoryID}`}
                  aria-pressed={isSelected}
                  onClick={() => choose(item)}
                >
                  <span className="sectorum-transfer-item-type">{getTransferItemCategoryLabel(category)}</span>
                  <span className="sectorum-transfer-item-name">{presentation.name}</span>
                  <span className="sectorum-transfer-item-count">{item.count.toLocaleString()}</span>
                  <span className="sectorum-transfer-item-action">{isSelected ? 'SELECTED' : 'SELECT'}</span>
                </button>
              );
            })}
          </div>
        ))}
      </div>
      {selected && (
        <div className="sectorum-transfer-controls" style={{ marginTop: '1rem' }}>
          <input className="sectorum-input" type="number" min={1} max={Math.min(100, selected.count)} value={amount} aria-label={`${getTransferItemPresentation(selected).name} transfer amount`} onChange={event => setAmount(Number(event.target.value) || 1)} />
          <SectorumButton size="sm" variant="secondary" onClick={() => setAmount(Math.min(100, selected.count))}>MAX 100</SectorumButton>
          <SectorumButton size="sm" variant="primary" disabled={working || amount <= 0 || amount > Math.min(100, selected.count)} onClick={() => void transferInventory(selected.itemKey, amount, shipSource, selected.inventoryID)}>
            Transfer
          </SectorumButton>
        </div>
      )}
    </div>
  );
}
