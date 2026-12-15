import { render, screen, fireEvent } from '@testing-library/react';
import { describe, it, expect, vi, beforeEach } from 'vitest';
import { Workbench } from './Workbench';
import { useWorkbenchStore } from '../../state/useWorkbenchStore';

describe('Workbench Component', () => {
  beforeEach(() => {
    useWorkbenchStore.setState({
      activeTarget: null,
      bottomTab: 'output',
      isSimulationMode: false,
      activeDialog: 'none',
    });
  });

  it('renders the Workbench dialog window with navigation, editor, and toolbar controls', () => {
    render(<Workbench onClose={vi.fn()} />);

    // Dialog title bar
    expect(screen.getByText(/S.W.A.R.M. Workbench/i)).toBeDefined();

    // Toolbar buttons
    expect(screen.getByRole('button', { name: /💾 Save/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /▶ Run/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /🐛 Debug/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /🧪 Sim Mode/i })).toBeDefined();

    // Tabs
    expect(screen.getByRole('button', { name: /Output/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /Variables/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /Call Stack/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /Execution Trace/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /Diagnostics/i })).toBeDefined();
    expect(screen.getByRole('button', { name: /Event Policy/i })).toBeDefined();
  });

  it('allows end-to-end workflow: write, validate, simulate, save, and run a complete .swarm program in the Workbench', async () => {
    render(<Workbench onClose={vi.fn()} />);

    // 1. Create a new script
    const newScriptBtn = screen.getByRole('button', { name: /\+ New Script/i });
    fireEvent.click(newScriptBtn);

    // 2. Edit code in textarea
    const textarea = document.querySelector('textarea');
    expect(textarea).toBeDefined();
    if (!textarea) throw new Error('Textarea not found');

    const testProgram = `
      function addValues(x, y) {
        return x + y
      }
      let sum = addValues(25, 75)
      print "Total sum: " + sum
    `;

    fireEvent.change(textarea, { target: { value: testProgram } });

    // 3. Save script
    const saveBtn = screen.getByRole('button', { name: /💾 Save/i });
    fireEvent.click(saveBtn);

    // 4. Toggle simulation mode
    const simBtn = screen.getByRole('button', { name: /🧪 Sim Mode/i });
    fireEvent.click(simBtn);
    expect(simBtn.textContent).toContain('ON');

    // 5. Run script
    const runBtn = screen.getByRole('button', { name: /▶ Run/i });
    fireEvent.click(runBtn);

    // Verify output tab shows execution complete
    expect(await screen.findByText(/--- STARTING/i)).toBeDefined();
    expect(await screen.findByText(/--- EXECUTION COMPLETE: SUCCESS/i)).toBeDefined();
  });

  it('switches tabs to inspect variables, call stack, trace, diagnostics, and event policy', () => {
    render(<Workbench onClose={vi.fn()} />);

    const varsTab = screen.getByRole('button', { name: /Variables/i });
    fireEvent.click(varsTab);
    expect(screen.getByText(/Scope:/i)).toBeDefined();

    const traceTab = screen.getByRole('button', { name: /Execution Trace/i });
    fireEvent.click(traceTab);
    expect(screen.getByText(/Filter:/i)).toBeDefined();

    const diagTab = screen.getByRole('button', { name: /Diagnostics/i });
    fireEvent.click(diagTab);
    expect(screen.getByText(/0 Errors/i)).toBeDefined();

    const policyTab = screen.getByRole('button', { name: /Event Policy/i });
    fireEvent.click(policyTab);
    expect(screen.getByText(/Event Context & Policy/i)).toBeDefined();
  });

  it('opens and closes sub-dialogs (Templates, Version History, Reference Manual)', () => {
    render(<Workbench onClose={vi.fn()} />);

    // Open Templates
    const tplBtn = screen.getByRole('button', { name: /Templates/i });
    fireEvent.click(tplBtn);
    expect(screen.getByText(/S.W.A.R.M. Starter Templates/i)).toBeDefined();

    // Close Templates
    const cancelBtn = screen.getByRole('button', { name: /Cancel/i });
    fireEvent.click(cancelBtn);
    expect(screen.queryByText(/S.W.A.R.M. Starter Templates/i)).toBeNull();

    // Open Reference
    const refBtn = screen.getByRole('button', { name: /❓ Ref/i });
    fireEvent.click(refBtn);
    expect(screen.getByText(/S.W.A.R.M. Developer Reference Manual/i)).toBeDefined();
  });
});
