import { useState, useMemo } from 'react';
import { DialogWindow } from '../components/DialogWindow';
import { Win31Button } from '../components/Win31Button';
import manualContent from '../../../General/SWARM_USER_MANUAL.md?raw';
import { parseManualSections, renderMarkdownBlock } from '../utils/markdownRenderer';

interface HelpManualProps {
  onClose: () => void;
}

export function HelpManual({ onClose }: HelpManualProps) {
  const sections = useMemo(() => parseManualSections(manualContent), []);
  const [activeSectionId, setActiveSectionId] = useState<string>(sections[0]?.id || 'section-1');
  const [searchQuery, setSearchQuery] = useState('');

  const normalizedSearch = searchQuery.trim().toLowerCase();
  const visibleSections = useMemo(() => {
    if (!normalizedSearch) return sections;
    return sections.filter((s) => s.searchIndex.includes(normalizedSearch));
  }, [sections, normalizedSearch]);

  const displayedSection = visibleSections.some((s) => s.id === activeSectionId)
    ? sections.find((s) => s.id === activeSectionId)
    : visibleSections[0];

  return (
    <DialogWindow
      title="S.W.A.R.M. User Manual & Reference Guide"
      onClose={onClose}
      initialWidth={880}
      initialHeight={620}
      minWidth={480}
      minHeight={320}
    >
      {/* Header Bar */}
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          padding: '6px 8px',
          backgroundColor: '#c0c0c0',
          borderBottom: '2px solid #808080',
          marginBottom: '8px',
        }}
      >
        <div style={{ fontWeight: 'bold', fontSize: '13px' }}>
          Sectorum Wide Automation & Routing Module — Commander's Handbook
        </div>
        <div style={{ display: 'flex', gap: '6px', alignItems: 'center' }}>
          <input
            className="win31-input"
            placeholder="Search manual..."
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            style={{ width: '180px', height: '22px', fontSize: '12px' }}
          />
          <Win31Button type="button" onClick={onClose}>
            Close
          </Win31Button>
        </div>
      </div>

      {/* Main Content Layout: Sidebar + Topic Viewer */}
      <div style={{ display: 'flex', flexGrow: 1, gap: '10px', overflow: 'hidden' }}>
        {/* Sidebar Topics */}
        <div
          style={{
            width: '230px',
            flexShrink: 0,
            backgroundColor: '#ffffff',
            border: '2px inset #ffffff',
            padding: '4px',
            display: 'flex',
            flexDirection: 'column',
            gap: '2px',
            overflowY: 'auto',
          }}
        >
          {visibleSections.map((section) => {
            const isSelected = displayedSection?.id === section.id;
            return (
              <button
                key={section.id}
                type="button"
                onClick={() => setActiveSectionId(section.id)}
                style={{
                  textAlign: 'left',
                  padding: '6px 8px',
                  fontSize: '12px',
                  fontFamily: 'inherit',
                  backgroundColor: isSelected ? '#000080' : 'transparent',
                  color: isSelected ? '#ffffff' : '#000000',
                  border: 'none',
                  cursor: 'pointer',
                  fontWeight: isSelected ? 'bold' : 'normal',
                }}
              >
                {section.label}
              </button>
            );
          })}

          <hr style={{ margin: '8px 0', border: 'none', borderTop: '1px solid #808080' }} />

          <div style={{ fontSize: '11px', color: '#555', padding: '4px 6px', lineHeight: '1.4' }}>
            <strong>Tip:</strong> You can open this manual from the console at any time by typing{' '}
            <code>manual</code> or <code>help</code>.
          </div>
        </div>

        {/* Content Pane */}
        <div
          style={{
            flexGrow: 1,
            backgroundColor: '#ffffff',
            border: '2px inset #ffffff',
            padding: '12px 16px',
            overflowY: 'auto',
            fontSize: '13px',
            lineHeight: '1.5',
            color: '#000000',
          }}
        >
          {displayedSection ? (
            <div>
              <h3
                style={{
                  margin: '0 0 10px 0',
                  borderBottom: '1px solid #808080',
                  paddingBottom: '4px',
                }}
              >
                {displayedSection.label}
              </h3>
              {renderMarkdownBlock(displayedSection.rawContent)}
            </div>
          ) : (
            <div style={{ fontStyle: 'italic', color: '#666', padding: '20px' }}>
              No manual topics matched "{searchQuery}". Clear the search box to view all sections.
            </div>
          )}
        </div>
      </div>
    </DialogWindow>
  );
}
