import React, { useState } from 'react';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { SectorumButton } from '../../ui/SectorumButton';
import { SectorumConfirmModal } from '../../ui/SectorumConfirmModal';
import { usePlanetStore } from '../../../state/planetStore';
import { usePlayerStore, useSectorStore } from '../../../state/stores';
import { hasInventory } from '../../../models';
import {
  clampPercentage,
  getCommodityPortCapabilities,
  getImportPercentages,
  parsePercentageInput,
} from '../../../features/planet/planetTradeAgreement';

export { getCommodityPortCapabilities, getImportPercentages } from '../../../features/planet/planetTradeAgreement';

export function PlanetAdvancedTab() {
  const port = useSectorStore(state => state.sector?.port);
  const player = usePlayerStore(state => state.player);
  const { 
    landedPlanet, 
    movingPlanet, movePlanetAndShips,
    deployingRedMatter, deployRedMatterDevice,
    deactivatingRedMatter, deactivateRedMatterDevice,
    updatingTradeAgreement, setTradeAgreementDetails,
    settingMedicalPopulationControl, setMedicalPopulationControlEnabled,
  } = usePlanetStore();

  const [wormDriveModalOpen, setWormDriveModalOpen] = useState(false);
  const [wormDriveTarget, setWormDriveTarget] = useState('');
  
  const [redMatterModalOpen, setRedMatterModalOpen] = useState(false);
  const [deviceIdInput, setDeviceIdInput] = useState('');

  const [tradeActive, setTradeActive] = useState(landedPlanet?.tradeAgreementActive ?? false);
  const [fuelTradePct, setFuelTradePct] = useState(landedPlanet?.fuelTradePct ?? 0);
  const [orgTradePct, setOrgTradePct] = useState(landedPlanet?.organicsTradePct ?? 0);
  const [eqTradePct, setEqTradePct] = useState(landedPlanet?.equipmentTradePct ?? 0);
  
  const [fuelImportPct, setFuelImportPct] = useState(landedPlanet?.fuelBuyWeight ?? 0);
  const [orgImportPct, setOrgImportPct] = useState(landedPlanet?.organicsBuyWeight ?? 0);
  const [eqImportPct, setEqImportPct] = useState(landedPlanet?.equipmentBuyWeight ?? 0);

  const [fuelPort, organicsPort, equipmentPort] = getCommodityPortCapabilities(port?.portClassification);
  const hasTradePort = Boolean(port);
  const importCapabilities = React.useMemo(
    () => [fuelPort.canImport, organicsPort.canImport, equipmentPort.canImport],
    [fuelPort.canImport, organicsPort.canImport, equipmentPort.canImport],
  );

  React.useEffect(() => {
    if (landedPlanet) {
      setTradeActive(landedPlanet.tradeAgreementActive);
      setFuelTradePct(landedPlanet.fuelTradePct);
      setOrgTradePct(landedPlanet.organicsTradePct);
      setEqTradePct(landedPlanet.equipmentTradePct);
      const importPercentages = getImportPercentages(
        [landedPlanet.fuelBuyWeight, landedPlanet.organicsBuyWeight, landedPlanet.equipmentBuyWeight],
        landedPlanet.importAllocationIsPercentage,
        importCapabilities,
      );
      setFuelImportPct(importPercentages[0] ?? 0);
      setOrgImportPct(importPercentages[1] ?? 0);
      setEqImportPct(importPercentages[2] ?? 0);
    }
  }, [landedPlanet, importCapabilities]);

  if (!landedPlanet) return null;

  const handleWormDriveSubmit = async () => {
    const target = parseInt(wormDriveTarget);
    if (target > 0) {
      await movePlanetAndShips(target);
      setWormDriveModalOpen(false);
      setWormDriveTarget('');
    }
  };

  const handleRedMatterDeploy = async () => {
    const deviceId = parseInt(deviceIdInput);
    if (deviceId > 0) {
      await deployRedMatterDevice(deviceId);
      setRedMatterModalOpen(false);
      setDeviceIdInput('');
    }
  };

  const isRedMatterDeployed = landedPlanet.redMatterDeviceDeployedBy > 0;
  const importPercentageRows = [
    {
      label: 'Fuel',
      value: fuelImportPct,
      canImport: fuelPort.canImport,
      color: '#0ff',
      borderColor: 'rgba(0,255,255,0.2)',
      unsupportedMessage: 'This port does not sell fuel.',
      setValue: setFuelImportPct,
    },
    {
      label: 'Organics',
      value: orgImportPct,
      canImport: organicsPort.canImport,
      color: '#0f0',
      borderColor: 'rgba(0,255,0,0.2)',
      unsupportedMessage: 'This port does not sell organics.',
      setValue: setOrgImportPct,
    },
    {
      label: 'Equipment',
      value: eqImportPct,
      canImport: equipmentPort.canImport,
      color: '#ff0',
      borderColor: 'rgba(255,255,0,0.2)',
      unsupportedMessage: 'This port does not sell equipment.',
      setValue: setEqImportPct,
    },
  ];
  const totalImportPercentage = importPercentageRows.reduce(
    (total, row) => total + (row.canImport ? Math.max(0, row.value) : 0),
    0,
  );
  const importAllocationInvalid = totalImportPercentage > 100;
  const currentShip = player?.ships[String(player.currentShipID)] ?? null;
  const hasMedicalOfficer = hasInventory(currentShip, 'crewMedicalOfficer');
  const medicalControlAvailable = landedPlanet.medicalBonus || hasMedicalOfficer;
  const medicalControlActive = landedPlanet.medicalBonus && !landedPlanet.medicalBonusSuspended;

  const handleSaveTradeAgreement = async () => {
    if (landedPlanet) {
      await setTradeAgreementDetails(
        landedPlanet.planetID,
        fuelPort.canExport ? fuelTradePct : 0,
        organicsPort.canExport ? orgTradePct : 0,
        equipmentPort.canExport ? eqTradePct : 0,
        tradeActive,
        fuelPort.canImport ? fuelImportPct : 0,
        organicsPort.canImport ? orgImportPct : 0,
        equipmentPort.canImport ? eqImportPct : 0,
        true,
      );
    }
  };

  return (
    <div className="sectorum-planet-tab-content">
      {/* Trade Agreement */}
      <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginBottom: '1rem', display: 'flex', flexDirection: 'column' }}>
        <SectorumSectionHeader
          eyebrow="COMMERCE // LOGISTICS"
          title="Planetary Trade Agreement"
          dot
          dotColor={hasTradePort ? 'success' : 'amber'}
        />
        <div style={{ padding: '1rem', display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '2rem' }}>
          <div>
            <div className="sectorum-section-header">Export Limits (%)</div>
            <div className="font-mono text-muted text-sm" style={{ marginBottom: '1rem' }}>
              Maximum percentage of daily production to sell to the co-located starport.
            </div>
            <div style={{ display: 'grid', gridTemplateColumns: '80px 1fr', gap: '0.5rem', alignItems: 'center', marginBottom: '0.5rem' }}>
              <span className="font-mono text-sm" style={{ color: '#0ff' }}>Fuel</span>
              <input type="number" min="0" max="100" disabled={!fuelPort.canExport} title={fuelPort.canExport ? undefined : 'This port does not buy fuel.'} className="sectorum-input font-mono" value={fuelPort.canExport ? fuelTradePct : 0} onChange={e => setFuelTradePct(parsePercentageInput(e.target.value))} style={{ width: '100%', background: 'rgba(0,0,0,0.5)', border: '1px solid rgba(0,255,255,0.2)', color: '#0ff', padding: '0.25rem' }} />
            </div>
            <div style={{ display: 'grid', gridTemplateColumns: '80px 1fr', gap: '0.5rem', alignItems: 'center', marginBottom: '0.5rem' }}>
              <span className="font-mono text-sm" style={{ color: '#0f0' }}>Organics</span>
              <input type="number" min="0" max="100" disabled={!organicsPort.canExport} title={organicsPort.canExport ? undefined : 'This port does not buy organics.'} className="sectorum-input font-mono" value={organicsPort.canExport ? orgTradePct : 0} onChange={e => setOrgTradePct(parsePercentageInput(e.target.value))} style={{ width: '100%', background: 'rgba(0,0,0,0.5)', border: '1px solid rgba(0,255,0,0.2)', color: '#0f0', padding: '0.25rem' }} />
            </div>
            <div style={{ display: 'grid', gridTemplateColumns: '80px 1fr', gap: '0.5rem', alignItems: 'center' }}>
              <span className="font-mono text-sm" style={{ color: '#ff0' }}>Equipment</span>
              <input type="number" min="0" max="100" disabled={!equipmentPort.canExport} title={equipmentPort.canExport ? undefined : 'This port does not buy equipment.'} className="sectorum-input font-mono" value={equipmentPort.canExport ? eqTradePct : 0} onChange={e => setEqTradePct(parsePercentageInput(e.target.value))} style={{ width: '100%', background: 'rgba(0,0,0,0.5)', border: '1px solid rgba(255,255,0,0.2)', color: '#ff0', padding: '0.25rem' }} />
            </div>
          </div>
          <div>
            <div className="sectorum-section-header">Purchase Proceeds (%)</div>
            <div className="font-mono text-muted text-sm" style={{ marginBottom: '1rem' }}>
              Set the percentage of settled export proceeds to attempt to spend on each resource the port sells here. Percentages are independent; any unallocated proceeds remain in the planet treasury.
            </div>
            <div className="font-mono text-muted text-xs" style={{ display: 'grid', gridTemplateColumns: '80px minmax(0, 1fr) 96px', gap: '0.5rem', marginBottom: '0.35rem' }}>
              <span>RESOURCE</span>
              <span>PROCEEDS</span>
              <span style={{ textAlign: 'right' }}>ALLOCATION</span>
            </div>
            {importPercentageRows.map((row) => {
              return (
                <div key={row.label} style={{ display: 'grid', gridTemplateColumns: '80px minmax(0, 1fr) 96px', gap: '0.5rem', alignItems: 'center', marginBottom: row.label === 'Equipment' ? '1rem' : '0.5rem' }}>
                  <span className="font-mono text-sm" style={{ color: row.color }}>{row.label}</span>
                  <input
                    type="number"
                    min="0"
                    max="100"
                    step="1"
                    disabled={!row.canImport}
                    title={row.canImport ? 'Percentage of settled export proceeds to spend on this resource.' : row.unsupportedMessage}
                    aria-label={`${row.label} purchase allocation percentage`}
                    className="sectorum-input font-mono"
                    value={row.canImport ? row.value : 0}
                    onChange={e => row.setValue(clampPercentage(Number.parseInt(e.target.value, 10)))}
                    style={{ width: '100%', background: 'rgba(0,0,0,0.5)', border: `1px solid ${row.borderColor}`, color: row.color, padding: '0.25rem' }}
                  />
                  <span className="font-mono text-xs" style={{ color: row.canImport ? 'var(--sectorum-text-muted)' : 'var(--sectorum-text-dim)', textAlign: 'right' }}>
                    {row.canImport ? `${row.value}%` : 'NOT SOLD'}
                  </span>
                </div>
              );
            })}
            <div
              className="font-mono text-xs"
              style={{
                color: importAllocationInvalid ? 'var(--sectorum-danger)' : 'var(--sectorum-text-muted)',
                marginBottom: '1rem',
              }}
            >
              TOTAL IMPORT ALLOCATION: {totalImportPercentage}% / 100%
              {importAllocationInvalid ? ' — reduce the allocation before saving.' : ''}
            </div>
            {!hasTradePort && (
              <div className="font-mono text-xs" style={{ color: 'var(--sectorum-warning)', marginBottom: '1rem' }}>
                NO CO-LOCATED PORT. The agreement can be deactivated, but it cannot be activated until this planet shares a sector with a port.
              </div>
            )}
            <div style={{ display: 'flex', gap: '1rem', alignItems: 'center', justifyContent: 'space-between', borderTop: '1px solid rgba(255,255,255,0.1)', paddingTop: '1rem' }}>
              <label style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', cursor: hasTradePort || tradeActive ? 'pointer' : 'not-allowed' }}>
                <input type="checkbox" aria-label="Activate planetary trade agreement" checked={tradeActive} disabled={!hasTradePort && !tradeActive} onChange={e => setTradeActive(e.target.checked)} style={{ accentColor: '#0ff', transform: 'scale(1.2)' }} />
                <span className="font-mono text-sm">Agreement Active</span>
              </label>
              <SectorumButton
                variant="primary"
                loading={updatingTradeAgreement}
                disabled={importAllocationInvalid || (!hasTradePort && !tradeActive)}
                onClick={handleSaveTradeAgreement}
              >
                Save Settings
              </SectorumButton>
            </div>
          </div>
        </div>
      </SectorumPanel>

      <SectorumPanel className="sectorum-entity-section-panel" corners style={{ marginBottom: '1rem' }}>
        <SectorumSectionHeader
          eyebrow="CREW BENEFIT // POPULATION CONTROL"
          title="Medical Officer"
          dot
          dotColor={medicalControlActive ? 'success' : 'amber'}
        />
        <div style={{ padding: '1rem', display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: '1rem', flexWrap: 'wrap' }}>
          <div style={{ minWidth: 0, flex: '1 1 260px' }}>
            <div className="font-mono text-muted text-sm">
              Temporarily suspend the Medical Officer&apos;s population-control effect while this planet recovers from overpopulation. Reactivate it later to reduce population losses and restore normal growth tuning.
            </div>
            <div className="font-mono text-xs" style={{ marginTop: '0.6rem', color: medicalControlActive ? 'var(--sectorum-success)' : 'var(--sectorum-text-muted)' }}>
              STATUS: {!medicalControlAvailable ? 'MEDICAL OFFICER REQUIRED' : medicalControlActive ? 'ACTIVE' : landedPlanet.medicalBonusSuspended ? 'SUSPENDED' : 'READY'}
            </div>
          </div>
          <SectorumButton
            variant={medicalControlActive ? 'secondary' : 'primary'}
            loading={settingMedicalPopulationControl}
            disabled={!medicalControlAvailable}
            onClick={() => void setMedicalPopulationControlEnabled(!medicalControlActive)}
          >
            {medicalControlActive ? 'Suspend Population Control' : 'Activate Population Control'}
          </SectorumButton>
        </div>
      </SectorumPanel>

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(320px, 1fr))', gap: '1rem', alignItems: 'stretch' }}>
        {/* Worm Drive */}
        {landedPlanet.citadelLevel >= 4 && (
          <SectorumPanel className="sectorum-entity-section-panel" corners style={{ display: 'flex', flexDirection: 'column' }}>
            <SectorumSectionHeader
              eyebrow="ADVANCED // RELOCATION"
              title="Planetary Worm Drive"
              dot
              dotColor="info"
            />
            <div style={{ padding: '1rem', flex: 1, display: 'flex', flexDirection: 'column' }}>
              <div className="sectorum-planet-resource-card" style={{ display: 'flex', flexDirection: 'column', textAlign: 'center', padding: '1.5rem', flex: 1 }}>
                <div style={{ flex: 1 }}>
                  <div className="sectorum-section-header">Planetary Relocation</div>
                  <div className="font-mono text-muted text-sm" style={{ marginBottom: '1.5rem' }}>
                    Relocate this planet and all landed ships to a different sector. Requires immense fuel and specific turns based on distance.
                  </div>
                </div>

                <div style={{ display: 'flex', justifyContent: 'center' }}>
                  <SectorumButton
                    variant="primary"
                    onClick={() => setWormDriveModalOpen(true)}
                  >
                    Initiate Jump
                  </SectorumButton>
                </div>
              </div>
            </div>
          </SectorumPanel>
        )}

        {/* Red Matter */}
        <SectorumPanel className="sectorum-entity-section-panel" corners style={{ border: '1px solid rgba(255, 0, 0, 0.3)', display: 'flex', flexDirection: 'column' }}>
          <SectorumSectionHeader
            eyebrow="EXTREME DANGER // W.M.D."
            title="Red Matter Device"
            dot
            dotColor="danger"
          />
          <div style={{ padding: '1rem', flex: 1, display: 'flex', flexDirection: 'column' }}>
            <div className="sectorum-planet-resource-card" style={{ display: 'flex', flexDirection: 'column', textAlign: 'center', padding: '1.5rem', borderColor: 'rgba(255, 0, 0, 0.3)', flex: 1 }}>
              <div style={{ flex: 1 }}>
                <div className="sectorum-section-header" style={{ color: '#f55' }}>
                  {isRedMatterDeployed ? 'Red Matter Device is Active!' : 'Deploy Red Matter Device'}
                </div>
                <div className="font-mono text-muted text-sm" style={{ marginBottom: '1.5rem' }}>
                  {isRedMatterDeployed 
                    ? `This planet will be completely destroyed at ${landedPlanet.redMatterDeviceExplodes}.` 
                    : 'Deploying this device will initiate an irreversible countdown to planetary destruction.'}
                </div>
              </div>
              
              <div style={{ display: 'flex', justifyContent: 'center' }}>
                {isRedMatterDeployed ? (
                  <SectorumButton
                    variant="primary"
                    loading={deactivatingRedMatter}
                    onClick={() => deactivateRedMatterDevice()}
                  >
                    Deactivate Device
                  </SectorumButton>
                ) : (
                  <SectorumButton
                    variant="danger"
                    onClick={() => setRedMatterModalOpen(true)}
                  >
                    Deploy Device
                  </SectorumButton>
                )}
              </div>
            </div>
          </div>
        </SectorumPanel>
      </div>

      {/* Worm Drive Confirmation Modal */}
      {landedPlanet.citadelLevel >= 4 && (
        <SectorumConfirmModal
          isOpen={wormDriveModalOpen}
          title="WORM DRIVE INITIATION"
          message="Enter the target sector for relocation. Warning: This will break any existing trade agreements!"
          confirmLabel="Engage Worm Drive"
          onConfirm={handleWormDriveSubmit}
          onCancel={() => {
            setWormDriveModalOpen(false);
            setWormDriveTarget('');
          }}
          confirmVariant="danger"
          loading={movingPlanet}
        >
          <div style={{ marginTop: '1rem' }}>
            <input
              type="number"
              min={1}
              className="sectorum-input font-mono"
              style={{
                width: '100%',
                background: 'rgba(0, 0, 0, 0.5)',
                border: '1px solid rgba(0, 255, 255, 0.2)',
                color: '#0ff',
                padding: '0.5rem',
              }}
              value={wormDriveTarget}
              onChange={e => setWormDriveTarget(e.target.value)}
              placeholder="Target Sector #"
              autoFocus
            />
          </div>
        </SectorumConfirmModal>
      )}

      {/* Red Matter Confirmation Modal */}
      <SectorumConfirmModal
        isOpen={redMatterModalOpen}
        title="DEPLOY RED MATTER DEVICE"
        message="WARNING: Deploying a Red Matter Device will initiate a countdown that destroys the planet, all citadel upgrades, colonists, and landed ships. Enter the Device ID from your ship's inventory to proceed."
        confirmLabel="Authorize Deployment"
        onConfirm={handleRedMatterDeploy}
        onCancel={() => {
          setRedMatterModalOpen(false);
          setDeviceIdInput('');
        }}
        confirmVariant="danger"
        loading={deployingRedMatter}
      >
        <div style={{ marginTop: '1rem' }}>
          <input
            type="number"
            min={1}
            className="sectorum-input font-mono"
            style={{
              width: '100%',
              background: 'rgba(0, 0, 0, 0.5)',
              border: '1px solid rgba(255, 0, 0, 0.5)',
              color: '#f55',
              padding: '0.5rem',
            }}
            value={deviceIdInput}
            onChange={e => setDeviceIdInput(e.target.value)}
            placeholder="Red Matter Device ID"
            autoFocus
          />
        </div>
      </SectorumConfirmModal>
    </div>
  );
}
