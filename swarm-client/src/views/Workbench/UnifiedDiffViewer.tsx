import { computeUnifiedDiff } from '../../state/useHistoryStore';

interface UnifiedDiffViewerProps {
  oldText: string;
  newText: string;
  oldLabel?: string;
  newLabel?: string;
}

export function UnifiedDiffViewer({ oldText, newText, oldLabel = 'Original', newLabel = 'Current' }: UnifiedDiffViewerProps) {
  const diffLines = computeUnifiedDiff(oldText, newText);

  return (
    <div
      style={{
        display: 'flex',
        flexDirection: 'column',
        height: '100%',
        backgroundColor: '#000000',
        color: '#ffffff',
        fontFamily: '"Courier New", monospace',
        fontSize: '12px',
        overflowY: 'auto',
        border: '1px solid #808080',
      }}
    >
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          padding: '4px 8px',
          backgroundColor: '#202020',
          borderBottom: '1px solid #444444',
          fontSize: '11px',
          color: '#aaaaaa',
          fontFamily: '"MS Sans Serif", sans-serif',
        }}
      >
        <span>--- {oldLabel}</span>
        <span>+++ {newLabel}</span>
      </div>

      <div style={{ flex: 1, padding: '4px' }}>
        {diffLines.length === 0 || diffLines.every((l) => l.type === 'unchanged') ? (
          <div style={{ padding: '16px', textAlign: 'center', color: '#888888', fontStyle: 'italic' }}>
            No differences detected. Content is identical.
          </div>
        ) : (
          diffLines.map((line, idx) => {
            const isAdded = line.type === 'added';
            const isRemoved = line.type === 'removed';

            return (
              <div
                key={idx}
                style={{
                  display: 'flex',
                  lineHeight: '18px',
                  backgroundColor: isAdded ? '#003300' : isRemoved ? '#440000' : 'transparent',
                  color: isAdded ? '#55ff55' : isRemoved ? '#ff7777' : '#cccccc',
                }}
              >
                <span
                  style={{
                    width: '36px',
                    textAlign: 'right',
                    paddingRight: '6px',
                    color: '#666666',
                    userSelect: 'none',
                  }}
                >
                  {line.oldLineNumber ?? ''}
                </span>
                <span
                  style={{
                    width: '36px',
                    textAlign: 'right',
                    paddingRight: '8px',
                    color: '#666666',
                    userSelect: 'none',
                  }}
                >
                  {line.newLineNumber ?? ''}
                </span>
                <span
                  style={{
                    width: '16px',
                    textAlign: 'center',
                    fontWeight: 'bold',
                    userSelect: 'none',
                  }}
                >
                  {isAdded ? '+' : isRemoved ? '-' : ' '}
                </span>
                <span style={{ flex: 1, whiteSpace: 'pre-wrap' }}>{line.text}</span>
              </div>
            );
          })
        )}
      </div>
    </div>
  );
}
