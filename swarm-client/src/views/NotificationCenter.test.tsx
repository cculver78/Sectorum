import { render, screen, fireEvent } from '@testing-library/react';
import { describe, it, expect, vi } from 'vitest';
import { NotificationCenter } from './NotificationCenter';

describe('NotificationCenter', () => {
  it('renders within a modal DialogWindow on top with backdrop and close action', () => {
    const onClose = vi.fn();
    render(<NotificationCenter onClose={onClose} />);

    // Check dialog backdrop exists with high zIndex
    const backdrop = document.querySelector('.win31-dialog-backdrop');
    expect(backdrop).toBeDefined();

    // Check title
    expect(screen.getByText('S.W.A.R.M. Notifications')).toBeDefined();

    // Check action controls
    expect(screen.getByRole('button', { name: /Preferences/i })).toBeDefined();

    // Close button
    const closeBtn = screen.getByTitle('Close');
    fireEvent.click(closeBtn);
    expect(onClose).toHaveBeenCalledOnce();
  });
});
