import React from 'react';
import { Ship, InventoryItem, hasInventory, parseShip, type AlienClass } from '../../models';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton as Button } from '../../components/ui/SectorumButton';
import { SectorumBadge as Badge } from '../../components/ui/SectorumBadge';
import { SectorumConfirmModal } from '../../components/ui/SectorumConfirmModal';
import { getEffectiveOwnership, isCapturedNpcHull } from '../ship/shipOwnership';
import { canShowAttack } from './combatAvailability';
import { canShowBoard, canShowTow, canShowReleaseTow, canShowTransfer, getBoardRestriction, getTowRestriction } from '../ship/shipAvailability';
import { usePlayerStore, useSectorStore, useSessionStore } from '../../state/stores';
import { useCombatStore } from '../../stores/useCombatStore';
import { useShipOpsStore } from '../../stores/useShipOpsStore';
import { useNoticeStore } from '../../state/noticeStore';
import { sectorumApi } from '../../api/client';
import { AttackConfigModal } from './AttackConfigModal';
import { getAlienRelationship } from '../alien/alienRelationship';
import { isFailureResponse, isSuccessResponse, isPositiveIntegerResponse } from '../../api/protocolCodes';
import { getTransferItemPresentation } from '../ship/transfer/transferWorkflow';
import { formatEntityKey } from '../../utils/formatters';
import { getShipImageUrl, isTrainingDrone } from '../sector/shipPresentation';

const ALIEN_PURCHASE_PRICE = 10_000;
const ALIEN_SALE_PRICE = 25_000;

interface ShipContactModalProps {
  ship: Ship | null;
  onClose: () => void;
  onBoard: () => void;
  onTransfer: () => void;
  onTow: () => void;
  onHail: () => void;
}

function formatShipClass(key: string): string {
  if (!key) return 'Unknown Class';
  return key
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .replace(/[_-]+/g, ' ')
    .replace(/^./, (character) => character.toUpperCase());
}

function formatAlienClassNames(names: string, alienClasses: Record<string, AlienClass>): string {
  return names
    .split(',')
    .map((name) => {
      const key = name.trim().toLowerCase();
      return alienClasses[key]?.alienClassName || name.trim();
    })
    .join(', ');
}

function getWantedAlienKeys(names?: string): string[] {
  return (names || '')
    .split(',')
    .map((name) => name.trim().toLowerCase())
    .filter(Boolean);
}

function formatTelemetryValue(value: number, telemetryAvailable: boolean): string {
  return telemetryAvailable && value > -1 ? value.toLocaleString() : 'UNKNOWN';
}

const CONTACT_INVENTORY_GROUP_ORDER = [
  { key: 'hardware', label: 'Hardware' },
  { key: 'crew', label: 'Crew Roster' },
  { key: 'artifacts', label: 'Alien Artifacts' },
  { key: 'trade-goods', label: 'Trade Goods' },
  { key: 'cargo', label: 'Miscellaneous Cargo' },
] as const;

function getContactInventoryGroup(item: InventoryItem): string {
  const key = item.itemKey.toLowerCase();
  if (key.startsWith('item')) return 'hardware';
  if (key.startsWith('crew')) return 'crew';
  if (key.startsWith('artifact')) return 'artifacts';
  if (key.startsWith('tradegood')) return 'trade-goods';
  return 'cargo';
}

function groupContactInventory(items: InventoryItem[]): Array<{ key: string; label: string; items: InventoryItem[] }> {
  return CONTACT_INVENTORY_GROUP_ORDER.map(({ key, label }) => ({
    key,
    label,
    items: items
      .filter((item) => getContactInventoryGroup(item) === key)
      .sort((left, right) => getTransferItemPresentation(left).name.localeCompare(
        getTransferItemPresentation(right).name,
        undefined,
        { numeric: true, sensitivity: 'base' },
      )),
  })).filter((group) => group.items.length > 0);
}

