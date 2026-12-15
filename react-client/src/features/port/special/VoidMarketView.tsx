import React, { useEffect, useState, useCallback } from 'react';
import type { PortSummary, Ship, VoidMarketData, VoidMarketListing } from '../../../models';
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

const VOID_MARKET_ALIGNMENT_THRESHOLD = -100;
const VOID_MARKET_TIP_FEE = 1000;
const VOID_MARKET_MIN_PRICE = 500;
const VOID_MARKET_MAX_PRICE = 250000;
const VOID_MARKET_TIP_MAX_LENGTH = 250;

interface VoidMarketViewProps {
  port: PortSummary;
  ship: Ship;
  onDisembark: () => Promise<unknown> | void;
}


export const VoidMarketView: React.FC<VoidMarketViewProps> = ({ port, ship, onDisembark }) => {
  const player = usePlayerStore((state) => state.player);
  const reloadPlayer = usePlayerStore((state) => state.load);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const { addNotice } = useNoticeStore();

  const [activeTab, setActiveTab] = useState<'listings' | 'create' | 'payouts' | 'tips'>('listings');
  const [marketData, setMarketData] = useState<VoidMarketData | null>(null);
  const [loading, setLoading] = useState<boolean>(true);
  const [busyAction, setBusyAction] = useState<string | null>(null);

  // Create Listing State
  const [selectedInventoryId, setSelectedInventoryId] = useState<number>(0);
  const [listingQuantity, setListingQuantity] = useState<number>(1);
  const [listingPrice, setListingPrice] = useState<number>(1000);

  // Tip State
  const [tipMessage, setTipMessage] = useState<string>('');
  const [isAnonymousTip, setIsAnonymousTip] = useState<boolean>(true);

  const isEvilEnough = player && player.alignment <= VOID_MARKET_ALIGNMENT_THRESHOLD;

  const loadMarketData = useCallback(async () => {
    if (!player || !sessionGuid || !isEvilEnough) {
      setLoading(false);
      return;
    }
    setLoading(true);
    try {
      const res = await sectorumApi.port.voidMarketGetData(
        player.galaxyID,
        ship.shipID,
        ship.currentSectorNumber,
        sessionGuid,
      );

      if (res === 'WRONG_FREQUENCY') {
        setMarketData(null);
      } else if (res && !isFailureResponse(res) && !res.startsWith('ERROR')) {
        const parsed = parseJsonPayload<VoidMarketData>(res);
        if (parsed) {
          setMarketData({
            listings: parsed.listings || [],
            payouts: parsed.payouts || [],
            tips: parsed.tips || [],
            feeRate: parsed.feeRate ?? 0.15,
          });
        }
      }
    } catch (e) {
      console.error('Failed to load void market data', e);
    } finally {
      setLoading(false);
    }
  }, [player, sessionGuid, isEvilEnough, ship.shipID, ship.currentSectorNumber]);

  useEffect(() => {
    void loadMarketData();
  }, [loadMarketData]);

  // Turn away cleanhands captain
  if (!isEvilEnough) {
    return (
      <SectorumPanel className="sectorum-entity-section-panel" corners>
        <SectorumEmptyState
          title="WRONG FREQUENCY"
          description="A burst of static rolls across your comms: 'Wrong frequency, cleanhands. Move along.'"
          actionLabel="Disembark Port"
          onAction={() => void onDisembark()}
        />
      </SectorumPanel>
    );
  }

  // Handle purchasing listing
  const handlePurchaseListing = async (listing: VoidMarketListing) => {
    if (!player || !sessionGuid || busyAction) return;
    if (ship.credits < listing.priceCredits) {
      addNotice({ type: 'warning', title: 'INSUFFICIENT FUNDS', message: 'You do not have enough credits.' });
      return;
    }

    setBusyAction(`buy-${listing.listingID}`);
    try {
      const res = await sectorumApi.port.voidMarketPurchaseListing(
        player.galaxyID,
        ship.shipID,
        ship.currentSectorNumber,
        listing.listingID,
        sessionGuid,
      );

      if (res === '1' || res === 'SUCCESS') {
        addNotice({
          type: 'success',
          title: 'PURCHASE SUCCESSFUL',
          message: `Acquired ${listing.quantity}x ${listing.itemName} for $${listing.priceCredits.toLocaleString()} credits.`,
        });
        await reloadPlayer(player.galaxyID);
        await loadMarketData();
      } else if (res === 'CANNOT_BUY_OWN') {
        addNotice({ type: 'danger', title: 'TRANSACTION REJECTED', message: 'You cannot purchase your own listing.' });
      } else if (res === 'NOTENOUGHCREDITS') {
        addNotice({ type: 'warning', title: 'INSUFFICIENT FUNDS', message: 'Not enough credits to complete purchase.' });
      } else {
        addNotice({ type: 'danger', title: 'PURCHASE FAILED', message: 'Unable to purchase listing.' });
      }
    } catch (e) {
      console.error(e);
      addNotice({ type: 'danger', title: 'ERROR', message: 'Communication error with Void Market.' });
    } finally {
      setBusyAction(null);
    }
  };

  // Handle creating listing
  const handleCreateListing = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!player || !sessionGuid || busyAction || !selectedInventoryId) return;

    if (listingPrice < VOID_MARKET_MIN_PRICE || listingPrice > VOID_MARKET_MAX_PRICE) {
      addNotice({
        type: 'warning',
        title: 'INVALID PRICE',
        message: `Listing price must be between $${VOID_MARKET_MIN_PRICE.toLocaleString()} and $${VOID_MARKET_MAX_PRICE.toLocaleString()} credits.`,
      });
      return;
    }

    setBusyAction('create-listing');
    try {
      const res = await sectorumApi.port.voidMarketCreateListing(
        player.galaxyID,
        ship.shipID,
        ship.currentSectorNumber,
        selectedInventoryId,
        listingQuantity,
        listingPrice,
        sessionGuid,
      );

      if (res === '1' || res === 'SUCCESS') {
        addNotice({
          type: 'success',
          title: 'LISTING CREATED',
          message: `Listed item for $${listingPrice.toLocaleString()} credits on the Void Market.`,
        });
        setSelectedInventoryId(0);
        setListingQuantity(1);
        await reloadPlayer(player.galaxyID);
        await loadMarketData();
        setActiveTab('listings');
      } else {
        addNotice({ type: 'danger', title: 'CREATION FAILED', message: 'Unable to create marketplace listing.' });
      }
    } catch (e) {
      console.error(e);
      addNotice({ type: 'danger', title: 'ERROR', message: 'Communication error with Void Market.' });
    } finally {
      setBusyAction(null);
    }
  };

  // Handle collecting payouts
  const handleCollectPayouts = async () => {
    if (!player || !sessionGuid || busyAction) return;

    setBusyAction('collect-payouts');
    try {
      const res = await sectorumApi.port.voidMarketCollectPayouts(
        player.galaxyID,
        ship.shipID,
        ship.currentSectorNumber,
        sessionGuid,
      );

      if (res.startsWith('1|') || res.startsWith('SUCCESS|')) {
        const amount = res.split('|')[1] || '0';
        addNotice({
          type: 'success',
          title: 'PAYOUTS COLLECTED',
          message: `Collected $${Number(amount).toLocaleString()} credits in Void Market payouts!`,
        });
        await reloadPlayer(player.galaxyID);
        await loadMarketData();
      } else {
        addNotice({ type: 'info', title: 'NO PAYOUTS', message: 'No pending payouts to collect.' });
      }
    } catch (e) {
      console.error(e);
      addNotice({ type: 'danger', title: 'ERROR', message: 'Failed to collect payouts.' });
    } finally {
      setBusyAction(null);
    }
  };

  // Handle leaving tip
  const handleLeaveTip = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!player || !sessionGuid || busyAction || !tipMessage.trim()) return;

    if (ship.credits < VOID_MARKET_TIP_FEE) {
      addNotice({
        type: 'warning',
        title: 'INSUFFICIENT CREDITS',
        message: `Posting a rumor requires the $${VOID_MARKET_TIP_FEE.toLocaleString()} informant fee.`,
      });
      return;
    }

    setBusyAction('leave-tip');
    try {
      const res = await sectorumApi.port.voidMarketLeaveTip(
        player.galaxyID,
        ship.shipID,
        ship.currentSectorNumber,
        tipMessage.trim().slice(0, VOID_MARKET_TIP_MAX_LENGTH),
        isAnonymousTip,
        sessionGuid,
      );

      if (res === '1' || res === 'SUCCESS') {
        addNotice({
          type: 'success',
          title: 'RUMOR PLANTED',
          message: 'Your tip has been pinned to the Smuggler rumor board.',
        });
        setTipMessage('');
        await reloadPlayer(player.galaxyID);
        await loadMarketData();
      } else if (res === 'NOTENOUGHCREDITS') {
        addNotice({ type: 'warning', title: 'INSUFFICIENT CREDITS', message: 'Not enough credits for informant fee.' });
      } else {
        addNotice({ type: 'danger', title: 'POSTING FAILED', message: 'Unable to submit rumor.' });
      }
    } catch (e) {
      console.error(e);
      addNotice({ type: 'danger', title: 'ERROR', message: 'Failed to post rumor.' });
    } finally {
      setBusyAction(null);
    }
  };

  const selectedInventoryItem = ship.inventory.find((i) => i.inventoryID === selectedInventoryId);
  const totalPayout = marketData?.payouts.reduce((acc, p) => acc + p.netPayoutCredits, 0) || 0;

  return (
    <div className="sectorum-void-market-root">
      <SectorumPanel className="sectorum-entity-section-panel" corners>
        <SectorumSectionHeader
          eyebrow="BLACK MARKET // UNDERGROUND NETWORK"
          title={`${port.portName.toUpperCase()} — SMUGGLER'S DEN`}
          dot
          dotColor="amber"
        />


        <div className="sectorum-comms-header" style={{ marginTop: '0.75rem' }}>
          <ul className="sectorum-tabs" aria-label="Void Market facilities">
            <li>
              <button
                className={`sectorum-tab-btn ${activeTab === 'listings' ? 'active' : ''}`}
                onClick={() => setActiveTab('listings')}
              >
                Market Offers
                {marketData && marketData.listings.length > 0 && (
                  <span className="sectorum-tab-badge">{marketData.listings.length}</span>
                )}
              </button>
            </li>
            <li>
              <button
                className={`sectorum-tab-btn ${activeTab === 'create' ? 'active' : ''}`}
                onClick={() => setActiveTab('create')}
              >
                List Item
              </button>
            </li>
            <li>
              <button
                className={`sectorum-tab-btn ${activeTab === 'payouts' ? 'active' : ''}`}
                onClick={() => setActiveTab('payouts')}
              >
                Pending Payouts
                {totalPayout > 0 && (
                  <span className="sectorum-tab-badge">${totalPayout.toLocaleString()}</span>
                )}
              </button>
            </li>
            <li>
              <button
                className={`sectorum-tab-btn ${activeTab === 'tips' ? 'active' : ''}`}
                onClick={() => setActiveTab('tips')}
              >
                Rumor Board
              </button>
            </li>
          </ul>
        </div>

        {loading ? (
          <div className="font-mono text-muted" style={{ padding: '2rem 0', textAlign: 'center' }}>
            CONNECTING TO UNDERGROUND NETWORK...
          </div>
        ) : (
          <div style={{ marginTop: '1.25rem' }}>
            {/* Tab: Market Listings */}
            {activeTab === 'listings' && (
              <div>
                {!marketData || marketData.listings.length === 0 ? (
                  <SectorumEmptyState
                    title="NO ACTIVE LISTINGS"
                    description="No black market offerings currently posted in this sector. Check back or list items from your ship cargo."
                    actionLabel="List Cargo for Sale"
                    onAction={() => setActiveTab('create')}
                  />
                ) : (
                  <div className="sectorum-commodities-grid">
                    {marketData.listings.map((listing) => {
                      const isOwn = listing.sellerID === player?.playerID;
                      const canAfford = ship.credits >= listing.priceCredits;
                      const isBusy = busyAction === `buy-${listing.listingID}`;

                      let badgeVariant: 'muted' | 'warning' | 'danger' | 'success' | 'info' = 'danger';
                      if (isOwn) badgeVariant = 'muted';
                      else if (canAfford) badgeVariant = 'warning';

                      let buttonLabel = 'Purchase Offer';
                      if (isOwn) buttonLabel = 'Your Listing';
                      else if (!canAfford) buttonLabel = 'Need Credits';

                      return (
                        <SectorumCard key={listing.listingID} className="sectorum-commodity-card">
                          <div className="sectorum-commodity-header">
                            <div>
                              <h4 className="sectorum-entity-title">{listing.itemName}</h4>
                              <p className="sectorum-entity-subtitle font-mono">
                                Quantity: <strong>{listing.quantity.toLocaleString()}</strong> | Seller:{' '}
                                {listing.sellerName}
                              </p>
                            </div>
                            <SectorumBadge variant={badgeVariant} size="sm">
                              ${listing.priceCredits.toLocaleString()}
                            </SectorumBadge>
                          </div>
                          <div className="sectorum-commodity-actions">
                            <SectorumButton
                              variant={isOwn ? 'quiet' : 'primary'}
                              size="sm"
                              disabled={isOwn || !canAfford || isBusy}
                              loading={isBusy}
                              onClick={() => void handlePurchaseListing(listing)}
                            >
                              {buttonLabel}
                            </SectorumButton>
                          </div>
                        </SectorumCard>
                      );
                    })}
                  </div>
                )}
              </div>
            )}

            {/* Tab: Create Listing */}
            {activeTab === 'create' && (
              <form onSubmit={(e) => void handleCreateListing(e)} style={{ maxWidth: '600px', margin: '0 auto' }}>
                <div style={{ marginBottom: '1rem' }}>
                  <label htmlFor="void-item-select" className="font-mono text-muted" style={{ display: 'block', marginBottom: '0.4rem' }}>
                    SELECT CARGO ITEM TO LIST:
                  </label>
                  {ship.inventory.length === 0 ? (
                    <p className="font-mono text-warning">Your ship holds no inventory items eligible for listing.</p>
                  ) : (
                    <select
                      id="void-item-select"
                      className="sectorum-input font-mono"
                      value={selectedInventoryId}
                      onChange={(e) => {
                        const invId = Number(e.target.value);
                        setSelectedInventoryId(invId);
                        setListingQuantity(1);
                      }}
                      style={{ width: '100%', padding: '0.5rem', background: '#0a0d14', color: '#fff' }}
                    >
                      <option value={0}>-- Select Ship Inventory Item --</option>
                      {ship.inventory.map((inv) => (
                        <option key={inv.inventoryID} value={inv.inventoryID}>
                          {inv.itemKey} (Count: {inv.count})
                        </option>
                      ))}
                    </select>
                  )}
                </div>

                {selectedInventoryItem && (
                  <>
                    <div style={{ display: 'flex', gap: '1rem', marginBottom: '1rem' }}>
                      <div style={{ flex: 1 }}>
                        <label htmlFor="void-item-qty" className="font-mono text-muted" style={{ display: 'block', marginBottom: '0.4rem' }}>
                          QUANTITY (MAX {selectedInventoryItem.count}):
                        </label>
                        <input
                          id="void-item-qty"
                          type="number"
                          min={1}
                          max={selectedInventoryItem.count}
                          className="sectorum-input font-mono"
                          value={listingQuantity}
                          onChange={(e) => setListingQuantity(Math.min(selectedInventoryItem.count, Math.max(1, Number(e.target.value) || 1)))}
                          style={{ width: '100%' }}
                        />
                      </div>

                      <div style={{ flex: 1 }}>
                        <label htmlFor="void-item-price" className="font-mono text-muted" style={{ display: 'block', marginBottom: '0.4rem' }}>
                          ASKING PRICE (CREDITS):
                        </label>
                        <input
                          id="void-item-price"
                          type="number"
                          min={VOID_MARKET_MIN_PRICE}
                          max={VOID_MARKET_MAX_PRICE}
                          step={100}
                          className="sectorum-input font-mono"
                          value={listingPrice}
                          onChange={(e) => setListingPrice(Number(e.target.value) || 0)}
                          style={{ width: '100%' }}
                        />
                      </div>
                    </div>

                    <div className="font-mono text-muted" style={{ fontSize: '0.8rem', marginBottom: '1.25rem' }}>
                      Void Market broker fee: <strong>15%</strong>. Net payout on settlement:{' '}
                      <strong className="text-amber">
                        ${Math.floor(listingPrice * 0.85).toLocaleString()} credits
                      </strong>
                    </div>

                    <SectorumButton
                      type="submit"
                      variant="primary"
                      size="md"
                      disabled={busyAction === 'create-listing'}
                      loading={busyAction === 'create-listing'}
                    >
                      Post Listing to Void Market
                    </SectorumButton>
                  </>
                )}
              </form>
            )}

            {/* Tab: Pending Payouts */}
            {activeTab === 'payouts' && (
              <div>
                {!marketData || marketData.payouts.length === 0 ? (
                  <SectorumEmptyState
                    title="NO PENDING PAYOUTS"
                    description="You have no pending payouts from sold marketplace items."
                  />
                ) : (
                  <div>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '1rem' }}>
                      <span className="font-mono text-muted">
                        TOTAL UNCLAIMED PAYOUT:{' '}
                        <strong className="text-amber">${totalPayout.toLocaleString()} credits</strong>
                      </span>
                      <SectorumButton
                        variant="primary"
                        size="sm"
                        disabled={busyAction === 'collect-payouts' || totalPayout <= 0}
                        loading={busyAction === 'collect-payouts'}
                        onClick={() => void handleCollectPayouts()}
                      >
                        Collect All Payouts
                      </SectorumButton>
                    </div>

                    <div style={{ display: 'flex', flexDirection: 'column', gap: '0.5rem' }}>
                      {marketData.payouts.map((p) => (
                        <div
                          key={p.payoutID}
                          className="sectorum-port-stats-bar"
                          style={{ justifyContent: 'space-between', padding: '0.75rem 1rem' }}
                        >
                          <span className="font-mono text-muted">Payout #{p.payoutID}</span>
                          <strong className="font-mono text-amber">
                            ${p.netPayoutCredits.toLocaleString()} credits
                          </strong>
                        </div>
                      ))}
                    </div>
                  </div>
                )}
              </div>
            )}

            {/* Tab: Rumor Board */}
            {activeTab === 'tips' && (
              <div>
                <form onSubmit={(e) => void handleLeaveTip(e)} style={{ marginBottom: '1.5rem', background: '#0c101a', padding: '1rem', border: '1px solid rgba(255,255,255,0.1)' }}>
                  <label htmlFor="void-tip-msg" className="font-mono text-muted" style={{ display: 'block', marginBottom: '0.4rem' }}>
                    PLANT A RUMOR ON THE BOARD (COST: ${VOID_MARKET_TIP_FEE.toLocaleString()} CREDITS):
                  </label>
                  <textarea
                    id="void-tip-msg"
                    className="sectorum-input font-mono"
                    rows={2}
                    maxLength={VOID_MARKET_TIP_MAX_LENGTH}
                    value={tipMessage}
                    placeholder="Whisper sector intel, warnings, or coordinates into the void..."
                    onChange={(e) => setTipMessage(e.target.value)}
                    style={{ width: '100%', marginBottom: '0.5rem', resize: 'vertical' }}
                  />

                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <label className="font-mono text-muted" style={{ cursor: 'pointer', display: 'flex', alignItems: 'center', gap: '0.5rem' }}>
                      <input
                        type="checkbox"
                        checked={isAnonymousTip}
                        onChange={(e) => setIsAnonymousTip(e.target.checked)}
                      />
                      Post Anonymously
                    </label>

                    <SectorumButton
                      type="submit"
                      variant="primary"
                      size="sm"
                      disabled={busyAction === 'leave-tip' || !tipMessage.trim() || ship.credits < VOID_MARKET_TIP_FEE}
                      loading={busyAction === 'leave-tip'}
                    >
                      Post Rumor (${VOID_MARKET_TIP_FEE.toLocaleString()})
                    </SectorumButton>
                  </div>
                </form>

                <div style={{ display: 'flex', flexDirection: 'column', gap: '0.75rem' }}>
                  {!marketData || marketData.tips.length === 0 ? (
                    <p className="font-mono text-dim" style={{ textAlign: 'center', padding: '1rem' }}>
                      No rumors currently circulating in this sector.
                    </p>
                  ) : (
                    marketData.tips.map((tip, idx) => (
                      <div
                        key={idx}
                        style={{
                          background: '#090d16',
                          border: '1px solid rgba(255, 255, 255, 0.08)',
                          padding: '0.75rem 1rem',
                        }}
                      >
                        <p className="font-mono text-bright" style={{ margin: '0 0 0.25rem 0', fontStyle: 'italic' }}>
                          "{tip.message}"
                        </p>
                        <span className="font-mono text-muted" style={{ fontSize: '0.75rem' }}>
                          — {tip.authorName}
                        </span>
                      </div>
                    ))
                  )}
                </div>
              </div>
            )}
          </div>
        )}
      </SectorumPanel>
    </div>
  );
};
