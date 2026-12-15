import React, { useEffect, useState, useCallback } from 'react';
import type { PortSummary, Ship, ArtifactExchangeItem, ItemRecovery } from '../../../models';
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
import { formatEntityKey } from '../../../utils/formatters';

interface ArtifactExchangeViewProps {
  port: PortSummary;
  ship: Ship;
}

function formatArtifactName(itemKey: string): string {
  let name = itemKey;
  if (name.toLowerCase().startsWith('artifact')) {
    name = name.substring(8);
  }
  return name.replace(/([a-z])([A-Z])/g, '$1 $2').toUpperCase();
}

function formatRecoveryDisplayName(recovery: ItemRecovery): string {
  if (recovery.itemKey.toLowerCase().startsWith('crew') && recovery.itemDetails) {
    const role = formatEntityKey(recovery.itemKey);
    const crewName = recovery.itemDetails.split('|')[0]?.trim() || '';
    const hasDistinctName = crewName.length > 0 && crewName.toLowerCase() !== role.toLowerCase();
    return hasDistinctName ? `${role} (${crewName})` : role;
  }
  return formatArtifactName(recovery.itemKey);
}

export const ArtifactExchangeView: React.FC<ArtifactExchangeViewProps> = ({ port, ship }) => {
  const player = usePlayerStore((state) => state.player);
  const reloadPlayer = usePlayerStore((state) => state.load);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const { addNotice } = useNoticeStore();

  const [artifacts, setArtifacts] = useState<ArtifactExchangeItem[]>([]);
  const [recoveries, setRecoveries] = useState<ItemRecovery[]>([]);
  const [loading, setLoading] = useState<boolean>(true);
  const [busyAction, setBusyAction] = useState<string | null>(null);

  const loadExchangeData = useCallback(async () => {
    if (!player || !sessionGuid) return;
    setLoading(true);
    try {
      const [artRes, recRes] = await Promise.all([
        sectorumApi.port.getArtifactExchangeInventory(player.galaxyID, ship.shipID, sessionGuid),
        sectorumApi.port.getItemRecoveries(player.galaxyID, ship.shipID, sessionGuid),
      ]);

      if (artRes && !isFailureResponse(artRes)) {
        const parsedArts = parseJsonPayload<ArtifactExchangeItem[]>(artRes) || [];
        setArtifacts(parsedArts);
      }

      if (recRes && !isFailureResponse(recRes)) {
        const parsedRecs = parseJsonPayload<any[]>(recRes) || [];
        const normalizedRecs: ItemRecovery[] = parsedRecs.map((r) => ({
          recoveryID: Number(r.RecoveryID || r.recoveryID) || 0,
          itemKey: String(r.ItemKey || r.itemKey || ''),
          itemDetails: String(r.ItemDetails || r.itemDetails || ''),
          recoveryPrice: Number(r.RecoveryPrice || r.recoveryPrice) || 0,
          createdAt: r.CreatedAt || r.createdAt ? String(r.CreatedAt || r.createdAt) : undefined,
          expiresAt: r.ExpiresAt || r.expiresAt ? String(r.ExpiresAt || r.expiresAt) : undefined,
        }));
        setRecoveries(normalizedRecs);
      }
    } catch (e) {
      console.error('Failed to load artifact exchange data', e);
    } finally {
      setLoading(false);
    }
  }, [player, ship.shipID, sessionGuid]);

  useEffect(() => {
    void loadExchangeData();
  }, [loadExchangeData]);

  // Handle selling artifact
  const handleSellArtifact = async (artifact: ArtifactExchangeItem) => {
    if (!player || !sessionGuid || busyAction) return;

    setBusyAction(`sell-${artifact.inventoryID}`);
    try {
      const res = await sectorumApi.port.sellArtifact(
        player.galaxyID,
        ship.shipID,
        ship.currentSectorNumber,
        port.portID,
        artifact.inventoryID,
        sessionGuid,
      );

      if (res.startsWith('1|') || res.startsWith('SUCCESS|')) {
        const price = res.split('|')[1] || String(artifact.sellPrice);
        addNotice({
          type: 'success',
          title: 'ARTIFACT SOLD',
          message: `Exchanged ${formatArtifactName(artifact.itemKey)} for $${Number(price).toLocaleString()} credits!`,
        });
        await reloadPlayer(player.galaxyID);
        await loadExchangeData();
      } else {
        addNotice({ type: 'danger', title: 'TRANSACTION FAILED', message: 'Unable to sell artifact.' });
      }
    } catch (e) {
      console.error(e);
      addNotice({ type: 'danger', title: 'ERROR', message: 'Communication error with Artifact Exchange.' });
    } finally {
      setBusyAction(null);
    }
  };

  // Handle recovering destroyed crew/item
  const handlePurchaseRecovery = async (recovery: ItemRecovery) => {
    if (!player || !sessionGuid || busyAction) return;

    if (ship.credits < recovery.recoveryPrice) {
      addNotice({ type: 'warning', title: 'INSUFFICIENT FUNDS', message: 'Not enough credits to recover item.' });
      return;
    }

    setBusyAction(`rec-${recovery.recoveryID}`);
    try {
      const res = await sectorumApi.port.purchaseItemRecovery(
        player.galaxyID,
        ship.shipID,
        recovery.recoveryID,
        sessionGuid,
      );

      if (res.startsWith('1|') || res.startsWith('SUCCESS|')) {
        addNotice({
          type: 'success',
          title: 'RECOVERY COMPLETE',
          message: `Successfully recovered ${formatRecoveryDisplayName(recovery)}!`,
        });
        await reloadPlayer(player.galaxyID);
        await loadExchangeData();
      } else if (res === 'NOTENOUGHCREDITS') {
        addNotice({ type: 'warning', title: 'INSUFFICIENT FUNDS', message: 'You do not have enough credits.' });
      } else if (res === 'MAXITEMSREACHED') {
        addNotice({ type: 'warning', title: 'CAPACITY LIMIT', message: 'Ship capacity for this item class reached.' });
      } else {
        addNotice({ type: 'danger', title: 'RECOVERY FAILED', message: 'Unable to complete item recovery.' });
      }
    } catch (e) {
      console.error(e);
      addNotice({ type: 'danger', title: 'ERROR', message: 'Communication error with Artifact Exchange.' });
    } finally {
      setBusyAction(null);
    }
  };

  return (
    <div className="sectorum-artifact-exchange-root">
      <SectorumPanel className="sectorum-entity-section-panel" corners>
        <SectorumSectionHeader
          eyebrow="ANCIENT RELICS & SALVAGE // RELIQUARY"
          title={`${port.portName.toUpperCase()} — ARTIFACT EXCHANGE`}
          dot
          dotColor="info"
        />

        <p className="font-mono text-muted" style={{ margin: '0.5rem 0 1.25rem 0', fontStyle: 'italic' }}>
          "The ancient one turns its many eyes toward you, evaluating relics of forgotten civilizations..."
        </p>

        {loading ? (
          <div className="font-mono text-muted" style={{ padding: '2rem 0', textAlign: 'center' }}>
            CONSULTING THE ARCHONS...
          </div>
        ) : (
          <div>
            {/* Section 1: Artifacts in cargo */}
            <div style={{ marginBottom: '2rem' }}>
              <h4 className="sectorum-entity-title font-display" style={{ marginBottom: '0.75rem' }}>
                RECOVERED ARTIFACTS IN CARGO
              </h4>

              {artifacts.length === 0 ? (
                <SectorumEmptyState
                  title="NO ARTIFACTS IN INVENTORY"
                  description="You carry no relics or ancient artifacts. Explore distant sectors or complete adventures to recover relics."
                />
              ) : (
                <div className="sectorum-commodities-grid">
                  {artifacts.map((artifact) => {
                    const isBusy = busyAction === `sell-${artifact.inventoryID}`;
                    return (
                      <SectorumCard key={artifact.inventoryID} className="sectorum-commodity-card">
                        <div className="sectorum-commodity-header">
                          <div>
                            <h4 className="sectorum-entity-title">{formatArtifactName(artifact.itemKey)}</h4>
                            <p className="sectorum-entity-subtitle font-mono">
                              Carried: <strong>{artifact.count}</strong>
                            </p>
                          </div>
                          <SectorumBadge variant="info" size="sm">
                            ${artifact.sellPrice.toLocaleString()}
                          </SectorumBadge>
                        </div>
                        <div className="sectorum-commodity-actions">
                          <SectorumButton
                            variant="primary"
                            size="sm"
                            disabled={isBusy}
                            loading={isBusy}
                            onClick={() => void handleSellArtifact(artifact)}
                          >
                            Sell to Exchange
                          </SectorumButton>
                        </div>
                      </SectorumCard>
                    );
                  })}
                </div>
              )}
            </div>

            {/* Section 2: Recoveries */}
            <div>
              <h4 className="sectorum-entity-title font-display" style={{ marginBottom: '0.25rem' }}>
                RECOVER LOST CREW & RELICS
              </h4>
              <p className="font-mono text-dim" style={{ fontSize: '0.75rem', marginBottom: '0.75rem' }}>
                Destruction recoveries remain preserved at the Reliquary for 7 days before expiring.
              </p>

              {recoveries.length === 0 ? (
                <SectorumEmptyState
                  title="NO RECOVERIES PENDING"
                  description="You have no lost crew members or preserved artifacts in destruction escrow."
                />
              ) : (
                <div className="sectorum-commodities-grid">
                  {recoveries.map((recovery) => {
                    const isBusy = busyAction === `rec-${recovery.recoveryID}`;
                    const canAfford = ship.credits >= recovery.recoveryPrice;
                    return (
                      <SectorumCard key={recovery.recoveryID} className="sectorum-commodity-card">
                        <div className="sectorum-commodity-header">
                          <div>
                            <h4 className="sectorum-entity-title">{formatRecoveryDisplayName(recovery)}</h4>
                            <p className="sectorum-entity-subtitle font-mono">
                              Status: <strong>Preserved in Escrow</strong>
                            </p>
                          </div>
                          <SectorumBadge variant={canAfford ? 'warning' : 'danger'} size="sm">
                            ${recovery.recoveryPrice.toLocaleString()}
                          </SectorumBadge>
                        </div>
                        <div className="sectorum-commodity-actions">
                          <SectorumButton
                            variant="primary"
                            size="sm"
                            disabled={isBusy || !canAfford}
                            loading={isBusy}
                            onClick={() => void handlePurchaseRecovery(recovery)}
                          >
                            {!canAfford ? 'Need Credits' : 'Recover Loss'}
                          </SectorumButton>
                        </div>
                      </SectorumCard>
                    );
                  })}
                </div>
              )}
            </div>
          </div>
        )}
      </SectorumPanel>
    </div>
  );
};
