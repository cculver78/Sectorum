import React, { forwardRef } from 'react';

export interface SectorumPanelProps extends React.HTMLAttributes<HTMLElement> {
  as?: 'section' | 'article' | 'div' | 'aside' | 'main' | 'header';
  corners?: boolean;
  blur?: boolean;
  variant?: 'default' | 'raised' | 'soft' | 'solid';
  children?: React.ReactNode;
}

export const SectorumPanel = forwardRef<HTMLElement, SectorumPanelProps>(function SectorumPanel(
  { as: Component = 'section', corners = false, blur = true, variant = 'default', className = '', children, ...props },
  ref,
) {
  const variantClass = variant !== 'default' ? `sectorum-panel-${variant}` : '';
  const blurClass = blur ? 'sectorum-panel-blur' : '';
  const classNames = ['sectorum-panel', variantClass, blurClass, className].filter(Boolean).join(' ');

  return (
    <Component ref={ref as React.Ref<HTMLElement & HTMLDivElement>} className={classNames} {...props}>
      {corners && <PanelCorners />}
      {children}
    </Component>
  );
});

export function PanelCorners() {
  return (
    <>
      <span className="panel-corner panel-corner-tl" aria-hidden="true" />
      <span className="panel-corner panel-corner-tr" aria-hidden="true" />
      <span className="panel-corner panel-corner-bl" aria-hidden="true" />
      <span className="panel-corner panel-corner-br" aria-hidden="true" />
    </>
  );
}
