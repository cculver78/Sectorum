import { describe, expect, it } from 'vitest';
import { getActivityPresentation } from '../features/activity/activityPresentation';

describe('activityPresentation', () => {
  it('classifies exact backend destruction strings', () => {
    // Should hit destruction before combat despite containing "attacks" and "destroyed" (if applicable)
    const event1 = { message: "A RED MATTER DEVICE HAS EXPLODED! THE PLANET IS DESTROYED!" };
    expect(getActivityPresentation(event1)).toEqual({
      category: 'DESTRUCTION',
      icon: 'explosion',
      tone: 'danger',
      label: 'Destruction',
    });

    const event2 = { message: "PlayerOne destroyed the enemy ship!" };
    expect(getActivityPresentation(event2)).toEqual({
      category: 'DESTRUCTION',
      icon: 'explosion',
      tone: 'danger',
      label: 'Destruction',
    });
  });

  it('classifies exact backend combat/raid strings', () => {
    const event = { message: "R. LEE EMERY'S HAT SUCCESSFULLY RAIDS THE DARK MATTER DESTROYER!" };
    expect(getActivityPresentation(event)).toEqual({
      category: 'COMBAT',
      icon: 'crosshair',
      tone: 'danger',
      label: 'Combat',
    });
  });

  it('classifies PvE threat clears and Quantum Key theft as combat', () => {
    const expected = {
      category: 'COMBAT',
      icon: 'crosshair',
      tone: 'danger',
      label: 'Combat',
    } as const;

    expect(getActivityPresentation({ message: 'Riker clears a PvE threat objective in Sector #396.' })).toEqual(expected);
    expect(getActivityPresentation({ message: 'The Quantum Raider uses its Quantum Key to steal 25 credits.' })).toEqual(expected);
  });

  it('classifies construction events', () => {
    const event = { message: "PlayerOne builds a new port!" };
    expect(getActivityPresentation(event)).toEqual({
      category: 'CONSTRUCTION',
      icon: 'wrench',
      tone: 'warning',
      label: 'Construction',
    });
  });

  it('classifies economy events', () => {
    const event = { message: "PlayerOne buys a port." };
    expect(getActivityPresentation(event)).toEqual({
      category: 'ECONOMY',
      icon: 'money',
      tone: 'warning',
      label: 'Economy',
    });
  });

  it('classifies casino events (wins, losses, ties)', () => {
    const winEvent = { message: "PlayerOne wins $50,000 at Drift Racer!" };
    expect(getActivityPresentation(winEvent)).toEqual({
      category: 'CASINO',
      icon: 'casino',
      tone: 'warning',
      label: 'Casino Event',
    });

    const lossEvent = { message: "PlayerOne loses $10,000 at Korva's Vault!" };
    expect(getActivityPresentation(lossEvent)).toEqual({
      category: 'CASINO',
      icon: 'casino',
      tone: 'warning',
      label: 'Casino Event',
    });

    const tieEvent = { message: "PlayerOne ties a game of Blork Flork Scimitars! The house wins all ties..." };
    expect(getActivityPresentation(tieEvent)).toEqual({
      category: 'CASINO',
      icon: 'casino',
      tone: 'warning',
      label: 'Casino Event',
    });
  });

  it('classifies travel/movement events', () => {
    const event1 = { message: "PlayerOne enters the game." };
    expect(getActivityPresentation(event1)).toEqual({
      category: 'TRAVEL',
      icon: 'rocket',
      tone: 'primary',
      label: 'Travel/Entry',
    });

    const event2 = { message: "PlayerOne warps into Sector 10" };
    expect(getActivityPresentation(event2)).toEqual({
      category: 'TRAVEL',
      icon: 'rocket',
      tone: 'primary',
      label: 'Travel/Entry',
    });

    expect(getActivityPresentation({ message: 'The Nova Nomad rises from the stellar dust, ready to conquer.' })).toEqual({
      category: 'TRAVEL',
      icon: 'rocket',
      tone: 'primary',
      label: 'Travel/Entry',
    });

    expect(getActivityPresentation({ message: 'The Comet Conqueror descends like a comet from the outer rim.' })).toEqual({
      category: 'TRAVEL',
      icon: 'rocket',
      tone: 'primary',
      label: 'Travel/Entry',
    });

    expect(getActivityPresentation({ message: 'Commander teleports into the system, smelling faintly of ozone.' })).toEqual({
      category: 'TRAVEL',
      icon: 'rocket',
      tone: 'primary',
      label: 'Travel/Entry',
    });

    expect(getActivityPresentation({ message: 'Commander boots up their warp drive and makes a grand entrance.' })).toEqual({
      category: 'TRAVEL',
      icon: 'rocket',
      tone: 'primary',
      label: 'Travel/Entry',
    });
  });

  it('classifies defense events', () => {
    const event = { message: "PlayerOne deploys fighters." };
    expect(getActivityPresentation(event)).toEqual({
      category: 'DEFENSE',
      icon: 'shield',
      tone: 'info',
      label: 'Defense/Tactical',
    });
  });

  it('classifies unknown events with fallback', () => {
    const event = { message: "Something completely unexpected happened." };
    expect(getActivityPresentation(event)).toEqual({
      category: 'UNKNOWN',
      icon: 'info',
      tone: 'muted',
      label: 'Unknown Activity',
    });
  });

  it('verifies precedence rules: destruction vs combat', () => {
    // Should be DESTRUCTION because "destroyed" is caught before "attack"
    const event = { message: "PlayerOne's attack destroyed the target!" };
    expect(getActivityPresentation(event).category).toBe('DESTRUCTION');
  });

  it('classifies SWARM login events with star icon and success tone', () => {
    const event = { message: "Dark Helmet logged in via S.W.A.R.M." };
    expect(getActivityPresentation(event)).toEqual({
      category: 'SYSTEM',
      icon: 'star',
      tone: 'success',
      label: 'SWARM Login',
    });
  });
});
