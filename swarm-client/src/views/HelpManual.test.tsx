import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { HelpManual } from './HelpManual';

describe('HelpManual (Single Source of Truth from SWARM_USER_MANUAL.md)', () => {
  it('renders all sections from SWARM_USER_MANUAL.md', () => {
    const onClose = vi.fn();
    render(<HelpManual onClose={onClose} />);

    // Checks top-level headers parsed from SWARM_USER_MANUAL.md
    expect(screen.getByRole('button', { name: /1\. Introduction & Access/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /2\. Cockpit Layout & Telemetry Windows/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /3\. Console Command Reference/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /4\. Macro Automation/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /5\. Scripting Language & Sandboxed Runtime/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /6\. S\.W\.A\.R\.M\. Workbench/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /7\. Event-Driven Automation/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /8\. Safety & Anti-PvP Policy/i })).toBeDefined();
  });

  it('allows navigating between sections and searching keywords', () => {
    const onClose = vi.fn();
    render(<HelpManual onClose={onClose} />);

    // Click on Command Reference
    const cmdBtn = screen.getByRole('button', { name: /3\. Console Command Reference/i });
    fireEvent.click(cmdBtn);
    expect(screen.getAllByText('warp').length).toBeGreaterThan(0);

    // Search filter
    const searchInput = screen.getByPlaceholderText('Search manual...');
    fireEvent.change(searchInput, { target: { value: 'scripting' } });
    expect(screen.getByRole('button', { name: /5\. Scripting Language/i })).toBeDefined();
  });
});
