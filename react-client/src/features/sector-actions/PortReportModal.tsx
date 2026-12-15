import { useState } from 'react';
import { currentShipFor, type PortSummary, type Sector } from '../../models';
import { useMapStore } from '../../state/mapStore';
import { usePlayerStore, useSessionStore } from '../../state/stores';
import { sectorumApi } from '../../api/client';
import { SectorumModal } from '../../components/ui/SectorumModal';
import { SectorumButton } from '../../components/ui/SectorumButton';

interface Props {
  isOpen: boolean;
  onClose: () => void;
}

type CommodityKey = 'fuel' | 'organics' | 'equipment';

interface CommodityReportRow {
  key: CommodityKey;
  name: string;
  status: string;
  supply: number;
  capacity: number;
  price?: number;
  onboard: number;
}

const PORT_TYPE_STANDARD = 1;
const PORT_TYPE_CLASS_0 = 2;
const PORT_TYPE_STARDOCK = 3;

function isPortBuying(marketType: number | undefined, classificationCode: string): boolean {
  if (marketType === 1) return true;
  if (marketType === 2) return false;
  return classificationCode.toUpperCase() === 'B';
}

function getCommodityPrice(
  port: PortSummary,
  key: CommodityKey,
  portIsBuying: boolean,
  genericPrice: number | undefined = port[`${key}Price`],
): number | undefined {
  if (genericPrice !== undefined && genericPrice > 0) return genericPrice;

  // Directional prices are retained for older/partial sector payloads. The
  // server remains authoritative; these are display fallbacks only.
  const directionalPrice = port[`${key}${portIsBuying ? 'Sell' : 'Buy'}Price`];
  return directionalPrice !== undefined && directionalPrice > 0 ? directionalPrice : undefined;
}

function getCommodityRows(port: PortSummary, ship: ReturnType<typeof currentShipFor>): CommodityReportRow[] {
  const classification = (port.portClassification || '').toUpperCase();
  const definitions: Array<{
    key: CommodityKey;
    name: string;
    marketType?: number;
    code: string;
    supply: number;
    capacity: number;
    price: number | undefined;
    onboard: number;
  }> = [
    {
      key: 'fuel',
      name: 'Fuel Ore',
      marketType: port.fuelMarketType,
      code: classification[0] || '',
      supply: port.fuelOnPort,
      capacity: port.fuelMaxHolds,
      price: port.fuelPrice,
      onboard: ship?.fuelHolds ?? 0,
    },
    {
      key: 'organics',
      name: 'Organics',
      marketType: port.organicsMarketType,
      code: classification[1] || '',
      supply: port.organicsOnPort,
      capacity: port.organicsMaxHolds,
      price: port.organicsPrice,
      onboard: ship?.organicsHolds ?? 0,
    },
    {
      key: 'equipment',
      name: 'Equipment',
      marketType: port.equipmentMarketType,
      code: classification[2] || '',
      supply: port.equipmentOnPort,
      capacity: port.equipmentMaxHolds,
      price: port.equipmentPrice,
      onboard: ship?.equipmentHolds ?? 0,
    },
  ];

  return definitions.map((item) => {
    const portIsBuying = isPortBuying(item.marketType, item.code);
    return {
      key: item.key,
      name: item.name,
      status: portIsBuying ? 'BUYING' : 'SELLING',
      supply: item.supply,
      capacity: item.capacity,
      price: getCommodityPrice(port, item.key, portIsBuying, item.price),
      onboard: item.onboard,
    };
  });
}

function formatCredits(value: number | undefined): string {
  return value === undefined ? 'UNAVAILABLE' : `$${value.toLocaleString()}`;
}

