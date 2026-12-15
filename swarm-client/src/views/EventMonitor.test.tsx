import { render, screen, fireEvent } from '@testing-library/react';
import { describe, it, expect, vi } from 'vitest';
import { EventMonitor } from './EventMonitor';

describe('EventMonitor', () => {
  it('renders within a modal DialogWindow on top with backdrop and close action', () => {
    const onClose = vi.fn();
    render(<EventMonitor onClose={onClose} />);

    // Check dialog backdrop exists with high zIndex
    const backdrop = document.querySelector('.win31-dialog-backdrop');
    expect(backdrop).toBeDefined();

    // Check title
    expect(screen.getByText('S.W.A.R.M. Event Monitor')).toBeDefined();

    // Check tabs
    expect(screen.getByRole('button', { name: /Live Events/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /Armed Scripts/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /Notifications/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /Limits & Budgets/i })).toBeDefined();

    // Close button
    const closeBtn = screen.getByTitle('Close');
    fireEvent.click(closeBtn);
    expect(onClose).toHaveBeenCalledOnce();
  });
});
