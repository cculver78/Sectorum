import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import type { Ship } from '../models';
import { AttackConfigModal, clampFighterAmount } from '../features/combat/AttackConfigModal';

const targetShip = {
  shipID: 2,
  shipName: 'TARGET VESSEL',
} as unknown as Ship;

describe('AttackConfigModal', () => {
  it('clamps fighter amounts to the legal attack range', () => {
    expect(clampFighterAmount(-4, 21)).toBe(0);
    expect(clampFighterAmount(7.9, 21)).toBe(7);
    expect(clampFighterAmount(999, 21)).toBe(21);
  });

  it('supports exact fighter entry alongside the slider and keypad', () => {
    const onAttack = vi.fn();

    render(
      <AttackConfigModal
        ship={targetShip}
        maxFightersAvailable={21}
        maxFightersPerAttack={100}
        raidCooldownSecondsRemaining={0}
        onAttack={onAttack}
        onRaid={vi.fn()}
        onClose={vi.fn()}
      />,
    );

    const input = screen.getByRole('spinbutton', { name: 'Exact fighters to deploy' });
    fireEvent.change(screen.getByRole('slider'), { target: { value: '3' } });
    expect(input).toHaveValue(3);
    fireEvent.change(input, { target: { value: '7' } });
    expect(input).toHaveValue(7);

    fireEvent.click(screen.getByRole('button', { name: 'ATTACK' }));
    expect(onAttack).toHaveBeenCalledWith(7);
  });

  it('allows the keypad to enter a small wave after clearing the default maximum', () => {
    const onAttack = vi.fn();

    render(
      <AttackConfigModal
        ship={targetShip}
        maxFightersAvailable={21}
        maxFightersPerAttack={21}
        raidCooldownSecondsRemaining={0}
        onAttack={onAttack}
        onRaid={vi.fn()}
        onClose={vi.fn()}
      />,
    );

    fireEvent.click(screen.getByRole('button', { name: 'Clear fighter amount' }));
    fireEvent.click(screen.getByRole('button', { name: 'Enter fighter digit 2' }));
    fireEvent.click(screen.getByRole('button', { name: 'Enter fighter digit 1' }));
    fireEvent.click(screen.getByRole('button', { name: 'ATTACK' }));

    expect(onAttack).toHaveBeenCalledWith(21);
  });

  it('sets the attack slider minimum and MIN button to 1 fighter', () => {
    render(
      <AttackConfigModal
        ship={targetShip}
        maxFightersAvailable={50}
        maxFightersPerAttack={50}
        raidCooldownSecondsRemaining={0}
        onAttack={vi.fn()}
        onRaid={vi.fn()}
        onClose={vi.fn()}
      />,
    );

    const slider = screen.getByRole('slider');
    expect(slider).toHaveAttribute('min', '1');

    const input = screen.getByRole('spinbutton', { name: 'Exact fighters to deploy' });
    expect(input).toHaveAttribute('min', '1');
    expect(screen.getByText('1–50')).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: 'MIN' }));
    expect(input).toHaveValue(1);
    expect(slider).toHaveValue('1');
  });
});
