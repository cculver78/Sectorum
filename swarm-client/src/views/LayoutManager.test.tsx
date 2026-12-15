import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { LayoutManager } from './LayoutManager';
import { createDefaultWindowLayouts } from '../state/useWindowLayout';

describe('LayoutManager', () => {
  it('renders all 4 tabs and allows switching tabs', () => {
    const defaultLayout = createDefaultWindowLayouts();
    const handleClose = vi.fn();

    render(
      <LayoutManager
        layouts={defaultLayout}
        userId={42}
        onClose={handleClose}
      />
    );

    expect(screen.getByText('S.W.A.R.M. Window Layout Manager')).toBeDefined();
    expect(screen.getByRole('button', { name: 'Export & Share' })).toBeDefined();
    expect(screen.getByRole('button', { name: 'Import Layout' })).toBeDefined();
    expect(screen.getByRole('button', { name: 'Layout Presets' })).toBeDefined();

    // Switch to Import tab
    fireEvent.click(screen.getByRole('button', { name: 'Import Layout' }));
    expect(screen.getByRole('button', { name: 'Apply & Save Layout' })).toBeDefined();

    // Switch to Presets tab
    fireEvent.click(screen.getByRole('button', { name: 'Layout Presets' }));
    expect(screen.getByRole('button', { name: 'Apply Wide' })).toBeDefined();
    expect(screen.getByRole('button', { name: 'Apply Compact' })).toBeDefined();

    // Switch to Saved Profiles tab
    fireEvent.click(screen.getByRole('button', { name: /^Saved Profiles/ }));
    expect(screen.getByRole('button', { name: 'Save Profile' })).toBeDefined();
  });

  it('applies a preset when preset button clicked', () => {
    const defaultLayout = createDefaultWindowLayouts();
    const handleApply = vi.fn();

    render(
      <LayoutManager
        layouts={defaultLayout}
        userId={42}
        onClose={vi.fn()}
        onApplyLayout={handleApply}
      />
    );

    fireEvent.click(screen.getByRole('button', { name: 'Layout Presets' }));
    fireEvent.click(screen.getByRole('button', { name: 'Apply Wide' }));

    expect(handleApply).toHaveBeenCalled();
  });
});
