import React from 'react';

export function Win31Button(props: React.ButtonHTMLAttributes<HTMLButtonElement>) {
  return (
    <button {...props} className={`win31-button ${props.className || ''}`}>
      {props.children}
    </button>
  );
}
