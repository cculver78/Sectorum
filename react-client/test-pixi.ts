import { Graphics } from 'pixi.js';

const g = new Graphics();
try {
  g.circle(0, 0, 10);
  g.fill({ color: 0xff0000 });
  g.stroke({ color: 0x00ff00, width: 2 });
  console.log('Pixi API is valid');
} catch (e) {
  console.error('Pixi API error:', e);
}
