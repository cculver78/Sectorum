import React, { useEffect, useState, useCallback } from 'react';
import type { PortSummary, Ship } from '../../../models';
import { sectorumApi } from '../../../api/client';
import { usePlayerStore, useSessionStore } from '../../../state/stores';
import { useNoticeStore } from '../../../state/noticeStore';
import { parseJsonPayload } from '../../../api/protocol';
import { SectorumPanel } from '../../../components/ui/SectorumPanel';
import { SectorumCard } from '../../../components/ui/SectorumCard';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import { SectorumBadge } from '../../../components/ui/SectorumBadge';
import { SectorumSectionHeader } from '../../../components/ui/SectorumSectionHeader';
import { SectorumEmptyState } from '../../../components/ui/SectorumEmptyState';
import { isFailureResponse } from '../../../api/protocolCodes';

interface RepoDepotViewProps {
  port: PortSummary;
  ship: Ship;
}

function formatItemDisplayName(itemKey: string): string {
  let name = itemKey;
  if (name.startsWith('item')) {
    name = name.substring(4);
  }
  // Convert camelCase to Space Separated
  return name.replace(/([a-z])([A-Z])/g, '$1 $2').toUpperCase();
}

export const RepoDepotView: React.FC<RepoDepotViewProps> = ({ port, ship }) => {
  const player = usePlayerStore((state) => state.player);
  const reloadPlayer = usePlayerStore((state) => state.load);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const { addNotice } = useNoticeStore();

  const [repoStock, setRepoStock] = useState<Record<string, number>>({});
  const [loading, setLoading] = useState<boolean>(true);
  const [busyItem, setBusyItem] = useState<string | null>(null);
  const [selectedItemKey, setSelectedItemKey] = useState<string | null>(null);
  const [buyQuantity, setBuyQuantity] = useState<number>(1);

  const loadRepoStock = useCallback(async () => {


    if (!player || !sessionGuid) return;
    setLoading(true);
    try {
      const res = await sectorumApi.port.getRepoItems(player.galaxyID, sessionGuid);
      if (res && !isFailureResponse(res)) {
        const parsed = parseJsonPayload<Record<string, number>>(res);
        if (parsed && typeof parsed === 'object') {
          setRepoStock(parsed);
        }
      }
    } catch (e) {
      console.error('Failed to load repo items', e);
    } finally {
      setLoading(false);
    }
  }, [player, sessionGuid]);

  useEffect(() => {
    void loadRepoStock();
  }, [loadRepoStock]);

  const getItemMarketPrice = (itemKey: string): number => {
    // Default fallback baseline equipment prices
    const itemDefaults: Record<string, number> = {
      itemtranswarpdrive: 50000,
      itemgenesistorpedo: 1000000,
      itemcombatdrone: 15000,
      itemsentrymine: 5000,
      itemtrackingmine: 10000,
      itemplanetprobe: 5000,
      itemescapepod: 10000,
      itemwormdrive: 250000,
      itemlongrangescan: 100000,
      itemnebularprism: 500000,
      itemquantumanalyzer: 750000,
    };
    return itemDefaults[itemKey.toLowerCase()] || 20000;
  };

  const handleBuy = async (itemKey: string, quantity: number, repoPrice: number) => {
    if (!player || !sessionGuid || busyItem) return;

    const totalPrice = repoPrice * quantity;
    if (ship.credits < totalPrice) {
      addNotice({ type: 'warning', title: 'INSUFFICIENT FUNDS', message: 'Not enough credits for this purchase.' });
      return;
    }

    setBusyItem(itemKey);
    try {
      const res = await sectorumApi.port.buyRepoItem(
        player.galaxyID,
        ship.shipID,
        ship.currentSectorNumber,
        port.portID,
        itemKey,
        quantity,
        sessionGuid,
      );

      if (res === 'INCORRECTPRICE') {
        addNotice({ type: 'danger', title: 'TRANSACTION REJECTED', message: 'Price verification error from depot.' });
      } else if (res === 'INVALID_ITEM_FOR_CLASS') {
        addNotice({ type: 'warning', title: 'INCOMPATIBLE VESSEL', message: 'This item is not permitted on this ship class.' });
      } else if (res === 'NOTENOUGHCREDITS') {
        addNotice({ type: 'warning', title: 'INSUFFICIENT FUNDS', message: 'Not enough credits to buy item.' });
      } else if (res === 'MAXITEMSREACHED') {
        addNotice({ type: 'warning', title: 'CAPACITY REACHED', message: 'Your ship cannot carry any more of this item.' });
      } else if (res === 'ITEMOUTOFSTOCK') {
        addNotice({ type: 'warning', title: 'OUT OF STOCK', message: 'This item has just sold out.' });
      } else if (res && !isFailureResponse(res) && !res.startsWith('DB')) {
        addNotice({
          type: 'success',
          title: 'PURCHASE COMPLETED',
          message: `Purchased ${quantity}x ${formatItemDisplayName(itemKey)} at Lenny's 25% discount!`,
        });
        setSelectedItemKey(null);
        await reloadPlayer(player.galaxyID);
        await loadRepoStock();
      } else {
        addNotice({ type: 'danger', title: 'PURCHASE FAILED', message: 'Unable to purchase item from Repo Depot.' });
      }
    } catch (e) {
      console.error(e);
      addNotice({ type: 'danger', title: 'ERROR', message: 'Network communication error.' });
    } finally {
      setBusyItem(null);
    }
  };

  const availableItems = Object.entries(repoStock).filter(([, count]) => count > 0);

  let content;
  if (loading) {
    content = (
      <div className="font-mono text-muted" style={{ padding: '2rem 0', textAlign: 'center' }}>
        SCANNING SEIZED INVENTORY...
      </div>
    );
  } else if (availableItems.length === 0) {
    content = (
      <SectorumEmptyState
        title="NO REPO STOCK AVAILABLE"
        description="Lenny's inventory is currently cleared out. Check back later after the next repossession cycle."
      />
    );
  } else {
    content = (
      <div className="sectorum-commodities-grid">
        {availableItems.map(([itemKey, stockCount]) => {
          const marketPrice = getItemMarketPrice(itemKey);
          const repoPrice = Math.floor(marketPrice * 0.75);
          const isSelected = selectedItemKey === itemKey;
          const isBusy = busyItem === itemKey;
          const displayName = formatItemDisplayName(itemKey);

          // Calculate carrying limits
          const currentCarried = ship.inventory
            .filter((inv) => inv.itemKey.toLowerCase() === itemKey.toLowerCase())
            .reduce((acc, inv) => acc + inv.count, 0);

          const canAfford = ship.credits >= repoPrice;

          return (
            <SectorumCard
              key={itemKey}
              className={`sectorum-commodity-card ${isSelected ? 'sectorum-card-active' : ''}`}
            >
              <div className="sectorum-commodity-header">
                <div>
                  <h4 className="sectorum-entity-title">{displayName}</h4>
                  <p className="sectorum-entity-subtitle font-mono">
                    In Stock: <strong>{stockCount}</strong> | On Ship: <strong>{currentCarried}</strong>
                  </p>
                </div>
                <div style={{ textAlign: 'right' }}>
                  <SectorumBadge variant="success" size="sm">
                    ${repoPrice.toLocaleString()} (-25%)
                  </SectorumBadge>
                  <div className="font-mono text-dim" style={{ fontSize: '0.7rem', marginTop: '0.2rem' }}>
                    Orig: ${marketPrice.toLocaleString()}
                  </div>
                </div>
              </div>

              <div className="sectorum-commodity-actions">
                {isSelected ? (
                  <div style={{ width: '100%', marginTop: '0.5rem' }}>
                    <div style={{ display: 'flex', gap: '0.5rem', alignItems: 'center', marginBottom: '0.5rem' }}>
                      <label htmlFor={`repo-qty-${itemKey}`} className="font-mono text-muted" style={{ fontSize: '0.75rem' }}>
                        QTY:
                      </label>
                      <input
                        id={`repo-qty-${itemKey}`}
                        type="number"
                        min={1}
                        max={stockCount}
                        className="sectorum-input font-mono"
                        value={buyQuantity}
                        onChange={(e) =>
                          setBuyQuantity(Math.min(stockCount, Math.max(1, Number(e.target.value) || 1)))
                        }
                        style={{ width: '70px', padding: '0.25rem 0.5rem' }}
                      />
                      <span className="font-mono text-amber" style={{ fontSize: '0.8rem', marginLeft: 'auto' }}>
                        Total: ${(repoPrice * buyQuantity).toLocaleString()}
                      </span>
                    </div>

                    <div style={{ display: 'flex', gap: '0.5rem' }}>
                      <SectorumButton
                        variant="primary"
                        size="sm"
                        disabled={isBusy || ship.credits < repoPrice * buyQuantity}
                        loading={isBusy}
                        onClick={() => void handleBuy(itemKey, buyQuantity, repoPrice)}
                      >
                        Confirm Buy
                      </SectorumButton>
                      <SectorumButton
                        variant="quiet"
                        size="sm"
                        disabled={isBusy}
                        onClick={() => setSelectedItemKey(null)}
                      >
                        Cancel
                      </SectorumButton>
                    </div>
                  </div>
                ) : (
                  <SectorumButton
                    variant="primary"
                    size="sm"
                    disabled={!canAfford || stockCount <= 0}
                    onClick={() => {
                      setSelectedItemKey(itemKey);
                      setBuyQuantity(1);
                    }}
                  >
                    {!canAfford ? 'Need Credits' : 'Buy Seized Item'}
                  </SectorumButton>
                )}
              </div>
            </SectorumCard>
          );
        })}
      </div>
    );
  }

  return (
    <div className="sectorum-repo-depot-root">
      <SectorumPanel className="sectorum-entity-section-panel" corners>
        <SectorumSectionHeader
          eyebrow="REPOSSESSION DISPOSAL // 25% OFF MARKET VALUE"
          title="LENNY'S REPO DEPOT"
          dot
          dotColor="amber"
        />

        <p className="font-mono text-muted" style={{ margin: '0.5rem 0 1.25rem 0' }}>
          "Get 'em while they're... slightly used! Deadbeats stay deadbeating like it's a subscription service."
        </p>

        {content}
      </SectorumPanel>
    </div>
  );
};
