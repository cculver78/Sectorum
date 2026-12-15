import { describe, expect, it } from 'vitest';
import {
  formatPlanetDisplayName,
  formatPlanetTypeDisplayLabel,
  getPlanetTypeLabel,
  sortPlanetsForDisplay,
  sortPlanetsForRegistry,
} from '../features/planet/planetFormatting';

describe('planet asset formatting', () => {
  it('shows the planet class name followed by its class key', () => {
    expect(getPlanetTypeLabel(
      { planetClassKey: 'M' },
      { M: { classKey: 'M', className: 'Earth Like' } },
    )).toBe('Earth Like (M)');
  });

  it('uses the built-in class name when metadata is unavailable', () => {
    expect(getPlanetTypeLabel({ planetClassKey: 'O' })).toBe('Oceanic (O)');
  });

  it('handles mixed-case class keys from older payloads', () => {
    expect(getPlanetTypeLabel(
      { planetClassKey: 'k' },
      { K: { classKey: 'K', className: 'Desert Wasteland' } },
    )).toBe('Desert Wasteland (K)');
  });

  it('keeps PLANET tab names clean and puts the class key with the type', () => {
    expect(formatPlanetDisplayName({ planetClassKey: 'm', planetName: 'LAHINES' })).toBe('LAHINES');
    expect(formatPlanetTypeDisplayLabel(
      { planetClassKey: 'm' },
      { M: { classKey: 'M', className: 'Earth Like' } },
    )).toBe('(M) Earth Like');
  });

  it('sorts planets by their visible names with natural number ordering', () => {
    const planets = [
      { planetID: 7, planetName: 'Planet 10' },
      { planetID: 3, planetName: 'zeta' },
      { planetID: 9, planetName: 'Planet 2' },
      { planetID: 4, planetName: 'Alpha' },
    ];

    expect(sortPlanetsForDisplay(planets).map((planet) => planet.planetName)).toEqual([
      'Alpha',
      'Planet 2',
      'Planet 10',
      'zeta',
    ]);
  });

  it('sorts registry planets by a selected column with deterministic ties', () => {
    const planets = [
      { planetID: 7, planetName: 'Zeta', planetClassKey: 'O', sectorNumber: 20, fighters: 50, citadelLevel: 1, treasury: 100 },
      { planetID: 3, planetName: 'Alpha', planetClassKey: 'M', sectorNumber: 10, fighters: 75, citadelLevel: 2, treasury: 200 },
      { planetID: 9, planetName: 'Beta', planetClassKey: 'K', sectorNumber: 10, fighters: 25, citadelLevel: 3, treasury: 50 },
    ];

    expect(sortPlanetsForRegistry(planets, 'sector', 'asc').map((planet) => planet.planetName)).toEqual([
      'Alpha',
      'Beta',
      'Zeta',
    ]);
    expect(sortPlanetsForRegistry(planets, 'treasury', 'desc').map((planet) => planet.planetName)).toEqual([
      'Alpha',
      'Zeta',
      'Beta',
    ]);
  });
});
