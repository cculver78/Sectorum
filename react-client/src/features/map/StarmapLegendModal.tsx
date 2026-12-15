import React from 'react';
import { SectorumModal } from '../../components/ui/SectorumModal';

export interface StarmapLegendModalProps {
  isOpen: boolean;
  onClose: () => void;
}

interface LegendRowProps {
  glyph: React.ReactNode;
  title: string;
  description: string;
}

function LegendRow({ glyph, title, description }: LegendRowProps) {
  return (
    <div style={{ display: 'grid', gridTemplateColumns: '76px 1fr', gap: '0.85rem', alignItems: 'center' }}>
      <div style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', minHeight: 48 }}>{glyph}</div>
      <div>
        <div style={{ color: '#fff', fontWeight: 'bold', letterSpacing: '0.04em' }}>{title}</div>
        <div style={{ color: '#a3c2cf', fontSize: '0.8rem', lineHeight: 1.35 }}>{description}</div>
      </div>
    </div>
  );
}

function SectionLabel({ children }: { children: React.ReactNode }) {
  return (
    <div style={{ color: '#7dd8ef', fontSize: '0.7rem', fontWeight: 'bold', letterSpacing: '0.16em', marginTop: '0.25rem' }}>
      {children}
    </div>
  );
}

function SectorCardGlyph({
  borderColor,
  outerBorderColor,
  label,
  frontier = false,
}: {
  borderColor: string;
  outerBorderColor?: string;
  label: string;
  frontier?: boolean;
}) {
  return (
    <div style={{
      width: 42,
      height: 42,
      border: `2px solid ${borderColor}`,
      outline: outerBorderColor ? `3px solid ${outerBorderColor}` : undefined,
      outlineOffset: outerBorderColor ? 3 : undefined,
      background: frontier ? '#101a2c' : '#123d4a',
      display: 'flex',
      justifyContent: 'center',
      alignItems: 'center',
      position: 'relative',
      color: '#f3fbff',
      fontSize: '1.05rem',
      fontWeight: 'bold',
    }}>
      {label}
      {!frontier && <span style={{ position: 'absolute', top: 4, right: 4, width: 5, height: 5, borderRadius: '50%', background: '#47e68e' }} />}
    </div>
  );
}

function PortGlyph() {
  return (
    <div style={{
      width: 58,
      height: 48,
      border: '2px solid #3ccf9a',
      background: '#123d4a',
      display: 'flex',
      flexDirection: 'column',
      alignItems: 'center',
      justifyContent: 'center',
      gap: 1,
      color: '#6de7ef',
      fontSize: '0.62rem',
      fontWeight: 'bold',
      letterSpacing: '0.1em',
    }}>
      <span style={{ width: 14, height: 14, borderRadius: '50%', background: 'radial-gradient(circle at 35% 30%, #d7fbff 0 12%, #3c9db6 36%, #122d48 72%)', border: '1px solid #b6eaf3' }} />
      <span>BBS</span>
    </div>
  );
}

function PlanetGlyph() {
  return (
    <div style={{ display: 'flex', gap: 3, alignItems: 'flex-end' }} aria-hidden="true">
      <span style={{ width: 16, height: 16, borderRadius: '50%', background: 'radial-gradient(circle at 35% 30%, #ffe6a5 0 14%, #c07b3e 45%, #513026 100%)', border: '1px solid #efc27d' }} />
      <span style={{ width: 20, height: 20, borderRadius: '50%', background: 'radial-gradient(circle at 35% 30%, #e8fbff 0 12%, #5597b5 42%, #18314e 100%)', border: '1px solid #a9e4ed' }} />
      <span style={{ width: 13, height: 13, borderRadius: '50%', background: 'radial-gradient(circle at 35% 30%, #fff0bf 0 12%, #d69b3d 44%, #573521 100%)', border: '1px solid #efc27d' }} />
    </div>
  );
}

function WarpTargetsGlyph() {
  return (
    <div style={{ width: 58, height: 46, border: '2px solid #3ccf9a', background: '#123d4a', position: 'relative', display: 'flex', alignItems: 'center', justifyContent: 'center', color: '#f3fbff', fontWeight: 'bold' }}>
      <span>908</span>
      <span style={{ position: 'absolute', left: -2, top: 5, display: 'flex', flexDirection: 'column', gap: 2, padding: '1px 3px', background: '#07131e', border: '1px solid rgba(94, 156, 172, 0.6)', color: '#c4edf5', fontSize: '0.55rem', lineHeight: 1.15, fontWeight: 'normal' }}>
        <span>905</span>
        <span>910</span>
      </span>
    </div>
  );
}

function LineGlyph({ color, dashed = false, glow = false }: { color: string; dashed?: boolean; glow?: boolean }) {
  return (
    <span style={{ width: 58, height: 0, borderTop: `${dashed ? 2 : 3}px ${dashed ? 'dashed' : 'solid'} ${color}`, boxShadow: glow ? `0 0 7px ${color}` : undefined }} />
  );
}

