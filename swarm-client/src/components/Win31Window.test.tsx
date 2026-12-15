import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { Win31Window } from './Win31Window';

describe('Win31Window', () => {
  it('minimizes to the title bar and restores its content', () => {
    render(
      <Win31Window title="Test Window" active={true}>
        Window content
      </Win31Window>,
    );

    const windowElement = document.querySelector('.win31-window');
    if (!(windowElement instanceof HTMLElement)) throw new Error('Expected a window.');

    fireEvent.click(screen.getByRole('button', { name: 'Minimize Test Window' }));
    expect(screen.queryByText('Window content')).toBeNull();
    expect(windowElement.style.height).toBe('auto');
    expect(screen.getByRole('button', { name: 'Restore Test Window' })).toBeTruthy();

    fireEvent.click(screen.getByRole('button', { name: 'Restore Test Window' }));
    expect(screen.getByText('Window content')).toBeTruthy();
  });
});
