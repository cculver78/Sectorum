import { fireEvent, render } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { FloatingWindow } from './FloatingWindow';
import { type WindowLayout } from '../state/useWindowLayout';

const testLayout: WindowLayout = {
  x: 100,
  y: 80,
  width: 400,
  height: 300,
  zIndex: 1,
};

describe('FloatingWindow', () => {
  it('reports title-bar movement and corner resizing', () => {
    const onFocus = vi.fn();
    const onChange = vi.fn();
    const { container } = render(
      <FloatingWindow
        id="console"
        title="Command Console"
        layout={testLayout}
        active={true}
        onFocus={onFocus}
        onChange={onChange}
      >
        Console
      </FloatingWindow>,
    );

    const titleBar = container.querySelector('.win31-titlebar');
    if (!titleBar) throw new Error('Expected a draggable title bar.');
    fireEvent.pointerDown(titleBar, { button: 0, clientX: 100, clientY: 80 });
    fireEvent.pointerMove(window, { clientX: 130, clientY: 110 });
    fireEvent.pointerUp(window);

    expect(onFocus).toHaveBeenCalledWith('console');
    expect(onChange).toHaveBeenCalledWith('console', { x: 130, y: 110 });

    onChange.mockClear();
    const resizeHandle = container.querySelector('.win31-resize-handle');
    if (!resizeHandle) throw new Error('Expected a resize handle.');
    fireEvent.pointerDown(resizeHandle, { button: 0, clientX: 500, clientY: 380 });
    fireEvent.pointerMove(window, { clientX: 530, clientY: 420 });
    fireEvent.pointerUp(window);

    expect(onChange).toHaveBeenCalledWith('console', { width: 430, height: 340 });
  });
});
