import { Workbench } from './Workbench/Workbench';

interface ScriptManagerProps {
  onClose: () => void;
  onRunScript?: (scriptName: string) => void;
  onOpenPackages?: () => void;
}

/**
 * ScriptManager (Compatibility Alias):
 * Seamlessly opens the full S.W.A.R.M. Workbench / Developer Studio suite
 * while preserving backwards compatibility with all toolbar buttons, menus,
 * and keyboard shortcuts wired to ScriptManager.
 */
export function ScriptManager({ onClose, onOpenPackages }: ScriptManagerProps) {
  return <Workbench onClose={onClose} onOpenPackages={onOpenPackages} />;
}
