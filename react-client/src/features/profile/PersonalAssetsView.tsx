import { useEffect, useMemo, useState } from 'react';
import { parseJsonPayload } from '../../api/protocol';
import { isFailureResponse } from '../../api/protocolCodes';
import { sectorumApi } from '../../api/client';
import type { Planet } from '../../models';
import { usePlayerStore, useSessionStore } from '../../state/stores';
import { SectorumPanel } from '../../components/ui/SectorumPanel';
import { getPlanetTypeLabel, sortPlanetsForDisplay } from '../planet/planetFormatting';

export type PersonalAssetTab = 'planets' | 'mines' | 'fighters';

export interface PersonalSectorAsset {
  sectorItemID: number;
  sectorNumber: number;
  itemKey: string;
  itemCount: number;
  itemData: string;
}

export interface PersonalAssetRow {
  sector: number;
  count: number;
  type: string;
}

const number = (value: number) => value.toLocaleString();

export function getPersonalAssetRows(assets: PersonalSectorAsset[], tab: PersonalAssetTab): PersonalAssetRow[] {
  if (tab === 'planets') return [];

  const totals = new Map<string, PersonalAssetRow>();
  for (const asset of assets) {
    const key = asset.itemKey.toLowerCase();
    const data = asset.itemData.toLowerCase();
    if (data.includes('corporate')) continue;

    let type = '';
    if (tab === 'fighters' && key === 'fighters') {
      if (data.includes('offensive')) type = 'Offensive';
      else if (data.includes('defensive')) type = 'Defensive';
      else if (data.includes('toll')) type = 'Toll';
    } else if (tab === 'mines') {
      if (key.includes('trackingmine')) type = 'Tracking';
      else if (key.includes('sentrymine')) type = 'Sentry';
    }
    if (!type) continue;
    const mapKey = `${asset.sectorNumber}:${type}`;
    const row = totals.get(mapKey) || { sector: asset.sectorNumber, count: 0, type };
    row.count += asset.itemCount;
    totals.set(mapKey, row);
  }
  return [...totals.values()].sort((a, b) => a.sector - b.sector || a.type.localeCompare(b.type));
}

export function PersonalAssetsView({ tab }: { tab: PersonalAssetTab }) {
  const { player, planetClasses } = usePlayerStore();
  const { sessionGuid } = useSessionStore();
  const galaxyID = player?.galaxyID;
  const [planets, setPlanets] = useState<Planet[]>([]);
  const [assets, setAssets] = useState<PersonalSectorAsset[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!galaxyID || !sessionGuid) return;
    let active = true;
    setLoading(true);
    setError(null);
    Promise.all([
      sectorumApi.getPlayerPlanets(galaxyID, sessionGuid),
      sectorumApi.getPlayerFightersAndMines(galaxyID, sessionGuid),
    ]).then(([planetResponse, assetResponse]) => {
      if (!active) return;
      if (isFailureResponse(planetResponse) || isFailureResponse(assetResponse)) {
        setError('Failed to load personal assets.');
        return;
      }
      setPlanets((parseJsonPayload<Planet[]>(planetResponse) || [])
        .filter((planet) => !planet.owningCorporationID));
      setAssets(parseJsonPayload<PersonalSectorAsset[]>(assetResponse) || []);
    }).catch(() => {
      if (active) setError('Failed to load personal assets.');
    }).finally(() => {
      if (active) setLoading(false);
    });
    return () => { active = false; };
  }, [galaxyID, sessionGuid]);

  const rows = useMemo(() => getPersonalAssetRows(assets, tab), [assets, tab]);

  const sortedPlanets = useMemo(
    () => sortPlanetsForDisplay(planets),
    [planets],
  );
  const empty = tab === 'planets' ? sortedPlanets.length === 0 : rows.length === 0;

  return (
    <SectorumPanel corners style={{ padding: '2rem' }}>
      <div className="sectorum-corp-assets-heading">
        <div>
          <div className="sectorum-eyebrow">PERSONAL // ASSET REGISTRY</div>
          <h3 className="sectorum-entity-title">PERSONAL {tab.toUpperCase()}</h3>
        </div>
        <span className="sectorum-corp-asset-count">
          {number(tab === 'planets' ? sortedPlanets.length : rows.reduce((sum, row) => sum + row.count, 0))}
          {' '}{tab === 'planets' ? 'WORLDS' : 'DEPLOYED'}
        </span>
      </div>
      {loading && <p className="sectorum-text-muted">SCANNING PERSONAL ASSETS...</p>}
      {!loading && error && <p className="text-danger">{error}</p>}
      {!loading && !error && empty && <p className="sectorum-corp-assets-empty">No personally owned {tab} found.</p>}
      {!loading && !error && !empty && (
        <div className="sectorum-corp-assets-table-wrap">
          {tab === 'planets' ? (
            <table className="sectorum-corp-assets-table">
              <thead><tr><th>Sector</th><th>Planet Name</th><th>Type</th><th>Fighters</th><th>Citadel Level</th><th>Treasury</th></tr></thead>
              <tbody>{sortedPlanets.map((planet) => (
                <tr key={planet.planetID}>
                  <td>{number(planet.sectorNumber)}</td><td className="text-bright">{planet.planetName}</td>
                  <td>{getPlanetTypeLabel(planet, planetClasses)}</td><td>{number(planet.fighters)}</td>
                  <td>{planet.citadelLevel}{planet.citadelUpgrading ? ' +' : ''}</td>
                  <td className="text-success">${number(planet.treasury)}</td>
                </tr>
              ))}</tbody>
            </table>
          ) : (
            <table className="sectorum-corp-assets-table">
              <thead><tr><th>Sector</th><th>Count</th><th>{tab === 'fighters' ? 'Mode' : 'Type'}</th></tr></thead>
              <tbody>{rows.map((row) => (
                <tr key={`${row.sector}-${row.type}`}><td>{number(row.sector)}</td><td className="text-bright">{number(row.count)}</td><td>{row.type}</td></tr>
              ))}</tbody>
            </table>
          )}
        </div>
      )}
    </SectorumPanel>
  );
}
