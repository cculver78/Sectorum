import { useState } from 'react';
import { useScriptStore, SwarmScript } from '../../state/useScriptStore';
import { useModuleStore, SwarmModule } from '../../state/useModuleStore';
import { WorkbenchTarget } from '../../state/useWorkbenchStore';

interface FileNavigatorProps {
  activeTarget: WorkbenchTarget | null;
  onSelectTarget: (target: WorkbenchTarget) => void;
  onNewScript: () => void;
  onNewModule: () => void;
  onDeleteTarget: (target: WorkbenchTarget) => void;
  onDuplicateTarget: (target: WorkbenchTarget) => void;
}

export function FileNavigator({
  activeTarget,
  onSelectTarget,
  onNewScript,
  onNewModule,
  onDeleteTarget,
  onDuplicateTarget,
}: FileNavigatorProps) {
  const [filterText, setFilterText] = useState('');
  const [activeTab, setActiveTab] = useState<'scripts' | 'modules'>('scripts');

  const scripts = useScriptStore((state) => state.scripts);
  const modules = useModuleStore((state) => state.modules);

  const filteredScripts = scripts.filter((s) =>
    s.name.toLowerCase().includes(filterText.toLowerCase()) ||
    (s.description && s.description.toLowerCase().includes(filterText.toLowerCase())),
  );

  const filteredModules = modules.filter((m) =>
    m.name.toLowerCase().includes(filterText.toLowerCase()) ||
    (m.description && m.description.toLowerCase().includes(filterText.toLowerCase())),
  );

  const groupFiles = <T extends { origin?: { type: string; packageName?: string } }>(files: T[]) => {
    const groups: Record<string, T[]> = { 'Local': [] };
    files.forEach(f => {
      if (f.origin?.type === 'PACKAGE' && f.origin.packageName) {
        if (!groups[f.origin.packageName]) groups[f.origin.packageName] = [];
        groups[f.origin.packageName].push(f);
      } else if (f.origin?.type === 'BUILT_IN') {
        if (!groups['Built-in Utilities']) groups['Built-in Utilities'] = [];
        groups['Built-in Utilities'].push(f);
      } else {
        groups['Local'].push(f);
      }
    });
    return groups;
  };

  const scriptGroups = groupFiles(filteredScripts);
  const moduleGroups = groupFiles(filteredModules);

  return (
    <div
      className="swarm-workbench-navigator"
      style={{
        display: 'flex',
        flexDirection: 'column',
        height: '100%',
        backgroundColor: 'var(--win-surface, #c0c0c0)',
        borderRight: '2px solid #808080',
        width: '210px',
        flexShrink: 0,
      }}
    >
      {/* Navigator Header */}
      <div style={{ padding: '4px', borderBottom: '1px solid #808080', display: 'flex', gap: '2px' }}>
        <button
          type="button"
          className={`win31-button ${activeTab === 'scripts' ? 'active' : ''}`}
          onClick={() => setActiveTab('scripts')}
          style={{ flex: 1, padding: '2px 4px', fontWeight: activeTab === 'scripts' ? 'bold' : 'normal' }}
        >
          Scripts ({scripts.length})
        </button>
        <button
          type="button"
          className={`win31-button ${activeTab === 'modules' ? 'active' : ''}`}
          onClick={() => setActiveTab('modules')}
          style={{ flex: 1, padding: '2px 4px', fontWeight: activeTab === 'modules' ? 'bold' : 'normal' }}
        >
          Modules ({modules.length})
        </button>
      </div>

      {/* Filter Input */}
      <div style={{ padding: '4px', borderBottom: '1px solid #808080' }}>
        <input
          type="text"
          className="win31-input"
          placeholder="Filter files..."
          value={filterText}
          onChange={(e) => setFilterText(e.target.value)}
          style={{ width: '100%', fontSize: '11px', padding: '2px 4px' }}
        />
      </div>

      {/* Items List */}
      <div style={{ flex: 1, overflowY: 'auto', padding: '2px' }}>
        {activeTab === 'scripts' ? (
          filteredScripts.length === 0 ? (
            <div style={{ padding: '8px', color: '#666666', fontSize: '11px', textAlign: 'center' }}>
              No scripts found.
            </div>
          ) : (
            Object.entries(scriptGroups).map(([groupName, items]) => {
              if (items.length === 0) return null;
              return (
                <div key={groupName} style={{ marginBottom: '8px' }}>
                  <div style={{ fontSize: '10px', fontWeight: 'bold', color: '#666', backgroundColor: '#e0e0e0', padding: '2px 4px', marginBottom: '2px' }}>
                    {groupName}
                  </div>
                  {items.map((script: SwarmScript) => {
                    const isSelected = activeTarget?.type === 'script' && activeTarget?.id === script.id;
                    return (
                      <div
                        key={script.id}
                        onClick={() =>
                          onSelectTarget({
                            type: 'script',
                            id: script.id,
                            name: script.name,
                            source: script.source,
                            description: script.description,
                            origin: script.origin,
                          })
                        }
                        style={{
                          padding: '3px 6px',
                          cursor: 'pointer',
                          fontSize: '11px',
                          fontFamily: '"MS Sans Serif", sans-serif',
                          backgroundColor: isSelected ? '#000080' : 'transparent',
                          color: isSelected ? '#ffffff' : (script.origin?.type === 'PACKAGE' || script.origin?.type === 'BUILT_IN' ? '#004400' : '#000000'),
                          display: 'flex',
                          alignItems: 'center',
                          justifyContent: 'space-between',
                          borderBottom: '1px dotted #a0a0a0',
                        }}
                        title={script.description || script.name}
                      >
                        <span style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                          📄 {script.name}.swarm
                        </span>
                        {script.origin?.isModified && (
                          <span style={{ fontSize: '9px', color: '#cc0000', fontWeight: 'bold' }}>[M]</span>
                        )}
                        {!script.origin && script.isExample && (
                          <span style={{ fontSize: '9px', opacity: 0.8 }}>[EX]</span>
                        )}
                      </div>
                    );
                  })}
                </div>
              );
            })
          )
        ) : filteredModules.length === 0 ? (
          <div style={{ padding: '8px', color: '#666666', fontSize: '11px', textAlign: 'center' }}>
            No modules found.
          </div>
        ) : (
          Object.entries(moduleGroups).map(([groupName, items]) => {
            if (items.length === 0) return null;
            return (
              <div key={groupName} style={{ marginBottom: '8px' }}>
                <div style={{ fontSize: '10px', fontWeight: 'bold', color: '#666', backgroundColor: '#e0e0e0', padding: '2px 4px', marginBottom: '2px' }}>
                  {groupName}
                </div>
                {items.map((module: SwarmModule) => {
                  const isSelected = activeTarget?.type === 'module' && activeTarget?.id === module.id;
                  return (
                    <div
                      key={module.id}
                      onClick={() =>
                        onSelectTarget({
                          type: 'module',
                          id: module.id,
                          name: module.name,
                          source: module.source,
                          description: module.description,
                          origin: module.origin,
                        })
                      }
                      style={{
                        padding: '3px 6px',
                        cursor: 'pointer',
                        fontSize: '11px',
                        fontFamily: '"MS Sans Serif", sans-serif',
                        backgroundColor: isSelected ? '#000080' : 'transparent',
                        color: isSelected ? '#ffffff' : (module.origin?.type === 'PACKAGE' || module.origin?.type === 'BUILT_IN' ? '#004400' : '#000000'),
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'space-between',
                        borderBottom: '1px dotted #a0a0a0',
                      }}
                      title={module.description || module.name}
                    >
                      <span style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                        📦 {module.name}
                      </span>
                      {module.origin?.isModified && (
                        <span style={{ fontSize: '9px', color: '#cc0000', fontWeight: 'bold' }}>[M]</span>
                      )}
                      {!module.origin && module.isExample && (
                        <span style={{ fontSize: '9px', opacity: 0.8 }}>[EX]</span>
                      )}
                    </div>
                  );
                })}
              </div>
            );
          })
        )}
      </div>

      {/* Action Footer */}
      <div style={{ padding: '4px', borderTop: '1px solid #808080', display: 'flex', flexDirection: 'column', gap: '4px' }}>
        <div style={{ display: 'flex', gap: '2px' }}>
          <button
            type="button"
            className="win31-button"
            onClick={activeTab === 'scripts' ? onNewScript : onNewModule}
            style={{ flex: 1, padding: '2px 4px', fontSize: '11px' }}
          >
            + New {activeTab === 'scripts' ? 'Script' : 'Module'}
          </button>
        </div>
        {activeTarget && (!activeTarget.origin || activeTarget.origin.type === 'LOCAL') ? (
          <div style={{ display: 'flex', gap: '2px' }}>
            <button
              type="button"
              className="win31-button"
              onClick={() => onDuplicateTarget(activeTarget)}
              style={{ flex: 1, padding: '1px 4px', fontSize: '10px' }}
            >
              Duplicate
            </button>
            <button
              type="button"
              className="win31-button"
              onClick={() => onDeleteTarget(activeTarget)}
              style={{ flex: 1, padding: '1px 4px', fontSize: '10px', color: '#990000' }}
            >
              Delete
            </button>
          </div>
        ) : activeTarget && (activeTarget.origin?.type === 'PACKAGE' || activeTarget.origin?.type === 'BUILT_IN') ? (
          <div style={{ display: 'flex', gap: '2px' }}>
             <button
              type="button"
              className="win31-button"
              onClick={() => onDuplicateTarget(activeTarget)}
              style={{ flex: 1, padding: '1px 4px', fontSize: '10px', color: '#660066', fontWeight: 'bold' }}
            >
              Save as Local Copy
            </button>
          </div>
        ) : null}
      </div>
    </div>
  );
}
