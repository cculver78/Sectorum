import React, { useState } from 'react';
import type { Ship } from '../../../models';
import { usePortStore } from '../../../state/portStore';
import { usePlayerStore } from '../../../state/stores';
import { useSessionStore } from '../../../state/stores';
import { useGalaxyStore } from '../../../state/stores';
import { SectorumButton } from '../../../components/ui/SectorumButton';
import { sectorumApi } from '../../../api/client';
import { ProtocolCodes } from '../../../api/protocolCodes';
import { useNoticeStore } from '../../../state/noticeStore';
import { calculateShipSaleBreakdown } from './shipSaleValue';

export interface ServicesPanelProps {
  ship: Ship;
  renamePrice: number;
}

export const ServicesPanel: React.FC<ServicesPanelProps> = ({ ship, renamePrice }) => {
  const { repairShip, sellShip, repairingShip, sellingShip } = usePortStore();
  const player = usePlayerStore((state) => state.player);
  const shipClasses = usePlayerStore((state) => state.shipClasses);
  const activeGalaxyId = useGalaxyStore((state) => state.activeGalaxyId);
  const galaxy = useGalaxyStore((state) => state.galaxies.find((entry) => entry.galaxyID === activeGalaxyId));
  const reloadPlayer = usePlayerStore((state) => state.load);
  const sessionGuid = useSessionStore((state) => state.sessionGuid);
  const addNotice = useNoticeStore((state) => state.addNotice);

  const [selectedShipId, setSelectedShipId] = useState<number | null>(null);
  const [newShipName, setNewShipName] = useState(ship.shipName);
  const [renamingShip, setRenamingShip] = useState(false);
  const [renameError, setRenameError] = useState('');

  if (!player) return null;

  const eligibleShips = Object.values(player.ships).filter((candidate) =>
    candidate.shipID !== ship.shipID &&
    candidate.shipID !== player.currentShipID &&
    !candidate.piloted &&
    candidate.currentSectorNumber === ship.currentSectorNumber &&
    candidate.currentPlanetID === 0,
  );

  const selectedShip = selectedShipId === null ? null : player.ships[String(selectedShipId)];

  const getShipClass = (candidate: Ship) => shipClasses?.[candidate.shipClassKey]
    || Object.values(shipClasses ?? {}).find((shipClass) => shipClass.key.toLowerCase() === candidate.shipClassKey.toLowerCase());

  const getSaleBreakdown = (candidate: Ship) => calculateShipSaleBreakdown(
    candidate,
    getShipClass(candidate),
    galaxy?.properties,
  );
  const selectedSaleBreakdown = selectedShip ? getSaleBreakdown(selectedShip) : null;

  const isBusy = repairingShip || sellingShip || renamingShip;
  const effectiveRenamePrice = ship.freeNameChangeUsed ? renamePrice : 0;

  const handleRename = async () => {
    const trimmedName = newShipName.trim();
    setRenameError('');

    if (!trimmedName) {
      setRenameError('Enter a ship name.');
      return;
    }
    if (trimmedName.length > 100) {
      setRenameError('Ship names cannot exceed 100 characters.');
      return;
    }
    if (trimmedName.toLocaleLowerCase() === ship.shipName.toLocaleLowerCase()) {
      setRenameError('Choose a different ship name.');
      return;
    }
    if (ship.credits < effectiveRenamePrice) {
      setRenameError(`This rename costs $${effectiveRenamePrice.toLocaleString()}; your ship does not have enough credits.`);
      return;
    }

    setRenamingShip(true);
    try {
      const result = await sectorumApi.ship.reRegisterShip(
        ship.galaxyID,
        ship.shipID,
        trimmedName,
        sessionGuid,
      );
      if (result === ProtocolCodes.SUCCESS) {
        await reloadPlayer(ship.galaxyID);
        setNewShipName(trimmedName);
        addNotice({ type: 'success', message: `Ship re-registered as ${trimmedName}.` });
      } else if (result === ProtocolCodes.NAME_ALREADY_EXISTS) {
        setRenameError('That ship name is already taken.');
      } else if (result === ProtocolCodes.NOT_ENOUGH_CREDITS) {
        setRenameError('Your ship does not have enough credits.');
      } else {
        setRenameError('Unable to re-register this ship.');
      }
    } catch (error) {
      setRenameError(error instanceof Error ? error.message : 'Unable to re-register this ship.');
    } finally {
      setRenamingShip(false);
    }
  };

  const handleRepair = async () => {
    if (!selectedShipId || !selectedShip?.disabled) return;
    const success = await repairShip(selectedShipId);
    if (success) {
      setSelectedShipId(null);
    }
  };

  const handleSell = async () => {
    if (!selectedShipId) return;
    const hasCargo = selectedShip && (selectedShip.fuelHolds > 0 || selectedShip.organicsHolds > 0 || selectedShip.equipmentHolds > 0 || selectedShip.colonistHolds > 0 || selectedShip.inventory.some((item) => !['itemEscapePod', 'itemTrackerRemoval', 'itemReregisterShip', 'itemQuantumTunneler', 'itemPlanetScanner', 'itemCloakingDevice', 'itemSpectrographicScanner', 'itemGravityScanner', 'itemReregisterName', 'itemShipScanner', 'itemWormDrive', 'itemNavSentinel'].includes(item.itemKey)));
    const contentsWarning = selectedShip && (selectedShip.credits > 0 || hasCargo)
      ? ` Carried credits ($${selectedShip.credits.toLocaleString()}) are added to your payout.${hasCargo ? ' Remaining cargo and movable items will be lost.' : ''}`
      : '';
    if (!window.confirm(`Sell this vessel to the Shipyard? This cannot be undone, and the server will calculate the final payout.${contentsWarning}`)) {
      return;
    }
    const success = await sellShip(selectedShipId);
    if (success) {
      setSelectedShipId(null);
    }
  };

  return (
    <div className="sectorum-services-panel">
      <div className="sectorum-stardock-grid sectorum-stardock-grid-two">
        <div className="sectorum-stardock-card sectorum-stardock-service-card active">
          <h5>Re-register Active Ship</h5>
          <p className="sectorum-text-muted">
            Rename {ship.shipName}. {effectiveRenamePrice === 0
              ? 'Your first rename is free.'
              : `Registration fee: $${effectiveRenamePrice.toLocaleString()}.`}
          </p>
          <div className="sectorum-stardock-actions">
            <input
              className="sectorum-form-control"
              type="text"
              value={newShipName}
              onChange={(event) => setNewShipName(event.target.value)}
              maxLength={100}
              aria-label="New ship name"
              disabled={isBusy}
            />
            <SectorumButton
              variant="primary"
              onClick={() => void handleRename()}
              loading={renamingShip}
              disabled={isBusy}
            >
              Rename Ship
            </SectorumButton>
          </div>
          {renameError && <div className="sectorum-form-error" role="alert">{renameError}</div>}
        </div>

        <div className="sectorum-stardock-card sectorum-stardock-service-card">
          <h5>Other Vessel Services</h5>
          <p className="sectorum-text-muted">
            Unpiloted vessels in this sector can be sold. Disabled vessels can also be repaired.
            The active vessel cannot be sold or repaired here.
          </p>

          {eligibleShips.length === 0 ? (
            <div className="sectorum-empty-state">
              No eligible unpiloted vessels found in this sector.
            </div>
          ) : eligibleShips.map((s) => (
            <div key={s.shipID} className={`sectorum-stardock-card sectorum-stardock-vessel-card ${selectedShipId === s.shipID ? 'active' : ''}`} style={{ marginTop: '0.75rem', height: 'auto' }}>
              <div className="sectorum-stardock-vessel-summary">
                <div>
                  <h5>{s.shipName || `Ship #${s.shipID}`}</h5>
                  <div className="font-mono text-muted text-sm">
                    {getShipClass(s)?.name || s.shipClassKey} · {s.disabled ? 'DISABLED' : 'OPERATIONAL'}
                  </div>
                  <div className="font-mono text-warning text-sm">
                    Shipyard sale value: ${getSaleBreakdown(s).totalValue.toLocaleString()}
                  </div>
                </div>
                <SectorumButton
                  size="sm"
                  variant={selectedShipId === s.shipID ? 'primary' : 'secondary'}
                  onClick={() => setSelectedShipId(s.shipID)}
                  disabled={isBusy}
                >
                  Select
                </SectorumButton>
              </div>
            </div>
          ))}

          {selectedShipId && (
            <div className="sectorum-stardock-purchase active" style={{ marginTop: '1rem' }}>
              <h5>Selected Vessel Operations: {selectedShip?.shipName || `Ship #${selectedShipId}`}</h5>
              <p className="sectorum-text-muted" style={{ marginBottom: '1rem' }}>
                Choose an available operation for this vessel. Final pricing is calculated authoritatively by the server.
              </p>
              {selectedSaleBreakdown && (
                <div className="sectorum-stardock-sale-summary">
                  <span>Estimated shipyard sale value</span>
                  <strong>${selectedSaleBreakdown.totalValue.toLocaleString()}</strong>
                  <small>
                    Hull: ${selectedSaleBreakdown.hullValue.toLocaleString()} · Bound equipment: ${selectedSaleBreakdown.boundEquipmentValue.toLocaleString()} · Carried credits: ${selectedSaleBreakdown.carriedCredits.toLocaleString()}
                  </small>
                </div>
              )}
              <div className="sectorum-stardock-actions">
                <SectorumButton
                  variant="primary"
                  onClick={handleRepair}
                  loading={repairingShip}
                  disabled={isBusy || !selectedShip?.disabled}
                >
                  Repair Vessel
                </SectorumButton>
                <SectorumButton
                  variant="danger"
                  onClick={handleSell}
                  loading={sellingShip}
                  disabled={isBusy}
                >
                  Sell to Shipyard
                </SectorumButton>
              </div>
            </div>
          )}
        </div>
      </div>
    </div>
  );
};