function NoteGlyph({ color, symbol }: { color: string; symbol?: string }) {
  return (
    <span style={{ width: 18, height: 18, borderRadius: symbol ? 4 : '50%', background: color, border: '1px solid #07131e', color: '#07131e', display: 'inline-flex', justifyContent: 'center', alignItems: 'center', fontSize: '0.75rem', fontWeight: 'bold' }}>
      {symbol}
    </span>
  );
}

export function StarmapLegendModal({ isOpen, onClose }: StarmapLegendModalProps) {
  return (
    <SectorumModal isOpen={isOpen} onClose={onClose} title="STARMAP LEGEND" maxWidth="560px">
      <div style={{ padding: '1rem', display: 'flex', flexDirection: 'column', gap: '0.8rem' }}>
        <SectionLabel>SECTOR CARDS</SectionLabel>
        <LegendRow
          glyph={<SectorCardGlyph borderColor="#3ccf9a" label="908" />}
          title="Visited sector"
          description="A square card with its sector number. Available port, planet, note, objective, and warp details are shown inside the card."
        />
        <LegendRow
          glyph={<SectorCardGlyph borderColor="#ef5965" label="?" frontier />}
          title="Unexplored frontier"
          description="A known outbound destination that has not been visited. It is shown without fabricated sector details."
        />
        <LegendRow
          glyph={<SectorCardGlyph borderColor="#3ccf9a" outerBorderColor="#54ffc1" label="908" />}
          title="Current location"
          description="The bright green outer outline marks the sector where your ship is currently located."
        />
        <LegendRow
          glyph={<SectorCardGlyph borderColor="#3ccf9a" outerBorderColor="#ffd86a" label="905" />}
          title="Selected destination"
          description="The gold outer outline marks the sector selected for inspection or route plotting."
        />

        <div style={{ borderTop: '1px solid rgba(255,255,255,0.1)', margin: '0.2rem 0' }} />
        <SectionLabel>SECTOR DETAILS</SectionLabel>
        <LegendRow
          glyph={<PortGlyph />}
          title="Port and class code"
          description="Port artwork appears at the top of a visited card. The nearby code (for example BBS, BBB, or SBS) shows its buy/sell classification."
        />
        <LegendRow
          glyph={<PlanetGlyph />}
          title="Planet classes"
          description="Planet sprites appear along the lower edge of a card when planets are present in the sector."
        />
        <LegendRow
          glyph={<WarpTargetsGlyph />}
          title="Warp destinations"
          description="Destination numbers are kept in a dark-backed gutter inside the source card so neighboring cards cannot claim them."
        />

        <div style={{ borderTop: '1px solid rgba(255,255,255,0.1)', margin: '0.2rem 0' }} />
        <SectionLabel>LINKS AND SIGNALS</SectionLabel>
        <LegendRow glyph={<LineGlyph color="#4b8ca4" />} title="Normal warp" description="A standard navigable connection between sectors." />
        <LegendRow glyph={<LineGlyph color="#b66cff" dashed />} title="Wormhole warp" description="A wormhole connection, available when your ship has the required equipment." />
        <LegendRow glyph={<LineGlyph color="#5de9ff" glow />} title="Plotted route" description="The brighter line shows the currently plotted travel route." />
        <LegendRow
          glyph={<div style={{ display: 'flex', gap: 5 }}><NoteGlyph color="#47e68e" /><NoteGlyph color="#ffbd43" /><NoteGlyph color="#ff4e63" /></div>}
          title="Map note indicators"
          description="Green, yellow, and red dots mark Safe, Warning, and Danger notes saved on a sector."
        />
        <LegendRow
          glyph={<div style={{ display: 'flex', gap: 5 }}><NoteGlyph color="#ffbd43" symbol="!" /><NoteGlyph color="#ff4e63" symbol="⚠" /></div>}
          title="Objective and danger badges"
          description="A yellow exclamation marks an active objective; a red warning badge marks known danger or unknown assets."
        />

        <div style={{ borderTop: '1px solid rgba(255,255,255,0.1)', margin: '0.2rem 0' }} />
        <SectionLabel>MAP NAVIGATION</SectionLabel>
        <div style={{ color: '#a3c2cf', fontSize: '0.8rem', lineHeight: 1.45 }}>
          Drag the map to pan. Use the mouse wheel or <strong style={{ color: '#fff' }}>+</strong>/<strong style={{ color: '#fff' }}>−</strong> controls to zoom. Use <strong style={{ color: '#fff' }}>CENTER ON SHIP</strong> to return to your current sector.
        </div>

        <div style={{ display: 'flex', justifyContent: 'flex-end', marginTop: '0.35rem' }}>
          <button className="sectorum-button primary" onClick={onClose}>CLOSE</button>
        </div>
      </div>
    </SectorumModal>
  );
}
