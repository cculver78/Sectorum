import { useRef, useEffect } from 'react';
import { useTraceStore, TraceFilter } from '../../state/useTraceStore';

export function ExecutionTracePane() {
  const traces = useTraceStore((state) => state.traces);
  const filter = useTraceStore((state) => state.filter);
  const autoScroll = useTraceStore((state) => state.autoScroll);
  const setFilter = useTraceStore((state) => state.setFilter);
  const setAutoScroll = useTraceStore((state) => state.setAutoScroll);
  const clearTraces = useTraceStore((state) => state.clearTraces);
  const exportTraceText = useTraceStore((state) => state.exportTraceText);

  const containerRef = useRef<HTMLDivElement | null>(null);

  const filtered = traces.filter((t) => {
    if (filter === 'ALL') return true;
    if (filter === 'FUNCTION') return t.type === 'FUNCTION_ENTER' || t.type === 'FUNCTION_EXIT';
    return t.type === filter;
  });

  useEffect(() => {
    if (autoScroll && containerRef.current) {
      containerRef.current.scrollTop = containerRef.current.scrollHeight;
    }
  }, [filtered.length, autoScroll]);

  const handleCopy = () => {
    const text = exportTraceText();
    navigator.clipboard.writeText(text);
  };

  const getTypeColor = (type: string) => {
    switch (type) {
      case 'COMMAND':
        return '#0000aa';
      case 'FUNCTION_ENTER':
      case 'FUNCTION_EXIT':
        return '#800080';
      case 'NOTIFY':
        return '#008080';
      case 'ERROR':
        return '#aa0000';
      default:
        return '#555555';
    }
  };

  return (
    <div
      style={{
        height: '100%',
        display: 'flex',
        flexDirection: 'column',
        backgroundColor: '#ffffff',
        fontFamily: '"Courier New", monospace',
        fontSize: '11px',
      }}
    >
      {/* Trace Toolbar */}
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          padding: '2px 4px',
          backgroundColor: '#ebebeb',
          borderBottom: '1px solid #c0c0c0',
          fontFamily: '"MS Sans Serif", sans-serif',
        }}
      >
        <div style={{ display: 'flex', gap: '4px', alignItems: 'center' }}>
          <span>Filter:</span>
          <select
            className="win31-input"
            value={filter}
            onChange={(e) => setFilter(e.target.value as TraceFilter)}
            style={{ fontSize: '11px', padding: '1px 2px' }}
          >
            <option value="ALL">All ({traces.length})</option>
            <option value="COMMAND">Commands</option>
            <option value="FUNCTION">Functions</option>
            <option value="STATEMENT">Statements</option>
            <option value="NOTIFY">Notices</option>
            <option value="ERROR">Errors</option>
          </select>
          <label style={{ display: 'flex', alignItems: 'center', gap: '3px', fontSize: '11px', marginLeft: '6px' }}>
            <input
              type="checkbox"
              checked={autoScroll}
              onChange={(e) => setAutoScroll(e.target.checked)}
            />
            Auto-Scroll
          </label>
        </div>

        <div style={{ display: 'flex', gap: '2px' }}>
          <button type="button" className="win31-button" onClick={handleCopy} style={{ padding: '1px 6px', fontSize: '10px' }}>
            Copy Trace
          </button>
          <button type="button" className="win31-button" onClick={clearTraces} style={{ padding: '1px 6px', fontSize: '10px' }}>
            Clear
          </button>
        </div>
      </div>

      {/* Trace Content */}
      <div ref={containerRef} style={{ flex: 1, overflowY: 'auto', padding: '4px' }}>
        {filtered.length === 0 ? (
          <div style={{ padding: '12px', color: '#808080', textAlign: 'center', fontStyle: 'italic' }}>
            No trace records captured.
          </div>
        ) : (
          filtered.map((t) => (
            <div
              key={t.id}
              style={{
                lineHeight: '16px',
                borderBottom: '1px dotted #f0f0f0',
                display: 'flex',
                gap: '6px',
              }}
            >
              <span style={{ color: '#888888', flexShrink: 0 }}>[{t.timestamp}]</span>
              <span style={{ color: getTypeColor(t.type), fontWeight: 'bold', width: '70px', flexShrink: 0 }}>
                [{t.type}]
              </span>
              <span style={{ color: '#666666', width: '80px', flexShrink: 0, overflow: 'hidden', textOverflow: 'ellipsis' }}>
                {t.source}:{t.line}
              </span>
              <span style={{ color: '#000000', flex: 1 }}>{t.details}</span>
            </div>
          ))
        )}
      </div>
    </div>
  );
}
