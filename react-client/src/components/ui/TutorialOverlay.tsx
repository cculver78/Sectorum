import React, { useEffect, useState, useCallback } from 'react';
import { useTutorialStore } from '../../state/tutorialStore';
import { tutorialSteps } from '../../features/tutorial/tutorialSteps';
import { SectorumPanel } from './SectorumPanel';
import { SectorumButton } from './SectorumButton';

export function TutorialOverlay() {
  const { isActive, currentStepIndex, nextStep, prevStep, finishTour, skipTour } = useTutorialStore();
  const [targetRect, setTargetRect] = useState<DOMRect | null>(null);
  const [targetFound, setTargetFound] = useState(true);

  const currentStep = tutorialSteps[currentStepIndex];

  const updatePosition = useCallback(() => {
    if (!isActive || !currentStep) return;

    if (!currentStep.target) {
      setTargetRect(null);
      setTargetFound(true);
      return;
    }

    const el = document.querySelector(currentStep.target);
    if (el) {
      setTargetRect(el.getBoundingClientRect());
      setTargetFound(true);
    } else {
      console.warn(`Tutorial target not found: ${currentStep.target}`);
      setTargetRect(null);
      setTargetFound(false);
    }
  }, [isActive, currentStep]);

  useEffect(() => {
    updatePosition();

    // Listen for resize and scroll events
    window.addEventListener('resize', updatePosition);
    window.addEventListener('scroll', updatePosition, true); // true for capturing phase to get all scrolls

    return () => {
      window.removeEventListener('resize', updatePosition);
      window.removeEventListener('scroll', updatePosition, true);
    };
  }, [updatePosition]);

  // If the target is missing, maybe we should still poll just in case it appears (e.g. animation delay)
  useEffect(() => {
    if (isActive && currentStep && !targetFound) {
      const interval = setInterval(updatePosition, 500);
      return () => clearInterval(interval);
    }
  }, [isActive, currentStep, targetFound, updatePosition]);

  if (!isActive || !currentStep) return null;

  const isLastStep = currentStepIndex === tutorialSteps.length - 1;

  // Calculate callout position based on targetRect and currentStep.position
  let calloutStyle: React.CSSProperties = {};
  if (!targetFound || !targetRect) {
    // Center it if no target
    calloutStyle = {
      top: '50%',
      left: '50%',
      transform: 'translate(-50%, -50%)',
    };
  } else {
    const spacing = 16;
    switch (currentStep.position) {
      case 'top':
        calloutStyle = {
          top: targetRect.top - spacing,
          left: targetRect.left + targetRect.width / 2,
          transform: 'translate(-50%, -100%)',
        };
        break;
      case 'bottom':
        calloutStyle = {
          top: targetRect.bottom + spacing,
          left: targetRect.left + targetRect.width / 2,
          transform: 'translate(-50%, 0)',
        };
        break;
      case 'left':
        calloutStyle = {
          top: targetRect.top + targetRect.height / 2,
          left: targetRect.left - spacing,
          transform: 'translate(-100%, -50%)',
        };
        break;
      case 'right':
        calloutStyle = {
          top: targetRect.top + targetRect.height / 2,
          left: targetRect.right + spacing,
          transform: 'translate(0, -50%)',
        };
        break;
      case 'bottom-right':
        calloutStyle = {
          top: targetRect.bottom + spacing,
          right: window.innerWidth - targetRect.right,
          // no transform needed for horizontal positioning here, it anchors right
        };
        break;
      case 'top-right':
        calloutStyle = {
          bottom: window.innerHeight - targetRect.top + spacing,
          right: window.innerWidth - targetRect.right,
        };
        break;
      case 'center':
      default:
        calloutStyle = {
          top: targetRect.top + targetRect.height / 2,
          left: targetRect.left + targetRect.width / 2,
          transform: 'translate(-50%, -50%)',
        };
        break;
    }
    
    // Boundary checks to prevent callout from going offscreen
    // A more robust implementation would check window bounds and flip the position, 
    // but this suffices for the basic layout.
  }

  return (
    <>
      <div className={`tour-shield ${!targetFound ? 'tour-shield-dark' : ''}`} />
      {targetFound && targetRect && (
        <div
          className="tour-spotlight"
          style={{
            top: targetRect.top - 4,
            left: targetRect.left - 4,
            width: targetRect.width + 8,
            height: targetRect.height + 8,
          }}
        />
      )}
      <div
        className="tour-callout"
        style={calloutStyle}
        data-position={targetFound ? currentStep.position : 'center'}
      >
        <SectorumPanel corners style={{ padding: '16px' }}>
          <div className="tour-callout-header">
            <h3 className="tour-callout-title">{currentStep.title}</h3>
            <span style={{ fontSize: '10px', color: 'var(--color-muted)' }}>
              {currentStepIndex + 1} / {tutorialSteps.length}
            </span>
          </div>
          <div className="tour-callout-body">
            {currentStep.copy}
          </div>
          <div className="tour-callout-footer">
            <SectorumButton variant="ghost" size="sm" onClick={skipTour}>
              SKIP
            </SectorumButton>
            <div style={{ display: 'flex', gap: '8px' }}>
              {currentStepIndex > 0 && (
                <SectorumButton variant="ghost" size="sm" onClick={prevStep}>
                  ◀ BACK
                </SectorumButton>
              )}
              <SectorumButton variant="primary" size="sm" onClick={isLastStep ? finishTour : nextStep}>
                {isLastStep ? 'FINISH ✓' : 'NEXT ▶'}
              </SectorumButton>
            </div>
          </div>
          {targetFound && <div className="tour-arrow" />}
        </SectorumPanel>
      </div>
    </>
  );
}
