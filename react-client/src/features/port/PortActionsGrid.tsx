import React, { useState } from 'react';
import { getPortFacilities } from './utils/portFacilities';
import { Player, Ship, PortSummary, Sector, Galaxy, calculatePortValue } from '../../models';
import { SectorumButton } from '../../components/ui/SectorumButton';
import { SectorumCard } from '../../components/ui/SectorumCard';
import { sectorumApi } from '../../api/client';
import { useCommunicationsStore } from '../../state/stores';
import { RobCreditsModal } from './RobCreditsModal';
import { StealHoldsModal } from './StealHoldsModal';
import { RenamePortModal } from './RenamePortModal';
import { SectorumConfirmModal } from '../../components/ui/SectorumConfirmModal';
import { UpgradePortModal } from '../sector-actions/UpgradePortModal';
import { PveContractBoardView } from './PveContractBoardView';
import { getPendingPortUpgradeDaysRemaining } from './utils/portStatus';

interface PortActionsGridProps {
  player: Player;
  ship: Ship;
  port: PortSummary;
  sector: Sector;
  galaxy: Galaxy;
  onRefreshPort: () => void;
}

export function PortActionsGrid({ player, ship, port, sector, galaxy, onRefreshPort }: PortActionsGridProps) {
  const addLog = useCommunicationsStore((state: any) => state.addLog);

  const [isRobModalOpen, setIsRobModalOpen] = useState(false);
  const [isStealModalOpen, setIsStealModalOpen] = useState(false);
  const [isRenameModalOpen, setIsRenameModalOpen] = useState(false);
  
  const [isUpgradeConfirmOpen, setIsUpgradeConfirmOpen] = useState(false);
  const [isBuyConfirmOpen, setIsBuyConfirmOpen] = useState(false);
  const [isSellConfirmOpen, setIsSellConfirmOpen] = useState(false);
  const [isContractBoardOpen, setIsContractBoardOpen] = useState(false);

  // Constants / Logic parameters
  const isOwner = port.owningPlayerID === player.playerID;
  const facilities = getPortFacilities(port);
  const isStandardPort = !facilities.isSpecialPort;
  const pveContractsAvailable = !galaxy.pvpEnabled
    && Number(galaxy.properties?.pveThreatLevel ?? 0) > 0;
  
  const robStealAlignmentThreshold = Number(galaxy.properties?.robStealAlignmentThreshold ?? -100);
  const turnsToRobSteal = Number(galaxy.properties?.turnsToRobSteal ?? 1);
  const turnsToUpgradePort = Number(galaxy.properties?.turnsToUpgradePort ?? 1);
  const turnsToBuySellPort = Number(galaxy.properties?.turnsToBuySellPort ?? 1);

  // ROB CREDITS Logic
  const canRobAlignment = player.alignment <= robStealAlignmentThreshold;
  const hasTurnsToRob = player.turnsLeft >= turnsToRobSteal;
  const hasRobbableCredits = (port.robbableCredits ?? 0) > 0;
  
  let robDisabledReason = '';
  if (!isStandardPort) robDisabledReason = 'SPECIAL PORTS CANNOT BE ROBBED';
  else if (!hasRobbableCredits) robDisabledReason = 'PORT HAS NO CREDITS';
  else if (!canRobAlignment) robDisabledReason = `ALIGNMENT MUST BE AT OR BELOW ${robStealAlignmentThreshold}`;
  else if (!hasTurnsToRob) robDisabledReason = `NOT ENOUGH TURNS (REQUIRES ${turnsToRobSteal})`;

  // STEAL HOLDS Logic
  let stealDisabledReason = '';
  if (!isStandardPort) stealDisabledReason = 'SPECIAL PORTS CANNOT BE STOLEN FROM';
  else if (!canRobAlignment) stealDisabledReason = `ALIGNMENT MUST BE AT OR BELOW ${robStealAlignmentThreshold}`;
  else if (!hasTurnsToRob) stealDisabledReason = `NOT ENOUGH TURNS (REQUIRES ${turnsToRobSteal})`;

  // UPGRADE PORT Logic
  const maxPortUpgradeDays = Number(galaxy.properties?.maxPortUpgradeDays ?? 10);
  const portUpgradeCost = Number(galaxy.properties?.portUpgradeCost ?? 500000000);
  const maxPortUpgradesPerPurchase = Number(galaxy.properties?.maxPortUpgradesPerPurchase ?? 5);

  const pendingUpgradeDays = getPendingPortUpgradeDaysRemaining(port);
  const availableUpgradeDays = maxPortUpgradeDays - pendingUpgradeDays;
  let maxUpgrades = Math.min(maxPortUpgradesPerPurchase, availableUpgradeDays);
  if ((port.portBuildDaysRemaining ?? 0) > 0) maxUpgrades = 0;
  if (maxUpgrades < 0) maxUpgrades = 0;
  
  const upgradeCost = isOwner ? portUpgradeCost * 0.8 : portUpgradeCost;
  
  let upgradeDisabledReason = '';
  if (!isStandardPort) upgradeDisabledReason = 'SPECIAL PORTS CANNOT BE UPGRADED';
  else if (ship.credits < upgradeCost) upgradeDisabledReason = `NOT ENOUGH CREDITS ($${upgradeCost.toLocaleString()} NEEDED)`;
  else if (player.turnsLeft < turnsToUpgradePort) upgradeDisabledReason = `NOT ENOUGH TURNS (REQUIRES ${turnsToUpgradePort})`;
  else if ((port.portBuildDaysRemaining ?? 0) > 0) upgradeDisabledReason = 'PORT IS STILL UNDER CONSTRUCTION';
  else if (maxUpgrades <= 0) upgradeDisabledReason = `PORT UPGRADE QUEUE FULL (${maxPortUpgradeDays} DAYS MAX)`;

  // BUY PORT Logic
  const portValue = calculatePortValue(port, galaxy);
  const portPurchasePrice = portValue;
  const isForSale = port.owningPlayerID === 0;
  let buyDisabledReason = '';
  if (!isStandardPort) buyDisabledReason = 'SPECIAL PORTS CANNOT BE BOUGHT';
  else if (sector.safeZone) buyDisabledReason = 'CANNOT BUY PORTS IN IMPERIAL SPACE OR SAFE ZONES';
  else if (!isForSale) buyDisabledReason = 'PORT IS NOT FOR SALE';
  else if (isOwner) buyDisabledReason = 'YOU ALREADY OWN THIS PORT';
  else if (ship.credits < portPurchasePrice) buyDisabledReason = `NOT ENOUGH CREDITS ($${portPurchasePrice.toLocaleString()} NEEDED)`;
  else if (player.turnsLeft < turnsToBuySellPort) buyDisabledReason = `NOT ENOUGH TURNS (REQUIRES ${turnsToBuySellPort})`;

  // SELL PORT Logic
  const portSaleFactor = Number(galaxy.properties?.portSaleFactor ?? 50);
  const portSalePrice = Math.floor(portValue * (portSaleFactor / 100.0));
  let sellDisabledReason = '';
  if (!isStandardPort) sellDisabledReason = 'SPECIAL PORTS CANNOT BE SOLD';
  else if (!isOwner) sellDisabledReason = 'YOU DO NOT OWN THIS PORT';
  else if (player.turnsLeft < turnsToBuySellPort) sellDisabledReason = `NOT ENOUGH TURNS (REQUIRES ${turnsToBuySellPort})`;

  // RENAME PORT Logic
  let renameDisabledReason = '';
  if (!isStandardPort) renameDisabledReason = 'SPECIAL PORTS CANNOT BE RENAMED';
  else if (!isOwner) renameDisabledReason = 'YOU DO NOT OWN THIS PORT';

  // WITHDRAW PROFIT Logic
  const withdrawDisabledReason = (isOwner && port.ownerProfitCredits && port.ownerProfitCredits > 0) ? '' : 'NO PROFIT TO WITHDRAW OR NOT OWNER';

  // Actions
  const handleRobCredits = async (credits: number) => {
    setIsRobModalOpen(false);
    try {
      const res = await sectorumApi.port.robPortCredits(galaxy.galaxyID, ship.shipID, port.portID, sector.sectorNumber, credits);
      addLog({ type: 'success', title: 'HEIST COMPLETE', message: res });
      onRefreshPort();
    } catch (err: any) {
      addLog({ type: 'error', title: 'HEIST FAILED', message: err.message });
    }
  };

  const handleStealHolds = async (fuel: number, organics: number, equipment: number) => {
    setIsStealModalOpen(false);
    try {
      const res = await sectorumApi.port.stealPortHolds(galaxy.galaxyID, ship.shipID, port.portID, sector.sectorNumber, fuel, organics, equipment);
      addLog({ type: 'success', title: 'HEIST COMPLETE', message: res });
      onRefreshPort();
    } catch (err: any) {
      addLog({ type: 'error', title: 'HEIST FAILED', message: err.message });
    }
  };

  const handleRenamePort = async (newName: string) => {
    setIsRenameModalOpen(false);
    try {
      const res = await sectorumApi.port.renamePort(galaxy.galaxyID, ship.shipID, sector.sectorNumber, port.portID, newName);
      addLog({ type: 'success', title: 'PORT RENAMED', message: res });
      onRefreshPort();
    } catch (err: any) {
      addLog({ type: 'error', title: 'RENAME FAILED', message: err.message });
    }
  };

  const handleBuyPort = async () => {
    setIsBuyConfirmOpen(false);
    try {
      const res = await sectorumApi.port.buyPort(galaxy.galaxyID, ship.shipID, port.portID, sector.sectorNumber);
      addLog({ type: 'success', title: 'PORT PURCHASED', message: res });
      onRefreshPort();
    } catch (err: any) {
      addLog({ type: 'error', title: 'PURCHASE FAILED', message: err.message });
    }
  };

  const handleSellPort = async () => {
    setIsSellConfirmOpen(false);
    try {
      const res = await sectorumApi.port.sellPort(galaxy.galaxyID, ship.shipID, port.portID, sector.sectorNumber);
      addLog({ type: 'success', title: 'PORT SOLD', message: res });
      onRefreshPort();
    } catch (err: any) {
      addLog({ type: 'error', title: 'SALE FAILED', message: err.message });
    }
  };

  const handleWithdrawProfit = async () => {
    try {
      const res = await sectorumApi.port.withdrawPortOwnerProfit(galaxy.galaxyID, ship.shipID, port.portID, sector.sectorNumber, port.ownerProfitCredits || 0);
      addLog({ type: 'success', title: 'PROFIT WITHDRAWN', message: res });
      onRefreshPort();
    } catch (err: any) {
      addLog({ type: 'error', title: 'WITHDRAW FAILED', message: err.message });
    }
  };

  return (
    <>
      <SectorumCard className="p-4">
        <h3 className="text-sm font-mono text-muted mb-4 border-b border-primary/20 pb-2">PORT ACTIONS</h3>
        
        <div className="sectorum-port-actions-grid">
          <SectorumButton
            variant="ghost"
            style={{ padding: '0.75rem', height: 'auto' }}
            disabled={!!robDisabledReason}
            title={robDisabledReason}
            onClick={() => setIsRobModalOpen(true)}
          >
            ROB CREDITS
          </SectorumButton>

          <SectorumButton
            variant="ghost"
            style={{ padding: '0.75rem', height: 'auto' }}
            disabled={!!stealDisabledReason}
            title={stealDisabledReason}
            onClick={() => setIsStealModalOpen(true)}
          >
            STEAL HOLDS
          </SectorumButton>

          <SectorumButton
            variant="ghost"
            style={{ padding: '0.75rem', height: 'auto' }}
            disabled={!!withdrawDisabledReason}
            title={withdrawDisabledReason}
            onClick={handleWithdrawProfit}
          >
            WITHDRAW PROFIT
          </SectorumButton>

          <SectorumButton
            variant="primary"
            style={{ padding: '0.75rem', height: 'auto' }}
            disabled={!!upgradeDisabledReason}
            title={upgradeDisabledReason}
            onClick={() => setIsUpgradeConfirmOpen(true)}
          >
            UPGRADE PORT
          </SectorumButton>

          <SectorumButton
            variant="ghost"
            style={{ padding: '0.75rem', height: 'auto' }}
            disabled={!!buyDisabledReason}
            title={buyDisabledReason}
            onClick={() => setIsBuyConfirmOpen(true)}
          >
            BUY PORT
          </SectorumButton>

          <SectorumButton
            variant="ghost"
            style={{ padding: '0.75rem', height: 'auto' }}
            disabled={!!sellDisabledReason}
            title={sellDisabledReason}
            onClick={() => setIsSellConfirmOpen(true)}
          >
            SELL PORT
          </SectorumButton>

          <SectorumButton
            variant="ghost"
            style={{ padding: '0.75rem', height: 'auto' }}
            disabled={!!renameDisabledReason}
            title={renameDisabledReason}
            onClick={() => setIsRenameModalOpen(true)}
          >
            RENAME PORT
          </SectorumButton>

          {pveContractsAvailable && (
            <SectorumButton
              variant="ghost"
              style={{ padding: '0.75rem', height: 'auto' }}
              onClick={() => setIsContractBoardOpen(!isContractBoardOpen)}
            >
              CONTRACT BOARD
            </SectorumButton>
          )}
        </div>
      </SectorumCard>

      {isContractBoardOpen && (
        <PveContractBoardView onClose={() => setIsContractBoardOpen(false)} />
      )}

      <RobCreditsModal
        isOpen={isRobModalOpen}
        onClose={() => setIsRobModalOpen(false)}
        onConfirm={handleRobCredits}
        maxCredits={port.robbableCredits ?? 0}
      />

      <StealHoldsModal
        isOpen={isStealModalOpen}
        onClose={() => setIsStealModalOpen(false)}
        onConfirm={handleStealHolds}
        maxFuel={port.fuelOnPort}
        maxOrganics={port.organicsOnPort}
        maxEquipment={port.equipmentOnPort}
        emptyHolds={(ship.totalHolds - ship.fuelHolds - ship.organicsHolds - ship.equipmentHolds - ship.colonistHolds) > 0 ? (ship.totalHolds - ship.fuelHolds - ship.organicsHolds - ship.equipmentHolds - ship.colonistHolds) : 0}
      />

      <RenamePortModal
        isOpen={isRenameModalOpen}
        onClose={() => setIsRenameModalOpen(false)}
        onConfirm={handleRenamePort}
        currentName={port.portName}
      />

      <UpgradePortModal
        isOpen={isUpgradeConfirmOpen}
        onClose={() => setIsUpgradeConfirmOpen(false)}
      />

      <SectorumConfirmModal
        isOpen={isBuyConfirmOpen}
        onClose={() => setIsBuyConfirmOpen(false)}
        onConfirm={handleBuyPort}
        title="BUY PORT"
        message={`Purchase this port for $${portPurchasePrice.toLocaleString()}?`}
        confirmText="BUY"
      />

      <SectorumConfirmModal
        isOpen={isSellConfirmOpen}
        onClose={() => setIsSellConfirmOpen(false)}
        onConfirm={handleSellPort}
        title="SELL PORT"
        message={`Sell this port to the Intergalactic Bank for $${portSalePrice.toLocaleString()}?`}
        confirmText="SELL"
        isDanger
      />
    </>
  );
}
