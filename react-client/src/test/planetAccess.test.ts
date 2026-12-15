import { describe, expect, it } from 'vitest';
import { isPlanetOwnerOrCorporationCeo } from '../features/planet/planetAccess';

describe('planet access roles', () => {
  const planet = {
    owningPlayerID: 0,
    owningCorporationID: 42,
  };

  it('grants direct defense access to a personal owner', () => {
    expect(isPlanetOwnerOrCorporationCeo(
      { owningPlayerID: 7, owningCorporationID: 0 },
      { playerID: 7, corporationID: 0, corporation: undefined },
    )).toBe(true);
  });

  it('grants direct defense access to the corporation CEO', () => {
    expect(isPlanetOwnerOrCorporationCeo(planet, {
      playerID: 7,
      corporationID: 42,
      corporation: { owningPlayerID: 7 },
    })).toBe(true);
  });

  it('does not treat a corporation member as the planet controller', () => {
    expect(isPlanetOwnerOrCorporationCeo(planet, {
      playerID: 8,
      corporationID: 42,
      corporation: { owningPlayerID: 7 },
    })).toBe(false);
  });
});