export const ShipContactModal: React.FC<ShipContactModalProps> = ({ ship, onClose, onBoard, onTransfer, onTow, onHail }) => {
  const api = sectorumApi;
  const playerState = usePlayerStore();
  const combatStore = useCombatStore();
  const shipOps = useShipOpsStore();
  const sectorStore = useSectorStore();
  const sessionGuid = useSessionStore(state => state.sessionGuid);
  const addNotice = useNoticeStore((state) => state.addNotice);

  const [scannedShip, setScannedShip] = React.useState<Ship | null>(null);
  const [scanning, setScanning] = React.useState(false);
  const [attackConfigOpen, setAttackConfigOpen] = React.useState(false);
  const [tradeMode, setTradeMode] = React.useState(false);
  const [trading, setTrading] = React.useState(false);
  const [confirmAction, setConfirmAction] = React.useState<{
    title: string;
    message: string;
    onConfirm: () => Promise<void>;
  } | null>(null);

  React.useEffect(() => {
    if (ship && sectorStore.sector) {
      const stillHere = sectorStore.sector.ships.some(s => s.shipID === ship.shipID);
      if (!stillHere) {
        onClose();
      }
    }
  }, [ship, sectorStore.sector, onClose]);

  if (!ship || !playerState.player) return null;

  const ownership = getEffectiveOwnership(ship);
  const tutorialTarget = isTrainingDrone(ship);
  const myShip = playerState.player.ships[playerState.player.currentShipID];
  const shipClass = playerState.shipClasses[ship.shipClassKey];
  const shipClassName = tutorialTarget ? 'Training Drone' : (shipClass?.name || formatShipClass(ship.shipClassKey));
  const hasVoltaicStone = hasInventory(myShip, 'artifactVoltaicStone');
  const isOwnShip = ownership.type === 'personalOwner' || ship.owningPlayerID === playerState.player.playerID;
  const telemetryAvailable = Boolean(scannedShip || ship.scanned || hasVoltaicStone || isOwnShip);
  const displayShip = scannedShip ?? ship;
  const inventoryGroups = groupContactInventory(displayShip.inventory);
  const boardRestriction = getBoardRestriction(ship);
  const towRestriction = getTowRestriction(ship);
  const boardAvailable = canShowBoard(ship);
  const towAvailable = canShowTow(ship);

  const isAlien = Boolean(ship.owningPlayerName?.startsWith('Alien (') || ship.owningPlayerIsAlien || ship.alienClassKey);
  const alienSpecies = (
    ship.alienClassKey ||
    (ship.owningPlayerName?.startsWith('Alien (')
      ? ship.owningPlayerName.replace('Alien (', '').replace(')', '').trim().toLowerCase()
      : '')
  ).toLowerCase();
  const alienClass = playerState.alienClasses[alienSpecies];
  const alienRelationship = alienClass
    ? getAlienRelationship(playerState.player, alienClass, myShip)
    : null;
  const wantedAlienKeys = getWantedAlienKeys(alienClass?.artifactsWanted);
  const modalTitle = tradeMode
    ? `ALIEN COMMERCE - ${(alienClass?.alienClassName || ship.shipName).toUpperCase()}`
    : `SHIP CONTACT - ${ship.shipName.toUpperCase()}`;

  const handleAttack = (fighters: number) => {
    combatStore.attack(api, ship.shipID, fighters, false);
    setAttackConfigOpen(false);
    onClose();
  };

  const handleRaid = () => {
    combatStore.raid(api, ship.shipID, 'full', false);
    setAttackConfigOpen(false);
    onClose();
  };

  const handleReleaseTow = async () => {
    if (!myShip) return;
    await shipOps.releaseTow(api, myShip.shipID);
    onClose();
  };

  const handleScan = async () => {
    if (!playerState.player || !sessionGuid) return;
    setScanning(true);
    try {
      const response = await api.scanShip(
        playerState.player.galaxyID,
        playerState.player.currentShipID,
        ship.shipID,
        sessionGuid
      );
      if (!isFailureResponse(response)) {
        const parsed = JSON.parse(response);
        if (parsed && typeof parsed === 'object' && !Array.isArray(parsed)) {
          const parsedScanned = parseShip(parsed);
          parsedScanned.scanned = true;
          setScannedShip(parsedScanned);
          const currentSector = sectorStore.sector;
          if (currentSector) {
            useSectorStore.setState({
              sector: {
                ...currentSector,
                ships: currentSector.ships.map(s => s.shipID === parsedScanned.shipID ? { ...s, ...parsedScanned, scanned: true } : s),
              },
            });
          }
        }
      }
    } catch (err) {
      console.error(err);
    } finally {
      setScanning(false);
    }
  };

  const handleBuyTradeGood = () => {
    if (!alienClass || !playerState.player || !myShip || !sessionGuid) return;
    const price = ALIEN_PURCHASE_PRICE;
    const itemName = alienClass.artifactName || `${alienClass.alienClassName} Trade Good`;
    setConfirmAction({
      title: 'CONFIRM ALIEN PURCHASE',
      message: `Buy ${itemName} for $${price.toLocaleString()}?`,
      onConfirm: async () => {
        setTrading(true);
        try {
          const itemKey = 'tradegood' + (alienClass.alienClassKey || alienSpecies);
          const result = await api.buyShipInventoryItem(
            playerState.player!.galaxyID,
            myShip.shipID,
            myShip.currentSectorNumber,
            itemKey,
            1,
            sessionGuid
          );
          if (isPositiveIntegerResponse(result) || isSuccessResponse(result)) {
            await api.alienTradeGoodPurchased(
              playerState.player!.galaxyID,
              myShip.shipID,
              ship.shipID,
              sessionGuid
            );
            ship.hasAlienTradeGood = false;
            const currentSector = sectorStore.sector;
            if (currentSector) {
              useSectorStore.setState({
                sector: {
                  ...currentSector,
                  ships: currentSector.ships.map(s => s.shipID === ship.shipID ? { ...s, hasAlienTradeGood: false } : s),
                },
              });
            }
            await playerState.load(playerState.player!.galaxyID);
            addNotice({
              type: 'success',
              title: 'PURCHASE SUCCESSFUL',
              message: `Purchased ${itemName} for $${price.toLocaleString()}.`,
            });
          } else {
            addNotice({
              type: 'danger',
              title: 'PURCHASE FAILED',
              message: 'Unable to buy item from alien vessel.',
            });
          }
        } catch (err) {
          console.error(err);
          addNotice({
            type: 'danger',
            title: 'PURCHASE ERROR',
            message: 'An error occurred while attempting to purchase item.',
          });
        } finally {
          setTrading(false);
          setConfirmAction(null);
        }
      },
    });
  };

  const handleSellTradeGood = (wantedKey: string, invItem: InventoryItem) => {
    if (!playerState.player || !myShip || !sessionGuid) return;
    const price = ALIEN_SALE_PRICE;
    const wantedAlien = playerState.alienClasses[wantedKey];
    const itemName = wantedAlien?.artifactName || formatEntityKey(wantedKey);
    setConfirmAction({
      title: 'CONFIRM ALIEN SALE',
      message: `Sell ${itemName} for $${price.toLocaleString()}?`,
      onConfirm: async () => {
        setTrading(true);
        try {
          const result = await api.sellShipInventoryItem(
            playerState.player!.galaxyID,
            myShip.shipID,
            invItem.inventoryID,
            price,
            1,
            sessionGuid
          );
          if (isSuccessResponse(result) || isPositiveIntegerResponse(result)) {
            const wasAllied = Boolean(playerState.player!.tradeAllies?.includes(wantedKey));
            await playerState.load(playerState.player!.galaxyID);
            const allianceMsg = !wasAllied
              ? ` YOU ARE NOW TRADE ALLIES WITH THE ${(wantedAlien?.alienClassName || wantedKey).toUpperCase()}!`
              : '';
            addNotice({
              type: 'success',
              title: 'SALE COMPLETE',
              message: `Sold ${itemName} for $${price.toLocaleString()}.${allianceMsg}`,
            });
          } else {
            addNotice({
              type: 'danger',
              title: 'SALE FAILED',
              message: 'Unable to sell item to alien vessel.',
            });
          }
        } catch (err) {
          console.error(err);
          addNotice({
            type: 'danger',
            title: 'SALE ERROR',
            message: 'An error occurred while attempting to sell item.',
          });
        } finally {
          setTrading(false);
          setConfirmAction(null);
        }
      },
    });
  };

  return (
    <SectorumModal
      isOpen={true}
      title={modalTitle}
      onClose={onClose}
      maxWidth="800px"
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem' }}>
        {/* Top Info Section */}
        <div style={{ display: 'flex', gap: '1rem', alignItems: 'flex-start' }}>
          {isAlien && alienClass ? (
            <>
              {/* Dual Image Layout for Aliens */}
              <div style={{ display: 'flex', gap: '0.5rem' }}>
                <div style={{ flexShrink: 0, width: '128px', height: '128px', border: '1px solid rgba(42,246,255,0.2)', backgroundColor: 'rgba(0,0,0,0.4)', padding: '0.5rem', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  <img 
                    src={`/assets/images/aliens/${alienSpecies}_common.png`}
                    alt={ship.shipName}
                    style={{ width: '100%', height: '100%', objectFit: 'contain', filter: 'drop-shadow(0 0 8px rgba(42,246,255,0.3))' }}
                    onError={(e) => {
                      if (e.currentTarget.src.includes('/assets/images/ships/ship.png')) return;
                      e.currentTarget.src = '/assets/images/ships/ship.png';
                    }}
                  />
                </div>
                <div style={{ flexShrink: 0, width: '128px', height: '128px', border: '1px solid rgba(42,246,255,0.2)', backgroundColor: 'rgba(0,0,0,0.4)', padding: '0.5rem', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                  <img 
                    src={`/assets/images/aliens/${alienSpecies}_portrait.png`}
                    alt={alienClass.alienClassName}
                    style={{ width: '100%', height: '100%', objectFit: 'contain', filter: 'drop-shadow(0 0 8px rgba(42,246,255,0.3))' }}
                  />
                </div>
              </div>
              <div style={{ display: 'flex', flexDirection: 'column', justifyContent: 'center', fontSize: '0.875rem', textTransform: 'uppercase', lineHeight: '1.6', flex: 1 }}>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>SHIP NAME:</span> <span style={{ fontFamily: 'var(--sectorum-font-display)', letterSpacing: '0.1em' }}>{ship.shipName}</span></div>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>TYPE:</span> {alienClass.alienClassName}</div>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>OWNER:</span> {ownership.ownerName}</div>
                {alienRelationship && (
                  <div style={{ marginTop: '0.35rem', display: 'flex', flexWrap: 'wrap', gap: '0.4rem', alignItems: 'center' }}>
                    <Badge variant={alienRelationship.underlying === 'hostile' ? 'danger' : alienRelationship.underlying === 'friendly' ? 'success' : 'muted'}>
                      STANDING: {alienRelationship.underlying.toUpperCase()}
                    </Badge>
                    {alienRelationship.modifiers.length > 0 && (
                      <Badge variant="info" title={alienRelationship.modifiers.join('; ')}>
                        ACTING {alienRelationship.effective.toUpperCase()} — MODIFIED
                      </Badge>
                    )}
                  </div>
                )}
                
                {alienClass.artifactName && (
                  <div style={{ marginTop: '0.5rem', display: 'flex', alignItems: 'center', gap: '0.5rem' }}>
                    <span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold' }}>TRADE GOOD:</span> 
                    <img src={`/assets/images/aliens/${alienSpecies}_tradegood.png`} alt="Trade Good" style={{ width: '24px', height: '24px', objectFit: 'contain' }} onError={(e) => e.currentTarget.style.display = 'none'} />
                    {alienClass.artifactName}
                  </div>
                )}
                {alienClass.artifactBuyers && (
                  <div>
                    <span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>TRADE GOOD WANTED BY:</span>
                    {formatAlienClassNames(alienClass.artifactBuyers, playerState.alienClasses)}
                  </div>
                )}
                {alienClass.artifactsWanted && (
                  <div>
                    <span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>WANTS TRADE GOODS:</span>
                    {formatAlienClassNames(alienClass.artifactsWanted, playerState.alienClasses)}
                  </div>
                )}
              </div>
            </>
          ) : (
            <>
              {/* Standard Single Image Layout */}
              <div style={{ flexShrink: 0, width: '128px', height: '128px', border: '1px solid rgba(42,246,255,0.2)', backgroundColor: 'rgba(0,0,0,0.4)', padding: '0.5rem', display: 'flex', alignItems: 'center', justifyContent: 'center' }}>
                <img 
                  src={getShipImageUrl(ship)}
                  alt={ship.shipName}
                  style={{ width: '100%', height: '100%', objectFit: 'contain', filter: 'drop-shadow(0 0 8px rgba(42,246,255,0.3))' }}
                  onError={(e) => {
                    if (e.currentTarget.src.includes('/assets/images/ships/ship.png')) return;
                    e.currentTarget.src = '/assets/images/ships/ship.png';
                  }}
                />
              </div>
              <div style={{ display: 'flex', flexDirection: 'column', justifyContent: 'center', fontSize: '0.875rem', textTransform: 'uppercase', lineHeight: '1.8' }}>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>SHIP NAME:</span> <span style={{ fontFamily: 'var(--sectorum-font-display)', letterSpacing: '0.1em' }}>{ship.shipName}</span></div>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>TYPE:</span> {shipClassName}</div>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>OWNER:</span> {ownership.ownerName}</div>
                {ship.owningCorporationID > 0 && ship.piloted && ship.owningPlayerName && (
                  <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>PILOT:</span> {ship.owningPlayerName}</div>
                )}
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>CORPORATION:</span> {ship.owningCorporationID > 0 ? (ship.owningCorporationName || 'CORPORATION') : 'NONE'}</div>
                
                <div style={{ display: 'flex', gap: '0.5rem', marginTop: '0.25rem' }}>
                  {ship.disabled && <Badge variant="warning">DISABLED</Badge>}
                  {tutorialTarget ? <Badge variant="info">TUTORIAL TARGET</Badge> : ship.piloted ? <Badge variant="success">PILOTED</Badge> : <Badge variant="muted">UNPILOTED</Badge>}
                  {isCapturedNpcHull(ship) && <Badge variant="info">CAPTURED HULL</Badge>}
                </div>
              </div>
            </>
          )}
        </div>

        {tradeMode && alienClass ? (
          /* Alien Commerce Section */
          <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem' }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', backgroundColor: 'rgba(0,0,0,0.4)', padding: '0.75rem 1rem', border: '1px solid rgba(42,246,255,0.2)', borderRadius: '4px' }}>
              <div style={{ fontSize: '0.875rem', letterSpacing: '0.05em', color: 'rgba(42,246,255,0.9)', fontWeight: 'bold' }}>
                ALIEN COMMERCE: {alienClass.alienClassName.toUpperCase()}
              </div>
              <div style={{ fontSize: '0.875rem', fontFamily: 'var(--sectorum-font-mono)', color: 'rgba(42,246,255,0.8)' }}>
                CREDITS: <span style={{ color: '#4ade80', fontWeight: 'bold' }}>${(myShip?.credits ?? 0).toLocaleString()}</span>
              </div>
            </div>

            <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '1rem' }}>
              {/* Buy Section */}
              <div style={{ backgroundColor: 'rgba(0,0,0,0.4)', border: '1px solid rgba(42,246,255,0.2)', padding: '0.75rem', borderRadius: '4px', display: 'flex', flexDirection: 'column', gap: '0.75rem' }}>
                <div style={{ fontSize: '0.8125rem', fontWeight: 'bold', letterSpacing: '0.08em', color: 'rgba(42,246,255,0.9)', textTransform: 'uppercase' }}>
                  BUY SPECIES COMMODITY
                </div>
                <div style={{ display: 'flex', gap: '0.75rem', alignItems: 'center' }}>
                  <div style={{ width: '64px', height: '64px', border: '1px solid rgba(42,246,255,0.2)', backgroundColor: 'rgba(0,0,0,0.5)', padding: '0.25rem', display: 'flex', alignItems: 'center', justifyContent: 'center', flexShrink: 0 }}>
                    <img
                      src={`/assets/images/aliens/${alienClass.alienClassKey || alienSpecies}_tradegood.png`}
                      alt={alienClass.artifactName || 'Trade Good'}
                      style={{ width: '100%', height: '100%', objectFit: 'contain' }}
                      onError={(e) => { e.currentTarget.style.display = 'none'; }}
                    />
                  </div>
                  <div style={{ display: 'flex', flexDirection: 'column', gap: '0.25rem', fontSize: '0.8125rem' }}>
                    <div style={{ fontWeight: 'bold', color: 'rgba(255,255,255,0.95)' }}>
                      {alienClass.artifactName || `${alienClass.alienClassName} Artifact`}
                    </div>
                    <div style={{ color: 'rgba(42,246,255,0.7)' }}>
                      PRICE: <span style={{ color: '#fbbf24', fontWeight: 'bold' }}>$10,000</span>
                    </div>
                    <div>
                      {ship.hasAlienTradeGood !== false ? (
                        <Badge variant="success">IN STOCK</Badge>
                      ) : (
                        <Badge variant="danger">OUT OF STOCK</Badge>
                      )}
                    </div>
                  </div>
                </div>

                <div style={{ marginTop: 'auto' }}>
                  <Button
                    variant="primary"
                    onClick={handleBuyTradeGood}
                    disabled={trading || ship.hasAlienTradeGood === false || (myShip?.credits ?? 0) < ALIEN_PURCHASE_PRICE}
                    title={
                      ship.hasAlienTradeGood === false
                        ? 'SHIP DOES NOT CURRENTLY HAVE THIS GOOD'
                        : (myShip?.credits ?? 0) < ALIEN_PURCHASE_PRICE
                        ? 'YOU DO NOT HAVE ENOUGH CREDITS'
                        : undefined
                    }
                    style={{ width: '100%' }}
                  >
                    {trading ? 'TRANSACTING...' : `BUY ($${ALIEN_PURCHASE_PRICE.toLocaleString()})`}
                  </Button>
                </div>
              </div>

              {/* Sell Section */}
              <div style={{ backgroundColor: 'rgba(0,0,0,0.4)', border: '1px solid rgba(42,246,255,0.2)', padding: '0.75rem', borderRadius: '4px', display: 'flex', flexDirection: 'column', gap: '0.75rem' }}>
                <div style={{ fontSize: '0.8125rem', fontWeight: 'bold', letterSpacing: '0.08em', color: 'rgba(42,246,255,0.9)', textTransform: 'uppercase' }}>
                  SELL SOUGHT COMMODITIES ($25,000)
                </div>
                {wantedAlienKeys.length === 0 ? (
                  <div style={{ color: 'rgba(42,246,255,0.5)', fontStyle: 'italic', fontSize: '0.8125rem', margin: 'auto 0' }}>
                    THIS SPECIES DOES NOT CURRENTLY PURCHASE ANY GOODS.
                  </div>
                ) : (
                  <div style={{ display: 'flex', flexDirection: 'column', gap: '0.5rem', maxHeight: '220px', overflowY: 'auto' }}>
                    {wantedAlienKeys.map((wantedKey) => {
                      const wantedAlien = playerState.alienClasses[wantedKey];
                      const goodName = wantedAlien?.artifactName || formatEntityKey(wantedKey);
                      const invItem = myShip?.inventory?.find((i) => i.itemKey === 'tradegood' + wantedKey);
                      const count = invItem?.count || 0;
                      const isAllied = Boolean(playerState.player?.tradeAllies?.includes(wantedKey));

                      return (
                        <div
                          key={wantedKey}
                          style={{
                            display: 'flex',
                            alignItems: 'center',
                            justifyContent: 'space-between',
                            padding: '0.4rem 0.5rem',
                            border: '1px solid rgba(42,246,255,0.15)',
                            backgroundColor: 'rgba(0,0,0,0.3)',
                            borderRadius: '3px',
                            gap: '0.5rem',
                          }}
                        >
                          <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', minWidth: 0, flex: 1 }}>
                            <img
                              src={`/assets/images/aliens/${wantedKey}_tradegood.png`}
                              alt={goodName}
                              style={{ width: '32px', height: '32px', objectFit: 'contain', flexShrink: 0 }}
                              onError={(e) => { e.currentTarget.style.display = 'none'; }}
                            />
                            <div style={{ fontSize: '0.75rem', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                              <div style={{ fontWeight: 'bold', color: 'rgba(255,255,255,0.9)' }}>{goodName}</div>
                              <div style={{ color: 'rgba(42,246,255,0.6)' }}>
                                CARGO: {count.toLocaleString()} {isAllied && <span style={{ color: '#4ade80' }}>★ ALLY</span>}
                              </div>
                            </div>
                          </div>
                          <Button
                            variant="secondary"
                            size="sm"
                            onClick={() => handleSellTradeGood(wantedKey, invItem!)}
                            disabled={trading || count <= 0}
                            title={count <= 0 ? 'YOU DO NOT HAVE THIS ITEM IN YOUR INVENTORY' : undefined}
                          >
                            SELL ($25K)
                          </Button>
                        </div>
                      );
                    })}
                  </div>
                )}
              </div>
            </div>
          </div>
        ) : (
          /* Stats Columns */
          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '1rem', textTransform: 'uppercase', fontSize: '0.75rem' }}>
            {/* Ship Class Stats */}
            <div style={{ backgroundColor: 'rgba(0,0,0,0.4)', border: '1px solid rgba(42,246,255,0.2)', padding: '0.75rem', borderRadius: '4px' }}>
              <div style={{ fontSize: '0.875rem', fontWeight: 'bold', marginBottom: '0.75rem', letterSpacing: '0.1em', color: 'rgba(42,246,255,0.9)' }}>SHIP CLASS STATS:</div>
              {shipClass ? (
                <div style={{ display: 'flex', flexDirection: 'column', gap: '0.25rem' }}>
                  <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>MAX FIGHTERS:</span> {(shipClass.maxFighters ?? 0).toLocaleString()}</div>
                  <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>MAX SHIELDS:</span> {(shipClass.maxShields ?? 0).toLocaleString()}</div>
                  <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>MAX FIGHTERS PER ATTACK:</span> {(shipClass.maxFightersPerAttack ?? 0).toLocaleString()}</div>
                  <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>OFFENSIVE ODDS:</span> {shipClass.offensiveOdds ?? 1}:1</div>

                  <div style={{ marginTop: '0.5rem' }}><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>PHOTON MISSILES:</span> {shipClass.photonMissiles ? 'YES' : 'NO'}</div>
                  <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>LONG RANGE SCAN:</span> {shipClass.longRangeScan ? 'YES' : 'NO'}</div>
                  <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>PLANET SCAN:</span> {shipClass.planetScanner ? 'YES' : 'NO'}</div>
                  <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>WORM DRIVE:</span> {shipClass.wormDrive ? 'YES' : 'NO'}</div>
                  <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>TURNS TO WARP:</span> {(shipClass.turnsPerWarp ?? 1).toLocaleString()}</div>
                </div>
              ) : (
                <div style={{ color: 'rgba(42,246,255,0.4)', fontStyle: 'italic', marginTop: '0.5rem' }}>CLASS DATABANKS UNAVAILABLE</div>
              )}
            </div>

            {/* Current Ship Stats */}
            <div style={{ backgroundColor: 'rgba(0,0,0,0.4)', border: '1px solid rgba(42,246,255,0.2)', padding: '0.75rem', borderRadius: '4px' }}>
              <div style={{ fontSize: '0.875rem', fontWeight: 'bold', marginBottom: '0.75rem', letterSpacing: '0.1em', color: 'rgba(42,246,255,0.9)' }}>SHIP STATS:</div>
              <div style={{ display: 'flex', flexDirection: 'column', gap: '0.25rem' }}>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>FIGHTERS:</span> {formatTelemetryValue(displayShip.fighters, telemetryAvailable)}</div>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>SHIELDS:</span> {formatTelemetryValue(displayShip.shields, telemetryAvailable)}</div>

                <div style={{ marginTop: '0.5rem' }}><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>HOLDS:</span> {formatTelemetryValue(displayShip.totalHolds, telemetryAvailable)}</div>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>FUEL:</span> {formatTelemetryValue(displayShip.fuelHolds, telemetryAvailable)}</div>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>ORGANICS:</span> {formatTelemetryValue(displayShip.organicsHolds, telemetryAvailable)}</div>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>EQUIPMENT:</span> {formatTelemetryValue(displayShip.equipmentHolds, telemetryAvailable)}</div>
                <div><span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>COLONISTS:</span> {formatTelemetryValue(displayShip.colonistHolds, telemetryAvailable)}</div>

                <div style={{ marginTop: '0.5rem' }}>
                  <span style={{ color: 'rgba(42,246,255,0.6)', fontWeight: 'bold', marginRight: '0.5rem' }}>INVENTORY:</span>
                  {!telemetryAvailable ? 'UNKNOWN' : displayShip.inventory.length === 0 ? 'EMPTY' : (
                    <div className="sectorum-ship-contact-inventory-groups">
                      {inventoryGroups.map((group) => (
                        <section key={group.key} className="sectorum-ship-contact-inventory-group">
                          <div className="sectorum-ship-contact-inventory-group-title">{group.label}</div>
                          <ul>
                            {group.items.map((item) => (
                              <li key={`${item.inventoryID}-${item.itemKey}`}>
                                {getTransferItemPresentation(item).name}: {item.count.toLocaleString()}
                              </li>
                            ))}
                          </ul>
                        </section>
                      ))}
                    </div>
                  )}
                </div>
              </div>
            </div>
          </div>
        )}

        {/* Buttons Row */}
        {tradeMode ? (
          <div style={{ display: 'flex', gap: '0.75rem', marginTop: '1rem', justifyContent: 'center' }}>
            <Button variant="secondary" onClick={() => setTradeMode(false)}>DONE</Button>
            <Button variant="ghost" onClick={onClose}>CLOSE</Button>
          </div>
        ) : (
          <div style={{ display: 'flex', flexWrap: 'wrap', gap: '0.5rem', marginTop: '1rem', justifyContent: 'center', alignItems: 'center' }}>
            {isAlien && alienClass && (
              <Button onClick={() => setTradeMode(true)}>TRADE</Button>
            )}
            {ship.shipID !== myShip?.shipID && hasInventory(myShip, 'itemShipScanner') && (
              <Button onClick={handleScan} disabled={scanning || telemetryAvailable}>
                {scanning ? 'SCANNING...' : telemetryAvailable ? 'SCANNED' : 'SCAN'}
              </Button>
            )}
            {ship.shipID !== myShip?.shipID && (
              <Button onClick={onHail}>HAIL</Button>
            )}
            {canShowTransfer(ship, myShip) && (
              <Button onClick={onTransfer}>TRANSFER</Button>
            )}
            {canShowAttack(ship, sectorStore.sector, myShip) && (
              <Button variant="danger" onClick={() => setAttackConfigOpen(true)} disabled={combatStore.attacking}>
                ATTACK / RAID
              </Button>
            )}
            {boardAvailable ? (
              <Button onClick={onBoard}>BOARD</Button>
            ) : ship.shipID !== myShip?.shipID && (
              <span title={boardRestriction || undefined} style={{ display: 'inline-flex' }}>
                <Button disabled>BOARD</Button>
              </span>
            )}
            {towAvailable ? (
              <Button onClick={onTow}>TOW</Button>
            ) : ship.shipID !== myShip?.shipID && (
              <span title={towRestriction || undefined} style={{ display: 'inline-flex' }}>
                <Button disabled>TOW</Button>
              </span>
            )}
            {myShip && canShowReleaseTow(ship, myShip) && (
              <Button onClick={handleReleaseTow}>RELEASE TOW</Button>
            )}
            <Button variant="ghost" onClick={onClose}>CLOSE</Button>
          </div>
        )}
      </div>

      {attackConfigOpen && (
        <AttackConfigModal
          ship={ship}
          maxFightersAvailable={myShip?.fighters || 0}
          maxFightersPerAttack={myShip ? (playerState.shipClasses[myShip.shipClassKey]?.maxFightersPerAttack || 9999999) : 0}
          raidCooldownSecondsRemaining={0}
          onAttack={handleAttack}
          onRaid={handleRaid}
          onClose={() => setAttackConfigOpen(false)}
        />
      )}

      {confirmAction && (
        <SectorumConfirmModal
          isOpen={true}
          title={confirmAction.title}
          message={confirmAction.message}
          onConfirm={confirmAction.onConfirm}
          onCancel={() => setConfirmAction(null)}
          loading={trading}
          confirmLabel="CONFIRM"
        />
      )}
    </SectorumModal>
  );
};
