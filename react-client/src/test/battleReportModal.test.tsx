import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { BattleReportModal } from '../features/combat/BattleReportModal';
import type { BattleReportViewModel } from '../features/combat/battleReport';

const capturedReport: BattleReportViewModel = {
  outcome: 'victory',
  headline: 'VICTORY: TARGET DEFEATED',
  isPlayerAttacker: true,
  targetDisabled: true,
  targetCaptured: true,
  parsedData: {
    encounterType: 'ship',
    rawText: 'TARGET IS DISABLED',
    log: ['TARGET IS DISABLED'],
    attacker: { name: 'YOU', status: 'SAFE', fighters: 10, shields: 10 },
    defender: { name: 'TARGET', status: 'DISABLED', fighters: 0, shields: 0 },
  },
};

describe('BattleReportModal', () => {
  it('dismisses the tactical report when Continue is selected without a custom handler', () => {
    const onClose = vi.fn();

    render(<BattleReportModal report={capturedReport} onClose={onClose} />);

    expect(screen.getByText('TARGET IS DISABLED')).toBeInTheDocument();
    expect(screen.getByText('CAPTURED · DISABLED')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'Continue' }));

    expect(onClose).toHaveBeenCalledOnce();
  });

  it('uses a custom Continue handler when one is supplied', () => {
    const onClose = vi.fn();
    const onContinue = vi.fn();

    render(<BattleReportModal report={capturedReport} onClose={onClose} onContinue={onContinue} />);

    fireEvent.click(screen.getByRole('button', { name: 'Continue' }));

    expect(onContinue).toHaveBeenCalledOnce();
    expect(onClose).not.toHaveBeenCalled();
  });
});
