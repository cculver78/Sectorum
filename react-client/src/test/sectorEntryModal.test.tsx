import { render, screen } from '@testing-library/react';
import { expect, it, vi } from 'vitest';
import { SectorEntryModal } from '../components/game/SectorEntryModal';
import { SectorEntryStatus } from '../api/protocolCodes';
import { parseShipActionResult } from '../models';

it('requires an explicit response to defensive fighters', () => {
  render(
    <SectorEntryModal
      prompt={{
        status: SectorEntryStatus.DEFENSIVE_FIGHTERS_CHALLENGE,
        reportText: 'Defensive fighters block your entry.',
        sar: parseShipActionResult({
          sectorNumber: 113,
          sectorEntryStatus: SectorEntryStatus.DEFENSIVE_FIGHTERS_CHALLENGE,
        }),
        fromSector: 112,
        toSector: 113,
      }}
      playerCredits={10_000}
      playerTurns={20}
      moving={false}
      onAction={vi.fn().mockResolvedValue(true)}
      onClose={vi.fn()}
    />,
  );

  expect(screen.getByRole('dialog')).toHaveAttribute('aria-modal', 'true');
  expect(screen.getByRole('heading', { name: 'Fight or retreat' })).toBeInTheDocument();
  expect(screen.getByText('View full entry report')).toBeInTheDocument();
  expect(screen.getByText('View full entry report').closest('details')).not.toHaveAttribute('open');
  expect(screen.getByRole('button', { name: 'Attack Fighters' })).toBeEnabled();
  expect(screen.getByRole('button', { name: 'Retreat to Sector #112' })).toBeEnabled();
  expect(screen.queryByRole('button', { name: /dismiss/i })).not.toBeInTheDocument();
});
