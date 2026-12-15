import { Truck, UserRound, Wrench } from 'lucide-react';
import type { Ship } from '../../models';

type ShipState = Pick<Ship, 'disabled' | 'piloted' | 'towingShipID' | 'beingTowedByShipID'>;

interface ShipStateIndicatorsProps {
  ship: ShipState;
  compact?: boolean;
}

interface ShipStateDefinition {
  key: 'disabled' | 'towing' | 'towed' | 'piloted';
  label: string;
  title: string;
  icon: typeof Wrench;
}

export function getShipStateLabels(ship: ShipState): string[] {
  const labels: string[] = [];

  if (ship.disabled) labels.push('DISABLED');
  if ((ship.towingShipID ?? 0) > 0) labels.push('TOWING');
  if ((ship.beingTowedByShipID ?? 0) > 0) labels.push('TOWED');
  if (ship.piloted) labels.push('PILOTED');

  return labels;
}

export function ShipStateIndicators({ ship, compact = false }: ShipStateIndicatorsProps) {
  const states: ShipStateDefinition[] = [
    ...(ship.disabled
      ? [{
        key: 'disabled' as const,
        label: 'DISABLED',
        title: 'DISABLED: This vessel is currently disabled.',
        icon: Wrench,
      }]
      : []),
    ...((ship.towingShipID ?? 0) > 0
      ? [{
        key: 'towing' as const,
        label: 'TOWING',
        title: 'TOWING: This vessel is towing another ship.',
        icon: Truck,
      }]
      : []),
    ...((ship.beingTowedByShipID ?? 0) > 0
      ? [{
        key: 'towed' as const,
        label: 'TOWED',
        title: 'TOWED: This vessel is being towed.',
        icon: Truck,
      }]
      : []),
    ...(ship.piloted
      ? [{
        key: 'piloted' as const,
        label: 'PILOTED',
        title: 'PILOTED: This vessel is currently piloted.',
        icon: UserRound,
      }]
      : []),
  ];

  if (states.length === 0) return null;

  return (
    <div
      className={`sectorum-ship-state-indicators${compact ? ' sectorum-ship-state-indicators-compact' : ''}`}
      role="list"
      aria-label={`Ship status: ${states.map((state) => state.label).join(', ')}`}
    >
      {states.map((state) => {
        const Icon = state.icon;
        return (
          <span
            className={`sectorum-ship-state-indicator sectorum-ship-state-${state.key}`}
            key={state.key}
            role="listitem"
            title={state.title}
          >
            <Icon size={compact ? 12 : 14} strokeWidth={2.3} aria-hidden="true" />
            <span>{state.label}</span>
          </span>
        );
      })}
    </div>
  );
}
