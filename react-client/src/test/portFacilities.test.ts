import { describe, expect, it } from 'vitest';
import type { PortSummary } from '../models';
import { getPortFacilities } from '../features/port/utils/portFacilities';
import { getShipPurchasePreflightFailure, isShipPurchaseSuccess } from '../state/portStore';

function portWithType(portType: number): PortSummary {
  return { portType } as PortSummary;
}

describe('port facilities', () => {
  it('maps standard, Class 0, and Stardock facilities explicitly', () => {
    expect(getPortFacilities(portWithType(1))).toMatchObject({
      hasCommodities: true,
      isSpecialPort: false,
      specialFacility: null,
    });
    expect(getPortFacilities(portWithType(2))).toMatchObject({
      hasUpgrades: true,
      hasShipyard: false,
      isSpecialPort: true,
      specialFacility: 'class-0',
    });
    expect(getPortFacilities(portWithType(3))).toMatchObject({
      hasUpgrades: true,
      hasEquipment: true,
      hasShipyard: true,
      hasRepairs: true,
      isSpecialPort: true,
      specialFacility: 'stardock',
    });
  });

  it('maps Void Market, Repo Depot, and Artifact Exchange to special facilities', () => {
    expect(getPortFacilities(portWithType(4))).toMatchObject({
      hasRepoDepot: true,
      isSpecialPort: true,
      specialFacility: 'repo-depot',
    });
    expect(getPortFacilities(portWithType(5))).toMatchObject({
      hasArtifactExchange: true,
      isSpecialPort: true,
      specialFacility: 'artifact-exchange',
    });
    expect(getPortFacilities(portWithType(6))).toMatchObject({
      hasVoidMarket: true,
      isSpecialPort: true,
      specialFacility: 'void-market',
    });
  });

  it('does not route unsupported or unknown types into special facilities', () => {
    expect(getPortFacilities(portWithType(0))).toMatchObject({
      isSpecialPort: false,
      specialFacility: null,
    });
    expect(getPortFacilities(portWithType(999))).toMatchObject({
      isSpecialPort: false,
      specialFacility: null,
    });
  });
});


describe('ship purchase responses', () => {
  it('accepts the serialized ship returned by a successful server purchase', () => {
    expect(isShipPurchaseSuccess('{"shipID":42,"shipName":"New Ship"}')).toBe(true);
  });

  it('accepts legacy success markers and rejects failures or malformed JSON', () => {
    expect(isShipPurchaseSuccess('1')).toBe(true);
    expect(isShipPurchaseSuccess('SUCCESS')).toBe(true);
    expect(isShipPurchaseSuccess('0')).toBe(false);
    expect(isShipPurchaseSuccess('{"shipID":0}')).toBe(false);
    expect(isShipPurchaseSuccess('not json')).toBe(false);
  });

  it('explains the exact credit shortfall before sending an unaffordable purchase', () => {
    expect(getShipPurchasePreflightFailure({
      targetKey: 'imperialsovereign',
      purchasePrice: 329000,
      currentCredits: 400,
      tradeInValue: 0,
      withTradeIn: false,
      commissioned: false,
    })).toEqual({
      title: 'INSUFFICIENT CREDITS',
      message: 'You have $400, but this ship costs $329,000.',
    });
  });

  it('explains the commission requirement once the purchase is affordable', () => {
    expect(getShipPurchasePreflightFailure({
      targetKey: 'imperialsovereign',
      purchasePrice: 329000,
      currentCredits: 329000,
      tradeInValue: 0,
      withTradeIn: false,
      commissioned: false,
    })).toEqual({
      title: 'PURCHASE UNAVAILABLE',
      message: 'Only commissioned officers can purchase the Imperial Sovereign. Visit an Imperial Police station to qualify.',
    });
  });
});
