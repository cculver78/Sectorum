interface VariablesInspectorProps {
  variables: Record<string, any>;
  callFrameName?: string;
}

export function VariablesInspector({ variables, callFrameName }: VariablesInspectorProps) {
  const entries = Object.entries(variables);

  const formatValue = (val: any): { text: string; type: string } => {
    if (val === null || val === undefined) return { text: 'null', type: 'null' };
    if (typeof val === 'number') return { text: String(val), type: 'number' };
    if (typeof val === 'string') return { text: `"${val}"`, type: 'string' };
    if (typeof val === 'boolean') return { text: String(val), type: 'boolean' };
    if (Array.isArray(val)) return { text: `[${val.map((v) => formatValue(v).text).join(', ')}]`, type: 'list' };
    if (typeof val === 'object') return { text: JSON.stringify(val), type: 'object' };
    return { text: String(val), type: typeof val };
  };

  return (
    <div
      style={{
        height: '100%',
        overflowY: 'auto',
        fontFamily: '"Courier New", monospace',
        fontSize: '12px',
        backgroundColor: '#ffffff',
        color: '#000000',
        padding: '4px',
      }}
    >
      <div style={{ paddingBottom: '4px', borderBottom: '1px solid #c0c0c0', fontSize: '11px', color: '#666666' }}>
        Scope: {callFrameName ? `Function: ${callFrameName}()` : 'Top-Level / Environment'} ({entries.length} variable{entries.length === 1 ? '' : 's'})
      </div>

      {entries.length === 0 ? (
        <div style={{ padding: '8px', color: '#808080', textAlign: 'center', fontStyle: 'italic' }}>
          No variables in current scope.
        </div>
      ) : (
        <table style={{ width: '100%', borderCollapse: 'collapse', marginTop: '4px' }}>
          <thead>
            <tr style={{ backgroundColor: '#f0f0f0', textAlign: 'left', borderBottom: '1px solid #808080' }}>
              <th style={{ padding: '2px 6px', width: '30%' }}>Name</th>
              <th style={{ padding: '2px 6px', width: '20%' }}>Type</th>
              <th style={{ padding: '2px 6px', width: '50%' }}>Value</th>
            </tr>
          </thead>
          <tbody>
            {entries.map(([name, val]) => {
              const formatted = formatValue(val);
              return (
                <tr key={name} style={{ borderBottom: '1px dotted #e0e0e0' }}>
                  <td style={{ padding: '2px 6px', fontWeight: 'bold', color: '#000080' }}>{name}</td>
                  <td style={{ padding: '2px 6px', color: '#666666', fontSize: '11px' }}>{formatted.type}</td>
                  <td
                    style={{
                      padding: '2px 6px',
                      color: formatted.type === 'string' ? '#008000' : formatted.type === 'number' ? '#0000cc' : '#333333',
                    }}
                  >
                    {formatted.text}
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      )}
    </div>
  );
}
