import React, { useState } from 'react';
import { Ship, InventoryItem } from '../../../models';
import { SectorumModal } from '../../../components/ui/SectorumModal';
import { SectorumButton as Button } from '../../../components/ui/SectorumButton';
import { usePlayerStore } from '../../../state/stores';
import { useTransferStore } from '../../../stores/useTransferStore';
import { sectorumApi } from '../../../api/client';
import { useNoticeStore } from '../../../state/noticeStore';
import { SectorumTabs } from '../../../components/ui/SectorumTabs';
import {
  getTransferableItems,
  getTransferItemCategory,
  getTransferItemCategoryLabel,
  getTransferItemPresentation,
  groupTransferableItems,
  isTransferableInventoryItem,
  transferAllContents,
} from './transferWorkflow';

interface TransferModalProps {
  ship: Ship;
  onClose: () => void;
}

type TransferDirection = 'send' | 'receive';

export const TransferModal: React.FC<TransferModalProps> = ({ ship, onClose }) => {
  const { player } = usePlayerStore();
  const transferStore = useTransferStore();
  const api = sectorumApi;
  const [amount, setAmount] = useState<number | ''>('');
  const [selectedItem, setSelectedItem] = useState<InventoryItem | null>(null);
  const [direction, setDirection] = useState<TransferDirection>('receive');
  
  if (!player) return null;
  const myShip = player.ships[player.currentShipID];
  if (!myShip) return null;

  const transferFromTarget = direction === 'receive';

  const handleTransfer = async () => {
    if (
      !selectedItem ||
      amount === '' ||
      !Number.isInteger(amount) ||
      amount <= 0 ||
      amount > selectedItem.count
    ) return;
    
    const fromShip = transferFromTarget ? ship : myShip;
    const toShip = transferFromTarget ? myShip : ship;
    const result = await transferStore.transferInventory(
      api,
      fromShip.shipID,
      toShip.shipID,
      toShip.owningPlayerID,
      selectedItem.itemKey,
      Number(amount),
      selectedItem.inventoryID
    );

    if (result.success) {
      useNoticeStore.getState().addNotice({ type: 'info', message: `TRANSFERRED ${amount} ${getTransferItemPresentation(selectedItem).name.toUpperCase()}` });
      setAmount('');
      setSelectedItem(null);
    } else {
      useNoticeStore.getState().addNotice({ type: 'danger', message: result.message || 'TRANSFER FAILED' });
    }
  };

  const handleTransferAll = async () => {
    const fromShip = transferFromTarget ? ship : myShip;
    const toShip = transferFromTarget ? myShip : ship;
    const result = await transferAllContents(api, fromShip, toShip);
    if (result.success) {
      useNoticeStore.getState().addNotice({ type: 'info', message: result.message || 'MASS TRANSFER COMPLETE' });
      onClose();
    } else {
      useNoticeStore.getState().addNotice({ type: 'warning', message: result.message || 'MASS TRANSFER PARTIAL OR FAILED' });
    }
  };

  const fromShip = transferFromTarget ? ship : myShip;
  const toShip = transferFromTarget ? myShip : ship;
  const itemsToDisplay = getTransferableItems(fromShip);
  const transferGroups = groupTransferableItems(itemsToDisplay);
  const selectedPresentation = selectedItem ? getTransferItemPresentation(selectedItem) : null;
  const selectedCategory = selectedItem ? getTransferItemCategory(selectedItem) : null;
  const hasHullBoundItems = fromShip.inventory.some(
    (item) => item.count > 0 && !isTransferableInventoryItem(item.itemKey),
  );

  return (
    <SectorumModal isOpen={true} title={`TRANSFER FROM ${fromShip.shipName}`} onClose={onClose}>
      <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem' }}>
        <div className="sectorum-transfer-direction">
          <div className="sectorum-transfer-direction-heading">
            <span className="sectorum-eyebrow">TRANSFER DIRECTION</span>
            <span className="sectorum-transfer-direction-current">
              {fromShip.shipName} <span aria-hidden="true">→</span> {toShip.shipName}
            </span>
          </div>
          <SectorumTabs<TransferDirection>
            variant="pills"
            className="sectorum-transfer-direction-tabs"
            tabs={[
              {
                id: 'send',
                label: 'Send',
                badge: `${myShip.shipName} → ${ship.shipName}`,
                disabled: transferStore.working,
              },
              {
                id: 'receive',
                label: 'Receive',
                badge: `${ship.shipName} → ${myShip.shipName}`,
                disabled: transferStore.working,
              },
            ]}
            activeTab={direction}
            onChange={(nextDirection) => {
              setDirection(nextDirection);
              setSelectedItem(null);
              setAmount('');
            }}
          />
        </div>

        <div className="sectorum-transfer-instruction">
          Select an item below to choose its transfer amount. Source: <strong>{fromShip.shipName}</strong>. Destination: <strong>{toShip.shipName}</strong>.
        </div>

        <div className="sectorum-transfer-list sectorum-panel sectorum-panel-solid" role="group" aria-label="Transferable contents">
          {itemsToDisplay.length === 0 && (
            <div className="sectorum-transfer-empty">NO TRANSFERABLE CONTENTS</div>
          )}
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
              {items.map((item) => {
                const presentation = getTransferItemPresentation(item);
                const isSelected = selectedItem?.itemKey === item.itemKey
                  && selectedItem.inventoryID === item.inventoryID;
                return (
                  <button
                    type="button"
                    key={`${item.itemKey}-${item.inventoryID}`}
                    className={`sectorum-transfer-item sectorum-transfer-item-${category}${isSelected ? ' is-selected' : ''}`}
                    aria-pressed={isSelected}
                    title={`Select ${presentation.name} to choose its transfer amount`}
                    onClick={() => {
                      setSelectedItem(item);
                      setAmount(item.count);
                    }}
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

        {hasHullBoundItems && (
          <div className="sectorum-transfer-note">
            HULL-BOUND SYSTEMS (ESCAPE PODS, SCANNERS, AND DRIVES) REMAIN ON THIS VESSEL.
          </div>
        )}

        {selectedItem && (
          <div className="sectorum-panel sectorum-panel-raised sectorum-transfer-selection">
            <div className="sectorum-transfer-selection-heading">
              <div>
                <div className="sectorum-transfer-selection-label">SELECTED FOR TRANSFER</div>
                <strong>{selectedPresentation?.name}</strong>
              </div>
              <span>
                {selectedCategory && getTransferItemCategoryLabel(selectedCategory)} · Available: {selectedItem.count.toLocaleString()}
              </span>
            </div>
            {selectedPresentation?.description && (
              <p className="sectorum-transfer-selection-description">
                {selectedPresentation.description}
              </p>
            )}
            {selectedPresentation?.power && (
              <p className="sectorum-transfer-selection-description">
                {selectedPresentation.power}
              </p>
            )}
            <div className="sectorum-transfer-controls">
              <input 
                type="number"
                min="1"
                max={selectedItem.count}
                value={amount}
                onChange={(e) => setAmount(Number(e.target.value))}
                className="sectorum-input"
              />
              <Button onClick={() => setAmount(selectedItem.count)}>MAX</Button>
              <Button variant="primary" onClick={handleTransfer} disabled={transferStore.working}>
                TRANSFER
              </Button>
            </div>
          </div>
        )}

        <div className="sectorum-modal-actions" style={{ justifyContent: 'space-between', flexWrap: 'wrap' }}>
          <div style={{ display: 'flex', gap: '0.5rem', flexWrap: 'wrap' }}>
            <Button variant="secondary" onClick={handleTransferAll} disabled={transferStore.working || itemsToDisplay.length === 0}>
              BEAM ALL CONTENTS
            </Button>
          </div>
          <Button variant="secondary" onClick={onClose} disabled={transferStore.working}>
            DONE
          </Button>
        </div>
      </div>
    </SectorumModal>
  );
};