export function PortReportModal({ isOpen, onClose }: Props) {
  const [targetSector, setTargetSector] = useState<string>('');
  const [result, setResult] = useState<Sector | string | null>(null);
  const [working, setWorking] = useState(false);

  const player = usePlayerStore(state => state.player);
  const sessionGuid = useSessionStore(state => state.sessionGuid);
  const mapHasLoaded = useMapStore(state => state.hasLoaded);
  const visitedSectors = useMapStore(state => state.visitedSectors);

  const handleGetReport = async () => {
    if (!targetSector || !player) return;
    const sectorNumber = Number(targetSector);
    if (!Number.isInteger(sectorNumber) || sectorNumber <= 0) {
      setResult('Enter a valid sector number.');
      return;
    }
    if (!mapHasLoaded) {
      setResult('KNOWN SECTOR DATA IS STILL LOADING. PLEASE TRY AGAIN.');
      return;
    }
    if (!visitedSectors.some((sector) => sector.sectorNumber === sectorNumber)) {
      setResult('UNKNOWN SECTOR! YOU CAN ONLY GET A PORT REPORT FOR A SECTOR YOU HAVE VISITED.');
      return;
    }

    setWorking(true);
    try {
      const res = await sectorumApi.getSector(player.galaxyID, sectorNumber, sessionGuid);
      setResult(res);
    } catch (e: any) {
      setResult(e.message || 'Error fetching port report');
    } finally {
      setWorking(false);
    }
  };

  const closeAndReset = () => {
    setResult(null);
    setTargetSector('');
    onClose();
  };

  return (
    <SectorumModal
      isOpen={isOpen}
      onClose={closeAndReset}
      title="Port Report"
      eyebrow="COMMUNICATIONS"
      maxWidth="600px"
    >
      <div className="sectorum-modal-body">
        {!result ? (
          <>
            <p className="text-muted" style={{ marginBottom: '1rem' }}>
              Enter a previously visited sector to view its current stock and prices.
            </p>
            <input
              type="number"
              value={targetSector}
              onChange={(e) => setTargetSector(e.target.value)}
              className="sectorum-input"
              style={{ width: '100%', padding: '0.5rem', marginBottom: '1rem' }}
              placeholder="Sector Number"
            />
            <div className="sectorum-modal-actions" style={{ justifyContent: 'flex-end' }}>
              <SectorumButton onClick={handleGetReport} disabled={!targetSector || working} variant="primary">
                {working ? 'FETCHING...' : 'GET REPORT'}
              </SectorumButton>
            </div>
          </>
        ) : (
          <>
            {typeof result === 'string' ? (
              <pre className="sectorum-port-report-error">
                {result}
              </pre>
            ) : (
              <div className="sectorum-port-report">
                {result.port ? <PortReportDetails sector={result} playerId={player?.playerID} /> : <p>No port in this sector.</p>}
              </div>
            )}
            <div className="sectorum-modal-actions">
              <SectorumButton onClick={closeAndReset}>CLOSE</SectorumButton>
            </div>
          </>
        )}
      </div>
    </SectorumModal>
  );
}

function PortReportDetails({ sector, playerId }: { sector: Sector; playerId?: number }) {
  const port = sector.port!;
  const player = usePlayerStore(state => state.player);
  const ship = player ? currentShipFor(player) : null;
  const classification = (port.portClassification || '').toUpperCase();
  const isClass0 = port.portType === PORT_TYPE_CLASS_0 || classification === 'CLASS-0';
  const isStardock = port.portType === PORT_TYPE_STARDOCK || classification === 'STARDOCK';
  const isStandard = port.portType === PORT_TYPE_STANDARD;
  const commodityRows = getCommodityRows(port, ship);
  const specialPrices = [
    ['HOLDS', port.holdsPrice],
    ['SHIELDS', port.shieldsPrice],
    ['FIGHTERS', port.fightersPrice],
  ] as const;

  return (
    <>
      <div className="sectorum-port-report-heading">
        <div>
          <span className="sectorum-eyebrow">PORT REPORT // SECTOR {sector.sectorNumber}</span>
          <h3>{port.portName}</h3>
        </div>
        <span className="sectorum-port-report-type">TYPE {port.portType} · {port.portClassification || 'UNKNOWN'}</span>
      </div>

      {isStandard && (
        <div className="sectorum-port-report-table-wrap">
          <table className="sectorum-port-report-table">
            <thead>
              <tr>
                <th>ITEM</th>
                <th>STATUS</th>
                <th>ON PORT</th>
                <th>PRICE</th>
                <th>ONBOARD</th>
              </tr>
            </thead>
            <tbody>
              {commodityRows.map((item) => (
                <tr key={item.key}>
                  <th scope="row">{item.name}</th>
                  <td>{item.status}</td>
                  <td>{item.supply.toLocaleString()} / {item.capacity.toLocaleString()}</td>
                  <td className="sectorum-port-report-price">{formatCredits(item.price)}</td>
                  <td>{item.onboard.toLocaleString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      {isClass0 && (
        <div className="sectorum-port-report-special-prices">
          {specialPrices.map(([label, price]) => (
            <div key={label}>
              <span>{label}</span>
              <strong>{formatCredits(price)}</strong>
            </div>
          ))}
        </div>
      )}

      {isStardock && (
        <p className="sectorum-port-report-note">STARDOCK IS RETAIL HUB OF THE GALAXY. NOTHING SPECIAL TO REPORT REGARDING PRICES.</p>
      )}

      {!isStandard && !isClass0 && !isStardock && (
        <p className="sectorum-port-report-note">No commodity pricing report is available for this port type.</p>
      )}

      {isStandard && (
        <div className="sectorum-port-report-metrics">
          <div><span>TRADE LIQUIDITY</span><strong>GUARANTEED</strong></div>
          <div><span>ROBBABLE CREDITS</span><strong>{formatCredits(port.robbableCredits)}</strong></div>
          {playerId !== undefined && port.owningPlayerID === playerId && (
            <div><span>OWNER PROFIT</span><strong>{formatCredits(port.ownerProfitCredits)}</strong></div>
          )}
        </div>
      )}
    </>
  );
}
