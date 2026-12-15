import type { PortSummary } from '../../../models';

type PortUpgradeProgress = Pick<
  PortSummary,
  'pendingUpgrades' | 'pendingFuelUpgrades' | 'pendingOrganicsUpgrades' | 'pendingEquipmentUpgrades'
>;

function positiveNumber(value: number | undefined): number {
  const numericValue = Number(value ?? 0);
  return Number.isFinite(numericValue) && numericValue > 0 ? numericValue : 0;
}

/**
 * The server can expose capacity work in a general queue or in one of the
 * commodity-specific queues. Keep the presentation and action limits on the
 * same total as the classic client.
 */
export function getPendingPortUpgradeDays(port: PortUpgradeProgress): number {
  const pendingValues: Array<number | undefined> = [
    port.pendingUpgrades,
    port.pendingFuelUpgrades,
    port.pendingOrganicsUpgrades,
    port.pendingEquipmentUpgrades,
  ];
  return pendingValues.reduce<number>((total, value) => total + positiveNumber(value), 0);
}

export function getPendingPortUpgradeDaysRemaining(port: PortUpgradeProgress): number {
  return Math.ceil(getPendingPortUpgradeDays(port));
}
