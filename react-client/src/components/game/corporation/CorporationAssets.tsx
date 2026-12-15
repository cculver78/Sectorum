import React, { useMemo, useState } from 'react';
import { useCorporationStore, type CorporationSectorAsset } from '../../../state/useCorporationStore';
import { usePlayerStore } from '../../../state/stores';
import { SectorumPanel } from '../../ui/SectorumPanel';
import {
  getPlanetTypeLabel,
  sortPlanetsForRegistry,
  type PlanetRegistrySortDirection,
  type PlanetRegistrySortKey,
} from '../../../features/planet/planetFormatting';

export type CorporationAssetTab = 'planets' | 'mines' | 'fighters';

interface AssetRow {
  sector: number;
  count: number;
  type: string;
}

const formatNumber = (value: number) => value.toLocaleString();

const groupAssets = (assets: CorporationSectorAsset[], tab: 'mines' | 'fighters'): AssetRow[] => {
  const totals = new Map<string, AssetRow>();

  for (const asset of assets) {
    const data = asset.itemData.toLowerCase();
    const key = asset.itemKey.toLowerCase();
    if (tab === 'fighters' ? !data.includes('corporate') : data !== 'corporate') continue;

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
};

export const CorporationAssets: React.FC<{ tab: CorporationAssetTab }> = ({ tab }) => {
  const { planets, sectorAssets, loadingAssets, assetsError } = useCorporationStore();
  const planetClasses = usePlayerStore((state) => state.planetClasses);
  const [planetSortKey, setPlanetSortKey] = useState<PlanetRegistrySortKey>('name');
  const [planetSortDirection, setPlanetSortDirection] = useState<PlanetRegistrySortDirection>('asc');
  const rows = useMemo(
    () => tab === 'planets' ? [] : groupAssets(sectorAssets, tab),
    [sectorAssets, tab],
  );
  const sortedPlanets = useMemo(
    () => sortPlanetsForRegistry(planets, planetSortKey, planetSortDirection, planetClasses),
    [planets, planetSortDirection, planetSortKey, planetClasses],
  );

  const sortPlanetsBy = (key: PlanetRegistrySortKey) => {
    if (planetSortKey === key) {
      setPlanetSortDirection((direction) => direction === 'asc' ? 'desc' : 'asc');
    } else {
      setPlanetSortKey(key);
      setPlanetSortDirection('asc');
    }
  };

  const sortableHeader = (key: PlanetRegistrySortKey, label: string) => {
    const active = planetSortKey === key;
    return (
      <th aria-sort={active ? (planetSortDirection === 'asc' ? 'ascending' : 'descending') : 'none'}>
        <button
          type="button"
          className="sectorum-table-sort"
          onClick={() => sortPlanetsBy(key)}
          aria-label={`Sort corporate planets by ${label.toLowerCase()}`}
        >
          <span>{label}</span>
          <span className="sectorum-table-sort-indicator" aria-hidden="true">
            {active ? (planetSortDirection === 'asc' ? '▲' : '▼') : '↕'}
          </span>
        </button>
      </th>
    );
  };

  const title = tab === 'planets' ? 'CORPORATE PLANETS' : `CORPORATE ${tab.toUpperCase()}`;

  return (
    <SectorumPanel corners style={{ padding: '2rem' }}>
      <div className="sectorum-corp-assets-heading">
        <div>
          <div className="sectorum-eyebrow">CORPORATION // ASSET REGISTRY</div>
          <h3 className="sectorum-entity-title">{title}</h3>
        </div>
        <span className="sectorum-corp-asset-count">
          {formatNumber(tab === 'planets' ? planets.length : rows.reduce((sum, row) => sum + row.count, 0))}
          {' '}{tab === 'planets' ? 'WORLDS' : 'DEPLOYED'}
        </span>
      </div>

      {loadingAssets && <p className="sectorum-text-muted">SCANNING CORPORATE ASSETS...</p>}
      {!loadingAssets && assetsError && <p className="text-danger">{assetsError}</p>}
      {!loadingAssets && !assetsError && tab === 'planets' && planets.length === 0 && (
        <p className="sectorum-corp-assets-empty">No corporation-owned planets found.</p>
      )}
      {!loadingAssets && !assetsError && tab !== 'planets' && rows.length === 0 && (
        <p className="sectorum-corp-assets-empty">No corporate {tab} are currently deployed.</p>
      )}

      {!loadingAssets && !assetsError && tab === 'planets' && planets.length > 0 && (
        <div className="sectorum-corp-assets-table-wrap">
          <table className="sectorum-corp-assets-table">
            <thead><tr>
              {sortableHeader('sector', 'Sector')}
              {sortableHeader('name', 'Planet Name')}
              {sortableHeader('type', 'Type')}
              {sortableHeader('fighters', 'Fighters')}
              {sortableHeader('citadel', 'Citadel Level')}
              {sortableHeader('treasury', 'Treasury')}
            </tr></thead>
            <tbody>{sortedPlanets.map((planet) => (
              <tr key={planet.planetID}>
                <td>{formatNumber(planet.sectorNumber)}</td>
                <td className="text-bright">{planet.planetName}</td>
                <td>{getPlanetTypeLabel(planet, planetClasses)}</td>
                <td>{formatNumber(planet.fighters)}</td>
                <td>{planet.citadelLevel}{planet.citadelUpgrading ? ' +' : ''}</td>
                <td className="text-success">${formatNumber(planet.treasury)}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      )}

      {!loadingAssets && !assetsError && tab !== 'planets' && rows.length > 0 && (
        <div className="sectorum-corp-assets-table-wrap">
          <table className="sectorum-corp-assets-table">
            <thead><tr><th>Sector</th><th>Count</th><th>{tab === 'fighters' ? 'Mode' : 'Type'}</th></tr></thead>
            <tbody>{rows.map((row) => (
              <tr key={`${row.sector}-${row.type}`}>
                <td>{formatNumber(row.sector)}</td>
                <td className="text-bright">{formatNumber(row.count)}</td>
                <td>{row.type}</td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      )}
    </SectorumPanel>
  );
};
