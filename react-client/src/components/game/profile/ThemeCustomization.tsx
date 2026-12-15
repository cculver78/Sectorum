import React, { useEffect } from 'react';
import { useThemeStore } from '../../../state/useThemeStore';
import { useSessionStore } from '../../../state/stores';
import {
  THEME_REGISTRY,
  getThemeByKey,
  isThemeOwned,
  type ThemeDefinition,
} from '../../../features/theme/themeRegistry';
import { SectorumPanel } from '../../ui/SectorumPanel';
import { SectorumSectionHeader } from '../../ui/SectorumSectionHeader';
import { SectorumBadge } from '../../ui/SectorumBadge';
import { SectorumButton } from '../../ui/SectorumButton';

export const ThemeCustomization: React.FC = () => {
  const { sessionGuid } = useSessionStore();
  const {
    selectedTheme,
    previewTheme,
    ownedThemeKeys,
    isAdmin,
    themeCatalog,
    loading,
    saving,
    error,
    loadThemeStatus,
    setPreviewTheme,
    cancelPreview,
    selectTheme,
    buyTheme,
    clearError,
  } = useThemeStore();

  useEffect(() => {
    if (sessionGuid) {
      void loadThemeStatus();
    }
  }, [sessionGuid, loadThemeStatus]);

  useEffect(() => () => cancelPreview(), [cancelPreview]);

  const activeThemeKey = previewTheme ?? selectedTheme;
  const activeDef = getThemeByKey(activeThemeKey);
  const activeCatalogEntry = themeCatalog[activeThemeKey.toLowerCase()];
  const activePrice = activeCatalogEntry?.price ?? activeDef.priceDisplay ?? '$1.00';
  const activeThemePurchaseAvailable = !loading && activeCatalogEntry?.available === true;

  const handleSelect = async (themeKey: string) => {
    clearError();
    await selectTheme(themeKey);
  };

  const handleBuy = async (themeKey: string) => {
    clearError();
    await buyTheme(themeKey);
  };

  return (
    <SectorumPanel corners style={{ padding: '1.5rem' }}>
      <SectorumSectionHeader
        eyebrow="ACCOUNT VISUAL IDENTITY // COSMETICS"
        title="Interface Color Customization"
        dot
      />
      <p style={{ margin: '0.5rem 0 1.25rem', fontSize: '0.875rem', lineHeight: '1.4', color: 'var(--sectorum-text-muted)' }}>
        Choose a cosmetic interface visual appearance. Themes apply account-wide across all galaxies and devices. Starmap navigation markers and combat scans remain standardized for fair play.
      </p>
      {isAdmin && (
        <p style={{ margin: '-0.75rem 0 1.25rem', fontSize: '0.875rem', color: 'var(--sectorum-text-muted)' }}>
          Administrator access: all themes can be selected at no charge.
        </p>
      )}

      {/* Live Preview Notification Bar */}
      {previewTheme && (
        <div className="sectorum-theme-preview-banner" role="region" aria-label="Theme Preview Banner">
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.75rem', flexWrap: 'wrap' }}>
            <SectorumBadge variant="warning" dot>PREVIEW MODE</SectorumBadge>
            <span style={{ fontSize: '0.9rem', color: 'var(--sectorum-text)' }}>
              Currently testing <strong>{activeDef.name}</strong>. Interface elements are updated live.
            </span>
          </div>
          <div style={{ display: 'flex', gap: '0.5rem', alignItems: 'center', flexWrap: 'wrap' }}>
            {isAdmin || isThemeOwned(previewTheme, ownedThemeKeys) ? (
              <SectorumButton
                size="sm"
                variant="primary"
                loading={saving}
                onClick={() => void handleSelect(previewTheme)}
              >
                Apply Theme
              </SectorumButton>
            ) : activeThemePurchaseAvailable ? (
              <SectorumButton
                size="sm"
                variant="primary"
                loading={saving}
                onClick={() => void handleBuy(previewTheme)}
              >
                Unlock for {activePrice}
              </SectorumButton>
            ) : (
              <SectorumButton size="sm" variant="quiet" disabled>
                {loading ? 'Checking price…' : 'Unavailable'}
              </SectorumButton>
            )}
            <SectorumButton
              size="sm"
              variant="quiet"
              disabled={saving}
              onClick={cancelPreview}
            >
              Cancel Preview
            </SectorumButton>
          </div>
        </div>
      )}

      {error && (
        <div
          role="alert"
          style={{
            padding: '0.85rem 1rem',
            marginBottom: '1.25rem',
            border: '1px solid var(--sectorum-danger-border)',
            background: 'var(--sectorum-danger-bg)',
            borderRadius: 'var(--sectorum-radius-sm)',
            color: 'var(--sectorum-text-bright)',
            display: 'flex',
            justifyContent: 'space-between',
            alignItems: 'center',
          }}
        >
          <span>{error}</span>
          <SectorumButton size="sm" variant="ghost" onClick={clearError}>Dismiss</SectorumButton>
        </div>
      )}

      {/* Themes Catalog Grid */}
      <div className="sectorum-theme-card-grid" style={{ marginTop: '1.25rem' }}>
        {THEME_REGISTRY.map((theme: ThemeDefinition) => {
          const isSelected = selectedTheme.toLowerCase() === theme.key.toLowerCase();
          const isPreviewing = previewTheme?.toLowerCase() === theme.key.toLowerCase();
          const isOwned = isThemeOwned(theme.key, ownedThemeKeys);
          const hasThemeAccess = isAdmin || isOwned;
          const catalogEntry = themeCatalog[theme.key.toLowerCase()];
          const priceDisplay = catalogEntry?.price ?? theme.priceDisplay ?? '$1.00';
          const canPurchase = !loading && catalogEntry?.available === true;
          const unavailableLabel = loading ? 'Checking price…' : 'Unavailable';

          return (
            <div
              key={theme.key}
              className={`sectorum-theme-card ${isSelected || isPreviewing ? 'active-theme' : ''}`}
            >
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: '0.5rem' }}>
                <div>
                  <h4 className="font-display" style={{ margin: 0, fontSize: '1.15rem', color: 'var(--sectorum-text-bright)' }}>
                    {theme.name}
                  </h4>
                </div>
                <div style={{ display: 'flex', gap: '0.35rem', flexWrap: 'wrap' }}>
                  {isSelected && !previewTheme && (
                    <SectorumBadge variant="success" size="sm" dot>Active</SectorumBadge>
                  )}
                  {isPreviewing && (
                    <SectorumBadge variant="warning" size="sm" dot>Testing</SectorumBadge>
                  )}
                  {!isSelected && !isPreviewing && (
                    hasThemeAccess ? (
                      <SectorumBadge variant="info" size="sm">
                        {isAdmin && theme.isPremium ? 'Admin Access' : theme.isPremium ? 'Owned' : 'Free Default'}
                      </SectorumBadge>
                    ) : (
                      <SectorumBadge variant="purple" size="sm">
                        {canPurchase ? priceDisplay : unavailableLabel}
                      </SectorumBadge>
                    )
                  )}
                </div>
              </div>

              {/* Swatches Visual Bar */}
              <div className="sectorum-theme-swatches" aria-label={`${theme.name} palette preview`}>
                <div
                  className="sectorum-theme-swatch"
                  style={{ backgroundColor: theme.swatches.bg }}
                  title="Console Backdrop"
                />
                <div
                  className="sectorum-theme-swatch"
                  style={{ backgroundColor: theme.swatches.surface }}
                  title="Panel Surface"
                />
                <div
                  className="sectorum-theme-swatch"
                  style={{ backgroundColor: theme.swatches.primary }}
                  title="Primary Indicator"
                />
                <div
                  className="sectorum-theme-swatch"
                  style={{ backgroundColor: theme.swatches.accent }}
                  title="Accent Detail"
                />
                <div
                  className="sectorum-theme-swatch"
                  style={{ backgroundColor: theme.swatches.text }}
                  title="Readout Text"
                />
              </div>

              <p style={{ margin: 0, fontSize: '0.85rem', lineHeight: '1.4', color: 'var(--sectorum-text-muted)', flex: 1 }}>
                {theme.description}
              </p>

              {theme.semanticNote && (
                <div
                  style={{
                    fontSize: '0.75rem',
                    color: 'var(--sectorum-amber)',
                    borderLeft: '2px solid var(--sectorum-amber)',
                    paddingLeft: '0.5rem',
                    margin: '0.25rem 0',
                  }}
                >
                  {theme.semanticNote}
                </div>
              )}

              {/* Action Buttons */}
              <div style={{ display: 'flex', gap: '0.5rem', marginTop: 'auto', paddingTop: '0.5rem' }}>
                {isSelected && !previewTheme ? (
                  <SectorumButton size="sm" variant="quiet" disabled style={{ width: '100%' }}>
                    Active Theme
                  </SectorumButton>
                ) : isPreviewing ? (
                  <>
                    <SectorumButton
                      size="sm"
                      variant="quiet"
                      disabled={saving}
                      onClick={cancelPreview}
                      style={{ flex: 1 }}
                    >
                      Exit Preview
                    </SectorumButton>
                    {hasThemeAccess ? (
                      <SectorumButton
                        size="sm"
                        variant="primary"
                        loading={saving}
                        onClick={() => void handleSelect(theme.key)}
                        style={{ flex: 1 }}
                      >
                        Apply
                      </SectorumButton>
                    ) : canPurchase ? (
                      <SectorumButton
                        size="sm"
                        variant="primary"
                        loading={saving}
                        onClick={() => void handleBuy(theme.key)}
                        style={{ flex: 1 }}
                      >
                        Buy ({priceDisplay})
                      </SectorumButton>
                    ) : (
                      <SectorumButton size="sm" variant="quiet" disabled style={{ flex: 1 }}>
                        {unavailableLabel}
                      </SectorumButton>
                    )}
                  </>
                ) : (
                  <>
                    <SectorumButton
                      size="sm"
                      variant="quiet"
                      disabled={saving}
                      onClick={() => setPreviewTheme(theme.key)}
                      style={{ flex: 1 }}
                    >
                      Preview
                    </SectorumButton>
                    {hasThemeAccess ? (
                      <SectorumButton
                        size="sm"
                        variant="secondary"
                        loading={saving}
                        onClick={() => void handleSelect(theme.key)}
                        style={{ flex: 1 }}
                      >
                        Select
                      </SectorumButton>
                    ) : canPurchase ? (
                      <SectorumButton
                        size="sm"
                        variant="primary"
                        loading={saving}
                        onClick={() => void handleBuy(theme.key)}
                        style={{ flex: 1 }}
                      >
                        Unlock ({priceDisplay})
                      </SectorumButton>
                    ) : (
                      <SectorumButton size="sm" variant="quiet" disabled style={{ flex: 1 }}>
                        {unavailableLabel}
                      </SectorumButton>
                    )}
                  </>
                )}
              </div>
            </div>
          );
        })}
      </div>
    </SectorumPanel>
  );
};
