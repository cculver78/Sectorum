import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest';
import { render, screen, fireEvent, waitFor, act } from '@testing-library/react';
import React from 'react';
import { ThemeCustomization } from '../components/game/profile/ThemeCustomization';
import { useSessionStore } from '../state/stores';
import { useThemeStore } from '../state/useThemeStore';
import { sectorumApi } from '../api/client';
import { THEME_REGISTRY } from '../features/theme/themeRegistry';

async function renderComponent() {
  let result: any;
  await act(async () => {
    result = render(<ThemeCustomization />);
  });
  return result;
}

function themeCatalog(price = '$1.00') {
  return THEME_REGISTRY.map((theme) => ({
    key: theme.key,
    displayName: theme.name,
    isFree: !theme.isPremium,
    isOwned: !theme.isPremium,
    price: theme.isPremium ? price : null,
    amountMinorUnits: theme.isPremium ? 100 : 0,
    currency: 'usd',
    available: true,
  }));
}

vi.mock('../api/client', () => ({
  API_BASE_URL: '/api/',
  sectorumApi: {
    theme: {
      getThemeStatus: vi.fn(),
      selectTheme: vi.fn(),
    },
    billing: {
      startCheckout: vi.fn(),
    },
  },
}));

describe('Theme Customization Frontend Suite', () => {
  beforeEach(() => {
    window.localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
    vi.clearAllMocks();

    useSessionStore.setState({
      sessionGuid: 'test-session-guid',
      user: {
        userID: 42,
        loginID: 'testpilot',
        sessionGUID: 'test-session-guid',
        isAdmin: false,
        premiumMember: false,
        email: 'test@example.com',
        emailVerified: true,
        galaxies: [1],
        selectedTheme: 'dark_electric',
      },
    });

    useThemeStore.setState({
      selectedTheme: 'dark_electric',
      previewTheme: null,
      ownedThemeKeys: [],
      themeCatalog: {},
      loading: false,
      saving: false,
      error: '',
    });

    (sectorumApi.theme.getThemeStatus as any).mockResolvedValue({
      selectedTheme: 'dark_electric',
      ownedThemes: [],
      catalog: themeCatalog(),
    });
  });

  afterEach(() => {
    document.documentElement.removeAttribute('data-theme');
  });

  it('renders all 7 themes in the catalog with Dark Electric default active', async () => {
    await renderComponent();

    expect(screen.getByText('Interface Color Customization')).toBeInTheDocument();

    for (const theme of THEME_REGISTRY) {
      expect(screen.getByText(theme.name)).toBeInTheDocument();
    }

    // Default theme should have Active badge and button
    expect(screen.getByText('Active')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Active Theme' })).toBeInTheDocument();
  });

  it('displays unlock button for unowned premium themes and select for owned', async () => {
    (sectorumApi.theme.getThemeStatus as any).mockResolvedValue({
      selectedTheme: 'dark_electric',
      ownedThemes: ['theme_amber_terminal'],
      catalog: themeCatalog(),
    });

    useThemeStore.setState({
      selectedTheme: 'dark_electric',
      ownedThemeKeys: ['theme_amber_terminal'],
    });

    await renderComponent();

    // Amber Terminal is owned -> should show Owned badge and Select button
    expect(screen.getByText('Owned')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Select' })).toBeInTheDocument();

    // Premium themes not owned -> should show Unlock buttons
    const unlockButtons = screen.getAllByRole('button', { name: /Unlock \(\$1\.00\)/ });
    expect(unlockButtons.length).toBeGreaterThan(0);
  });

  it('allows live preview and live DOM data-theme update without persisting', async () => {
    await renderComponent();

    // Click Preview on Amber Terminal
    const previewButtons = screen.getAllByRole('button', { name: 'Preview' });
    fireEvent.click(previewButtons[0]);

    // DOM documentElement should now have data-theme
    expect(document.documentElement.getAttribute('data-theme')).toBe('theme_amber_terminal');

    // Preview banner should appear
    expect(screen.getByRole('region', { name: 'Theme Preview Banner' })).toBeInTheDocument();
    expect(screen.getByText('PREVIEW MODE')).toBeInTheDocument();

    // Local storage must NOT be updated to the preview theme during an ephemeral preview
    expect(window.localStorage.getItem('sectorum.react.themeHint')).not.toBe('theme_amber_terminal');
    expect(window.localStorage.getItem('sectorum.react.themeHint')).toBe('dark_electric');

    // Click Cancel Preview
    const cancelBtn = screen.getByRole('button', { name: 'Cancel Preview' });
    fireEvent.click(cancelBtn);

    // DOM documentElement should revert to authoritative active theme
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark_electric');
    expect(screen.queryByRole('region', { name: 'Theme Preview Banner' })).not.toBeInTheDocument();
  });

  it('selects an owned theme, calls selecttheme command, and saves hint', async () => {
    (sectorumApi.theme.getThemeStatus as any).mockResolvedValue({
      selectedTheme: 'dark_electric',
      ownedThemes: ['theme_amber_terminal'],
      catalog: themeCatalog(),
    });

    (sectorumApi.theme.selectTheme as any).mockResolvedValue({
      success: true,
      selectedTheme: 'theme_amber_terminal',
    });

    useThemeStore.setState({
      selectedTheme: 'dark_electric',
      ownedThemeKeys: ['theme_amber_terminal'],
    });

    await renderComponent();

    const selectBtn = screen.getByRole('button', { name: 'Select' });
    fireEvent.click(selectBtn);

    await waitFor(() => {
      expect(sectorumApi.theme.selectTheme).toHaveBeenCalledWith('theme_amber_terminal', 'test-session-guid');
    });

    await waitFor(() => {
      expect(document.documentElement.getAttribute('data-theme')).toBe('theme_amber_terminal');
      expect(window.localStorage.getItem('sectorum.react.themeHint')).toBe('theme_amber_terminal');
    });
  });

  it('handles server rejection when selecting an unowned theme by displaying error and reverting DOM', async () => {
    (sectorumApi.theme.selectTheme as any).mockResolvedValue({
      success: false,
      selectedTheme: 'dark_electric',
      error: 'Theme entitlement required.',
    });

    useThemeStore.setState({
      selectedTheme: 'dark_electric',
      ownedThemeKeys: [],
    });

    await renderComponent();

    // Preview green phosphor
    const previewButtons = screen.getAllByRole('button', { name: 'Preview' });
    fireEvent.click(previewButtons[1]); // Green phosphor preview
    expect(document.documentElement.getAttribute('data-theme')).toBe('theme_green_phosphor');

    // Attempt to select it via store
    let success = false;
    await act(async () => {
      success = await useThemeStore.getState().selectTheme('theme_green_phosphor');
    });
    expect(success).toBe(false);

    // DOM should revert to fallback dark_electric
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark_electric');
    expect(useThemeStore.getState().error).toBe('Theme entitlement required.');
  });

  it('initiates Stripe checkout when unlocking an unowned premium theme', async () => {
    (sectorumApi.billing.startCheckout as any).mockResolvedValue('https://checkout.stripe.com/c/pay/cs_test_123');

    // Spy on window.location
    const originalLocation = window.location;
    delete (window as any).location;
    window.location = { ...originalLocation, href: '' } as any;

    useThemeStore.setState({
      selectedTheme: 'dark_electric',
      ownedThemeKeys: [],
    });

    await renderComponent();

    const unlockButtons = screen.getAllByRole('button', { name: /Unlock \(\$1\.00\)/ });
    fireEvent.click(unlockButtons[0]); // Unlock first unowned premium theme

    await waitFor(() => {
      expect(sectorumApi.billing.startCheckout).toHaveBeenCalledWith('theme_amber_terminal', 'test-session-guid');
    });

    await waitFor(() => {
      expect(window.location.href).toBe('https://checkout.stripe.com/c/pay/cs_test_123');
    });

    window.location = originalLocation;
  });

  it('displays semantic safety note for Crimson Pirate theme', async () => {
    await renderComponent();

    expect(screen.getByText(/Garnet aesthetic with isolated hazard red for combat & tactical danger\./)).toBeInTheDocument();
  });

  it('uses Stripe catalog prices and disables checkout for unavailable themes', async () => {
    const catalog = themeCatalog('$2.50').map((entry) =>
      entry.key === 'theme_green_phosphor' ? { ...entry, available: false } : entry,
    );
    (sectorumApi.theme.getThemeStatus as any).mockResolvedValue({
      selectedTheme: 'dark_electric',
      ownedThemes: [],
      catalog,
    });

    await renderComponent();

    expect(screen.getAllByRole('button', { name: 'Unlock ($2.50)' }).length).toBeGreaterThan(0);
    const unavailableButtons = screen.getAllByRole('button', { name: 'Unavailable' });
    expect(unavailableButtons.length).toBeGreaterThan(0);
    expect(unavailableButtons.every((button) => (button as HTMLButtonElement).disabled)).toBe(true);

    await act(async () => {
      await useThemeStore.getState().buyTheme('theme_green_phosphor');
    });
    expect(sectorumApi.billing.startCheckout).not.toHaveBeenCalled();
  });

  it('cancels an active preview when the customization view unmounts', async () => {
    const view = await renderComponent();
    fireEvent.click(screen.getAllByRole('button', { name: 'Preview' })[0]);
    expect(document.documentElement.getAttribute('data-theme')).toBe('theme_amber_terminal');

    view.unmount();

    expect(document.documentElement.getAttribute('data-theme')).toBe('dark_electric');
    expect(useThemeStore.getState().previewTheme).toBeNull();
  });
});
