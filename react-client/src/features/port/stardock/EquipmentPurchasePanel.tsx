import React, { useEffect, useState } from 'react';
import { usePortStore } from '../../../state/portStore';
import { SectorumButton } from '../../../components/ui/SectorumButton';

interface EquipmentPurchasePanelProps {
  itemKey: string;
  name: string;
  description: string;
  maxAmount?: number;
  hasHardLimit?: boolean;
  purchaseLimit?: number;
  supported?: boolean;
  purchaseAllowed?: boolean;
  disabledReason?: string;
  currentAmount?: number;
  inventoryAmount?: number;
  inventoryID?: number;
  price: number;
  playerCredits: number;
}

export const EquipmentPurchasePanel: React.FC<EquipmentPurchasePanelProps> = ({
  itemKey,
  name,
  description,
  maxAmount = 1,
  hasHardLimit = true,
  purchaseLimit,
  supported = true,
  purchaseAllowed = true,
  disabledReason,
  currentAmount = 0,
  inventoryAmount,
  inventoryID = 0,
  price,
  playerCredits,
}) => {
  const { buyInventoryItem, sellInventoryItem, submittingTrade } = usePortStore();
  const [amount, setAmount] = useState<number>(1);

  const ownedAmount = Math.max(0, Math.floor(currentAmount));
  const saleAmount = Math.max(0, Math.floor(inventoryAmount ?? currentAmount));
  const hardInventoryLimit = hasHardLimit ? Math.max(0, Math.floor(maxAmount)) : null;
  const maxPurchasePerRequest = Math.max(1, Math.floor(purchaseLimit ?? maxAmount));
  const isNotSupported = !supported || (hasHardLimit && maxAmount === 0);
  const remainingCapacity = hardInventoryLimit === null
    ? maxPurchasePerRequest
    : Math.max(0, hardInventoryLimit - ownedAmount);
  const maxPurchaseAmount = isNotSupported || !purchaseAllowed || price <= 0
    ? 0
    : Math.min(maxPurchasePerRequest, remainingCapacity);
  const isMaxedOut = !isNotSupported && purchaseAllowed && hardInventoryLimit !== null && remainingCapacity <= 0;
  const maxInputAmount = Math.max(1, saleAmount, maxPurchaseAmount);
  const canAfford = price > 0 && playerCredits >= price * amount;
  const salePrice = Math.floor(price / 2);
  const canSell = inventoryID > 0 && saleAmount > 0;

  useEffect(() => {
    setAmount((currentAmountValue) => Math.min(Math.max(1, currentAmountValue), maxInputAmount));
  }, [maxInputAmount]);

  const handlePurchase = () => {
    if (isNotSupported || !purchaseAllowed || isMaxedOut || amount > maxPurchaseAmount || !canAfford) return;
    void buyInventoryItem(itemKey, amount);
  };

  const handleSale = () => {
    if (!canSell || amount <= 0 || amount > saleAmount) return;
    void sellInventoryItem(inventoryID, name, amount, salePrice);
  };

  const statusText = isNotSupported
    ? 'Not Supported'
    : hardInventoryLimit === null
      ? `Owned: ${ownedAmount.toLocaleString()} / No hard cap`
      : `Owned: ${ownedAmount.toLocaleString()} / ${hardInventoryLimit.toLocaleString()}`;
  const purchaseTitle = disabledReason
    || (isMaxedOut ? 'You have the maximum amount of this item.' : !canAfford ? 'You cannot afford this item.' : '');

  return (
    <div className={`sectorum-stardock-card ${isNotSupported ? 'disabled' : ''}`} style={{ opacity: isNotSupported && !canSell ? 0.6 : 1 }}>
        <h5>{name}</h5>
        <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '0.5rem' }}>
          <span className="sectorum-stardock-price">${(price * amount).toLocaleString()}</span>
          <span className={isNotSupported ? 'sectorum-text-danger' : 'sectorum-text-muted'} style={{ fontSize: '0.85rem' }}>{statusText}</span>
        </div>
        <p>{description}</p>
        {disabledReason && isNotSupported && (
          <p className="sectorum-text-danger" style={{ fontSize: '0.8rem', marginBottom: '0.75rem' }}>{disabledReason}</p>
        )}
        {disabledReason && !isNotSupported && (
          <p className="sectorum-text-muted" style={{ fontSize: '0.8rem', marginBottom: '0.75rem' }}>{disabledReason}</p>
        )}
        <div className="sectorum-stardock-actions">
          <input
            type="number"
            className="sectorum-form-control sectorum-stardock-quantity"
            value={amount}
            min={1}
            max={maxInputAmount}
            onChange={(e) => setAmount(Math.min(maxInputAmount, Math.max(1, Number(e.target.value) || 1)))}
            disabled={submittingTrade || (!canSell && (isNotSupported || !purchaseAllowed || isMaxedOut || maxPurchaseAmount <= 0))}
          />
          <span title={purchaseTitle}>
            <button
              className="sectorum-btn sectorum-btn-primary"
              onClick={handlePurchase}
              disabled={submittingTrade || amount <= 0 || amount > maxPurchaseAmount || !canAfford || isNotSupported || !purchaseAllowed || isMaxedOut}
              style={isNotSupported || !purchaseAllowed || isMaxedOut || !canAfford ? { pointerEvents: 'none' } : undefined}
            >
              {submittingTrade ? 'Purchasing...' : 'Purchase'}
            </button>
          </span>
          {canSell && (
            <SectorumButton
              size="md"
              variant="secondary"
              onClick={handleSale}
              disabled={submittingTrade || amount <= 0 || amount > saleAmount}
            >
              {submittingTrade ? 'Processing...' : `Sell (${salePrice.toLocaleString()} ea)`}
            </SectorumButton>
          )}
        </div>
    </div>
  );
};
