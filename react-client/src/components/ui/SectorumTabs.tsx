import React from 'react';

export interface TabItem<T extends string = string> {
  id: T;
  label: string;
  icon?: React.ReactNode;
  badge?: React.ReactNode;
  disabled?: boolean;
  tooltip?: string;
  tourTarget?: string;
}

export interface SectorumTabsProps<T extends string = string> {
  tabs: TabItem<T>[];
  activeTab: T;
  onChange: (tabId: T) => void;
  variant?: 'nav' | 'pills' | 'underline';
  className?: string;
}

export function SectorumTabs<T extends string = string>({
  tabs,
  activeTab,
  onChange,
  variant = 'nav',
  className = '',
}: SectorumTabsProps<T>) {
  return (
    <nav className={`sectorum-tabs sectorum-tabs-${variant} ${className}`} role="tablist">
      {tabs.map((tab) => {
        const isActive = tab.id === activeTab;
        return (
          <button
            key={tab.id}
            role="tab"
            aria-selected={isActive}
            disabled={tab.disabled}
            className={`sectorum-tab-btn ${isActive ? 'active' : ''}`}
            onClick={() => onChange(tab.id)}
            type="button"
            title={tab.tooltip}
            data-tour-target={tab.tourTarget}
          >
            {tab.icon && <span className="sectorum-tab-icon" aria-hidden="true">{tab.icon}</span>}
            <span className="sectorum-tab-label">{tab.label}</span>
            {tab.badge !== undefined && <span className="sectorum-tab-badge">{tab.badge}</span>}
          </button>
        );
      })}
    </nav>
  );
}
