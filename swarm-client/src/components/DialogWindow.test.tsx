import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { DialogWindow } from './DialogWindow';

describe('DialogWindow', () => {
  it('supports moving and resizing a dialog by its title bar and corner grip', () => {
    render(
      <DialogWindow title="Test Dialog" onClose={vi.fn()} initialWidth={400} initialHeight={300}>
        Dialog content
      </DialogWindow>,
    );

    const dialog = document.querySelector('.win31-window');
    const titleBar = document.querySelector('.win31-titlebar');
    const resizeHandle = document.querySelector('.win31-resize-handle');
    if (!(dialog instanceof HTMLElement) || !(titleBar instanceof HTMLElement) || !(resizeHandle instanceof HTMLElement)) {
      throw new Error('Expected an interactive dialog window.');
    }

    const initialLeft = Number.parseFloat(dialog.style.left);
    const initialTop = Number.parseFloat(dialog.style.top);
    const initialWidth = Number.parseFloat(dialog.style.width);
    const initialHeight = Number.parseFloat(dialog.style.height);

    fireEvent.pointerDown(titleBar, { button: 0, clientX: 400, clientY: 300 });
    fireEvent.pointerMove(window, { clientX: 430, clientY: 330 });
    fireEvent.pointerUp(window);
    expect(dialog.style.left).toBe(`${initialLeft + 30}px`);
    expect(dialog.style.top).toBe(`${initialTop + 30}px`);

    fireEvent.pointerDown(resizeHandle, { button: 0, clientX: 700, clientY: 500 });
    fireEvent.pointerMove(window, { clientX: 750, clientY: 550 });
    fireEvent.pointerUp(window);
    expect(dialog.style.width).toBe(`${initialWidth + 50}px`);
    expect(dialog.style.height).toBe(`${initialHeight + 50}px`);
  });

  it('passes its close action to the title-bar close button', () => {
    const onClose = vi.fn();
    render(
      <DialogWindow title="Test Dialog" onClose={onClose} initialWidth={400} initialHeight={300}>
        Dialog content
      </DialogWindow>,
    );

    fireEvent.click(screen.getByTitle('Close'));
    expect(onClose).toHaveBeenCalledOnce();
  });
});
