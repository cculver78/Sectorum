import { describe, it, expect } from 'vitest';
import { render, screen, fireEvent } from '@testing-library/react';
import React from 'react';
import { CommanderPicture } from '../components/ui/CommanderPicture';

describe('CommanderPicture Component', () => {
  it('renders default fallback avatar when hasCustom is false', () => {
    render(<CommanderPicture userId={100} hasCustom={false} alt="Commander Shepard" />);
    const img = screen.getByRole('img', { name: /Commander Shepard/i });
    expect(img).toBeDefined();
    expect(img.getAttribute('src')).toBe('/assets/images/crewcaptain.png');
  });

  it('renders custom picture URL when hasCustom is true and userId is provided', () => {
    render(<CommanderPicture userId={100} hasCustom={true} revision={3} alt="Commander Shepard" />);
    const img = screen.getByRole('img', { name: /Commander Shepard/i });
    expect(img).toBeDefined();
    expect(img.getAttribute('src')).toContain('/api/pictures/users/100/picture?rev=3');
  });

  it('renders private previewUrl directly when provided', () => {
    const previewUrl = '/api/pictures/user/picture/42';
    render(<CommanderPicture previewUrl={previewUrl} alt="Preview" />);
    const img = screen.getByRole('img', { name: /Preview/i });
    expect(img.getAttribute('src')).toBe(previewUrl);
  });

  it('falls back to default avatar on image load error', () => {
    render(<CommanderPicture userId={100} hasCustom={true} revision={1} alt="Commander Shepard" />);
    const img = screen.getByRole('img', { name: /Commander Shepard/i });
    expect(img.getAttribute('src')).toContain('/api/pictures/users/100/picture?rev=1');

    // Trigger onError
    fireEvent.error(img);
    expect(img.getAttribute('src')).toBe('/assets/images/crewcaptain.png');
  });

  it('applies custom size in pixels when passed a numeric size', () => {
    const { container } = render(<CommanderPicture userId={100} size={72} shape="square" alt="Custom Size" />);
    const wrapper = container.querySelector('.sectorum-commander-picture-container') as HTMLElement;
    expect(wrapper).toBeDefined();
    expect(wrapper.style.width).toBe('72px');
    expect(wrapper.style.height).toBe('72px');
    expect(wrapper.style.borderRadius).toBe('6px');
  });

  it('applies circle border radius by default', () => {
    const { container } = render(<CommanderPicture userId={100} alt="Circle Avatar" />);
    const wrapper = container.querySelector('.sectorum-commander-picture-container') as HTMLElement;
    expect(wrapper.style.borderRadius).toBe('50%');
  });
});
