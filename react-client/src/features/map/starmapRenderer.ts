import {
  Application,
  Assets,
  Container,
  Graphics,
  Sprite,
  Text,
  TextStyle,
  Ticker,
  Texture,
} from 'pixi.js';
import { SECTOR_GRID_STEP, SECTOR_TILE_SIZE } from './starmapLayout';
import type { StarmapLayout, StarmapNamedStar, StarmapSectorNode } from './starmapTypes';

const ASSET_ROOT = '/assets/images';
const MIN_ZOOM = 0.1;
const MAX_ZOOM = 4;
const PLANET_CLASSES = ['c', 'h', 'k', 'l', 'm', 'o', 'u'];

export class StarmapRenderer {
  public app: Application;

  private backgroundLayer = new Container();
  private linkLayer = new Container();
  private routeLayer = new Container();
  private starLayer = new Container();
  private nodeLayer = new Container();
  private highlightLayer = new Container();
  private labelLayer = new Container();
  private starLabelLayer = new Container();
  private viewport = new Container();

  private isDragging = false;
  public isDestroyed = false;
  private lastDragPos = { x: 0, y: 0 };
  private zoomLevel = 1;
  private showStars = true;
  private namingModeActive = false;
  private textures = new Map<string, Texture>();
  private eligibleStarSprites: Graphics[] = [];
  private pulseElapsed = 0;

  public onSectorSelect?: (sectorNumber: number) => void;
  public onMapBackgroundClick?: () => void;
  public onSectorRightClick?: (sectorNumber: number, x: number, y: number) => void;
  public onNamedStarSelect?: (star: StarmapNamedStar) => void;

  private nodeSprites = new Map<number, Graphics>();
  private currentLayout?: StarmapLayout;

  constructor(private containerEl: HTMLDivElement) {
    this.app = new Application();
  }

  public async init() {
    await this.app.init({
      resizeTo: this.containerEl,
      backgroundColor: 0x050914,
      antialias: true,
      resolution: window.devicePixelRatio || 1,
      autoDensity: true,
    });

    if (this.isDestroyed) {
      this.app.destroy({ removeView: true });
      return;
    }

    this.containerEl.appendChild(this.app.canvas);
    await this.loadTextures();

    this.app.stage.addChild(this.backgroundLayer);
    this.app.stage.addChild(this.viewport);
    this.viewport.addChild(this.linkLayer);
    this.viewport.addChild(this.routeLayer);
    this.viewport.addChild(this.starLayer);
    this.viewport.addChild(this.nodeLayer);
    this.viewport.addChild(this.highlightLayer);
    this.viewport.addChild(this.labelLayer);
    this.viewport.addChild(this.starLabelLayer);

    this.app.stage.eventMode = 'static';
    this.app.stage.hitArea = this.app.screen;
    this.app.stage.on('pointerdown', this.onPointerDown);
    this.app.stage.on('pointertap', this.onStageTap);
    this.app.stage.on('pointerup', this.onPointerUp);
    this.app.stage.on('pointerupoutside', this.onPointerUp);
    this.app.stage.on('pointermove', this.onPointerMove);
    this.app.ticker.add(this.animateEligibleStars);
    this.containerEl.addEventListener('wheel', this.onWheel, { passive: false });
    window.addEventListener('resize', this.onResize);
    this.renderBackground();
  }

  public destroy() {
    this.isDestroyed = true;
    this.containerEl.removeEventListener('wheel', this.onWheel);
    window.removeEventListener('resize', this.onResize);
    try {
      if (this.app) this.app.destroy({ removeView: true });
    } catch (e) {
      console.warn('PixiJS cleanup interrupted during strict-mode unmount:', e);
    }
  }

  public renderLayout(layout: StarmapLayout, showStars = true, namingModeActive = false) {
    this.currentLayout = layout;
    this.showStars = showStars;
    this.namingModeActive = namingModeActive;
    this.clearLayer(this.linkLayer);
    this.clearLayer(this.routeLayer);
    this.clearLayer(this.starLayer);
    this.clearLayer(this.nodeLayer);
    this.clearLayer(this.labelLayer);
    this.clearLayer(this.starLabelLayer);
    this.clearLayer(this.highlightLayer);
    this.nodeSprites.clear();
    this.eligibleStarSprites = [];
    this.starLayer.visible = showStars;
    this.starLabelLayer.visible = showStars;

    const nodeBySector = new Map(layout.nodes.map((node) => [node.sectorNumber, node]));
    this.renderLinks(layout, nodeBySector);
    this.renderRoute(layout, nodeBySector);
    if (showStars) this.renderNamedStars(layout);
    layout.nodes.forEach((node) => this.renderSector(node));
    this.updateLabelVisibility();
  }

  public centerOnSector(sectorNumber: number) {
    if (!this.app || !this.app.renderer) return;
    const node = this.currentLayout?.nodes.find((candidate) => candidate.sectorNumber === sectorNumber);
    if (!node) return;

    this.centerOnPosition(node.x, node.y);
  }

  public centerOnGridPosition(col: number, row: number, subColOffset: number, subRowOffset: number) {
    if (!this.currentLayout) return;
    const x = (col + subColOffset - this.currentLayout.coordinateCenter.x) * SECTOR_GRID_STEP;
    const y = (row + subRowOffset - this.currentLayout.coordinateCenter.y) * SECTOR_GRID_STEP;
    this.centerOnPosition(x, y);
  }

  private centerOnPosition(x: number, y: number) {
    if (!this.app || !this.app.renderer) return;
    this.viewport.scale.set(this.zoomLevel);
    this.viewport.x = (this.app.screen.width / 2) - (x * this.zoomLevel);
    this.viewport.y = (this.app.screen.height / 2) - (y * this.zoomLevel);
  }

  public zoom(delta: number, centerX?: number, centerY?: number) {
    if (!this.app || !this.app.renderer) return;

    const oldZoom = this.zoomLevel;
    this.zoomLevel = Math.max(MIN_ZOOM, Math.min(MAX_ZOOM, this.zoomLevel + delta));
    const cx = centerX ?? this.app.screen.width / 2;
    const cy = centerY ?? this.app.screen.height / 2;
    const scaleDiff = this.zoomLevel / oldZoom;

    this.viewport.x = cx - (cx - this.viewport.x) * scaleDiff;
    this.viewport.y = cy - (cy - this.viewport.y) * scaleDiff;
    this.viewport.scale.set(this.zoomLevel);
    this.updateLabelVisibility();
  }

  private async loadTextures() {
    const assets: Record<string, string> = {
      background: `${ASSET_ROOT}/bluestarbackground.png`,
      sector: `${ASSET_ROOT}/map/space0.png`,
      port: `${ASSET_ROOT}/port.png`,
      warp: `${ASSET_ROOT}/map/warpindicator.png`,
    };
    PLANET_CLASSES.forEach((planetClass) => {
      assets[`planet-${planetClass}`] = `${ASSET_ROOT}/map/class${planetClass}.png`;
    });

    await Promise.all(Object.entries(assets).map(async ([key, path]) => {
      try {
        this.textures.set(key, await Assets.load<Texture>(path));
      } catch {
        // Vector fallbacks keep the map usable if an optional asset is missing.
      }
    }));
  }

  private renderBackground() {
    this.clearLayer(this.backgroundLayer);
    const background = this.textures.get('background');
    if (background) {
      const sprite = new Sprite(background);
      sprite.width = this.app.screen.width;
      sprite.height = this.app.screen.height;
      sprite.alpha = 0.42;
      this.backgroundLayer.addChild(sprite);
    }

    const overlay = new Graphics();
    overlay.rect(0, 0, this.app.screen.width, this.app.screen.height);
    overlay.fill({ color: 0x020711, alpha: 0.68 });
    this.backgroundLayer.addChild(overlay);

    const vignette = new Graphics();
    vignette.rect(0, 0, this.app.screen.width, this.app.screen.height);
    vignette.stroke({ color: 0x2b8cad, width: 1, alpha: 0.35 });
    this.backgroundLayer.addChild(vignette);
  }

  private clearLayer(layer: Container) {
    layer.removeChildren().forEach((child) => child.destroy({ children: true }));
  }

  private renderLinks(layout: StarmapLayout, nodeBySector: Map<number, StarmapSectorNode>) {
    layout.links.forEach((link) => {
      const fromNode = nodeBySector.get(link.fromSector);
      const toNode = nodeBySector.get(link.toSector);
      if (!fromNode || !toNode) return;

      const linkG = new Graphics();
      linkG.moveTo(fromNode.x, fromNode.y);
      linkG.lineTo(toNode.x, toNode.y);
      linkG.stroke({
        color: link.isWormhole ? 0xe06cff : 0x78bdd2,
        width: link.isWormhole ? 3 : 1.5,
        alpha: link.isWormhole ? 0.72 : 0.48,
      });
      this.linkLayer.addChild(linkG);
      if (link.isOneWay) this.drawArrowhead(this.linkLayer, fromNode, toNode, link.isWormhole ? 0xe06cff : 0x78bdd2);
    });
  }

  private renderRoute(layout: StarmapLayout, nodeBySector: Map<number, StarmapSectorNode>) {
    if (!layout.routePath || layout.routePath.length < 2) return;
    const routeG = new Graphics();
    let started = false;
    layout.routePath.forEach((sectorNumber) => {
      const node = nodeBySector.get(sectorNumber);
      if (!node) return;
      if (!started) {
        routeG.moveTo(node.x, node.y);
        started = true;
      } else {
        routeG.lineTo(node.x, node.y);
      }
    });
    routeG.stroke({ color: 0x44e6ff, width: 5, alpha: 0.9 });
    this.routeLayer.addChild(routeG);
  }

  private renderNamedStars(layout: StarmapLayout) {
    if (!layout.namedStars) return;

    layout.namedStars.forEach(star => {
      // Determine colors based on SpectralClass
      let color = 0xffd2a1; // G type default
      switch (star.spectralClass?.toUpperCase()) {
        case 'O': color = 0x9db4ff; break;
        case 'B': color = 0xafc3ff; break;
        case 'A': color = 0xdad8ff; break;
        case 'F': color = 0xfaf4ea; break;
        case 'G': color = 0xffd2a1; break;
        case 'K': color = 0xffa500; break;
        case 'M': color = 0xff4500; break;
      }

      // Candidate stars sit in the 16px lanes between sector cards.
      const radius = 5 + Math.min(3, Math.max(1, star.magnitude || 1));

      // Draw Star Core
      const starG = new Graphics();
      starG.circle(star.x, star.y, radius);
      starG.fill({ color, alpha: star.isNamed ? 1 : 0.78 });

      // Draw Glow
      starG.circle(star.x, star.y, radius * 1.8);
      starG.fill({ color, alpha: star.isNamed ? 0.3 : 0.14 });
      starG.eventMode = 'static';
      starG.cursor = star.isNamed || this.namingModeActive ? 'pointer' : 'default';
      starG.on('pointertap', (event: any) => {
        event.stopPropagation?.();
        this.onNamedStarSelect?.(star);
      });
      if (!star.isNamed && this.namingModeActive) this.eligibleStarSprites.push(starG);

      this.starLayer.addChild(starG);

      if (!star.isNamed) return;

      // Label
      const label = new Text({
        text: star.name,
        style: new TextStyle({
          fontFamily: 'Inter, system-ui, sans-serif',
          fontSize: 9,
          fill: 0xffe6a3,
          fontWeight: 'bold',
        }),
      });
      label.anchor.set(0.5);
      label.position.set(star.x, star.y + radius * 1.8 + 9);

      const plaque = new Graphics();
      plaque.roundRect(
        star.x - label.width / 2 - 6,
        star.y + radius * 1.8 + 2,
        label.width + 12,
        16,
        3,
      );
      plaque.fill({ color: 0x06111e, alpha: 0.88 });
      plaque.stroke({ color: 0xffd86a, width: 1, alpha: 0.8 });
      this.starLabelLayer.addChild(plaque);
      this.starLabelLayer.addChild(label);
    });
  }

  private renderSector(node: StarmapSectorNode) {
    const half = SECTOR_TILE_SIZE / 2;
    const dangerous = node.hasUnknownAssets || (node.escalationLevel || 0) > 0;
    const baseColor = node.visited ? (node.safeZone ? 0x0d354c : 0x123d4a) : 0x101a2c;
    const borderColor = !node.visited ? 0xef5965 : dangerous ? 0xf05d68 : 0x3ccf9a;

    const card = new Graphics();
    card.rect(-half, -half, SECTOR_TILE_SIZE, SECTOR_TILE_SIZE);
    card.fill({ color: baseColor, alpha: node.visited ? 0.72 : 0.84 });
    card.eventMode = 'static';
    card.cursor = 'pointer';
    card.on('pointertap', (event: any) => {
      event.stopPropagation?.();
      if (event.button === 2 || (event.pointerType === 'mouse' && event.nativeEvent?.button === 2)) {
        this.onSectorRightClick?.(node.sectorNumber, event.global.x, event.global.y);
      } else {
        this.onSectorSelect?.(node.sectorNumber);
      }
    });
    card.on('rightdown', (event: any) => {
      event.stopPropagation?.();
      this.onSectorRightClick?.(node.sectorNumber, event.global.x, event.global.y);
    });
    card.position.set(node.x, node.y);
    this.nodeLayer.addChild(card);
    this.nodeSprites.set(node.sectorNumber, card);

    const sectorTexture = this.textures.get('sector');
    if (sectorTexture && node.visited) {
      const tile = new Sprite(sectorTexture);
      tile.width = SECTOR_TILE_SIZE - 4;
      tile.height = SECTOR_TILE_SIZE - 4;
      tile.anchor.set(0.5);
      tile.alpha = 0.58;
      tile.position.set(node.x, node.y);
      tile.eventMode = 'none';
      this.nodeLayer.addChild(tile);
    }

    const frame = new Graphics();
    frame.rect(-half, -half, SECTOR_TILE_SIZE, SECTOR_TILE_SIZE);
    frame.stroke({ color: borderColor, width: node.visited ? 1.5 : 2, alpha: 0.9 });
    frame.position.set(node.x, node.y);
    frame.eventMode = 'none';
    this.nodeLayer.addChild(frame);

    this.renderPort(node);
    this.renderPlanets(node);
    this.renderWarpTargets(node);
    this.renderStatusBadges(node);
    this.renderGatewayBeacon(node);

    if (node.isCurrent || node.isSelected) {
      const highlight = new Graphics();
      highlight.rect(-half - 7, -half - 7, SECTOR_TILE_SIZE + 14, SECTOR_TILE_SIZE + 14);
      highlight.stroke({ color: node.isCurrent ? 0x54ffc1 : 0xffd86a, width: node.isCurrent ? 3 : 2, alpha: 0.95 });
      highlight.position.set(node.x, node.y);
      this.highlightLayer.addChild(highlight);
    }

    const numberLabel = new Text({
      text: node.visited ? node.sectorNumber.toString() : '?',
      style: new TextStyle({ fontFamily: 'Inter, sans-serif', fontSize: 22, fontWeight: '700', fill: node.visited ? '#e9fbff' : '#f17d86', align: 'center' }),
    });
    numberLabel.anchor.set(0.5);
    numberLabel.position.set(node.x, node.y + 2);
    this.labelLayer.addChild(numberLabel);

    if (node.portClassification) {
      const classification = new Text({
        text: node.portClassification,
        style: new TextStyle({ fontFamily: 'Inter, sans-serif', fontSize: 9, fontWeight: '700', fill: '#72e4f4', letterSpacing: 1 }),
      });
      classification.anchor.set(0.5);
      // Keep the buy/sell code with the port artwork instead of competing
      // with planet icons at the bottom of the sector card.
      classification.position.set(node.x, node.y - 20);
      this.labelLayer.addChild(classification);
    }
  }

  private renderPort(node: StarmapSectorNode) {
    if (!node.visited || !node.portType) return;
    const texture = this.textures.get('port');
    if (texture) {
      const port = new Sprite(texture);
      port.width = 25;
      port.height = 25;
      port.anchor.set(0.5);
      port.position.set(node.x, node.y - 38);
      port.eventMode = 'none';
      this.nodeLayer.addChild(port);
      return;
    }

    const fallback = new Graphics();
    fallback.circle(node.x, node.y - 38, 10);
    fallback.fill({ color: 0xffd44d, alpha: 0.9 });
    fallback.stroke({ color: 0xffffff, width: 1, alpha: 0.7 });
    this.nodeLayer.addChild(fallback);
  }

  private renderPlanets(node: StarmapSectorNode) {
    if (!node.visited || node.planetClasses.length === 0) return;
    const visiblePlanets = node.planetClasses.slice(0, 4);
    const spacing = 22;
    const startX = node.x - ((visiblePlanets.length - 1) * spacing) / 2;
    visiblePlanets.forEach((planetClass, index) => {
      const texture = this.textures.get(`planet-${planetClass.toLowerCase()}`);
      const x = startX + index * spacing;
      const y = node.y + 37;
      if (texture) {
        const planet = new Sprite(texture);
        planet.width = 18;
        planet.height = 18;
        planet.anchor.set(0.5);
        planet.position.set(x, y);
        planet.eventMode = 'none';
        this.nodeLayer.addChild(planet);
      } else {
        const fallback = new Graphics();
        fallback.circle(x, y, 7);
        fallback.fill({ color: 0x69b9ff, alpha: 0.8 });
        fallback.stroke({ color: 0xd8f5ff, width: 1, alpha: 0.8 });
        this.nodeLayer.addChild(fallback);
      }
    });
  }

  private renderWarpTargets(node: StarmapSectorNode) {
    if (!node.visited || node.warpTargets.length === 0) return;
    const half = SECTOR_TILE_SIZE / 2;
    const warpStyle = new TextStyle({
      fontFamily: 'Inter, sans-serif',
      fontSize: 8,
      fontWeight: '700',
      fill: '#f0fcff',
      align: 'left',
    });
    node.warpTargets.slice(0, 5).forEach((target, index) => {
      const y = node.y - 40 + index * 14;
      const x = node.x - half + 6;
      const backing = new Graphics();
      backing.rect(x - 3, y - 7, 25, 14);
      backing.fill({ color: 0x06121d, alpha: 0.96 });
      backing.stroke({ color: 0x8dd9e8, width: 0.75, alpha: 0.9 });
      this.labelLayer.addChild(backing);

      const label = new Text({ text: target.toString(), style: warpStyle });
      label.anchor.set(0, 0.5);
      label.position.set(x, y);
      this.labelLayer.addChild(label);
    });
  }

  private renderStatusBadges(node: StarmapSectorNode) {
    if (node.hasNote) {
      const noteColor = node.noteType === 'bad' ? 0xff4e63 : node.noteType === 'warning' ? 0xffbd43 : node.noteType === 'good' ? 0x47e68e : 0xa9d8ff;
      const note = new Graphics();
      note.circle(node.x + 45, node.y - 45, 6);
      note.fill({ color: noteColor });
      note.stroke({ color: 0x07101a, width: 2 });
      this.nodeLayer.addChild(note);
    }

    if (node.activeObjective || node.hasUnknownAssets) {
      const badge = new Graphics();
      badge.circle(node.x + 44, node.y + 44, 8);
      badge.fill({ color: node.activeObjective ? 0xffc83d : 0xff5968, alpha: 0.95 });
      this.nodeLayer.addChild(badge);
      const badgeText = new Text({
        text: node.activeObjective ? '!' : '⚠',
        style: new TextStyle({ fontFamily: 'Inter, sans-serif', fontSize: 9, fontWeight: '700', fill: '#08111b' }),
      });
      badgeText.anchor.set(0.5);
      badgeText.position.set(node.x + 44, node.y + 44);
      this.labelLayer.addChild(badgeText);
    }
  }

  private renderGatewayBeacon(node: StarmapSectorNode) {
    if (node.hasGateway) {
      const beacon = new Graphics();
      beacon.circle(node.x - 45, node.y - 45, 8);
      beacon.fill({ color: 0xa841ff });
      beacon.stroke({ color: 0xffffff, width: 2 });
      this.nodeLayer.addChild(beacon);
      
      const label = new Text({
        text: 'GATEWAY',
        style: new TextStyle({ fontFamily: 'Inter, sans-serif', fontSize: 8, fontWeight: '800', fill: '#e4b3ff' }),
      });
      label.anchor.set(0.5);
      label.position.set(node.x - 45, node.y - 60);
      this.labelLayer.addChild(label);
    }
  }

  private drawArrowhead(layer: Container, fromNode: StarmapSectorNode, toNode: StarmapSectorNode, color: number) {
    const angle = Math.atan2(toNode.y - fromNode.y, toNode.x - fromNode.x);
    const distance = Math.hypot(toNode.x - fromNode.x, toNode.y - fromNode.y);
    const x = fromNode.x + Math.cos(angle) * Math.max(0, distance - SECTOR_TILE_SIZE / 2 - 12);
    const y = fromNode.y + Math.sin(angle) * Math.max(0, distance - SECTOR_TILE_SIZE / 2 - 12);
    const size = 7;
    const arrow = new Graphics();
    arrow.moveTo(x, y);
    arrow.lineTo(x - Math.cos(angle - Math.PI / 6) * size, y - Math.sin(angle - Math.PI / 6) * size);
    arrow.lineTo(x - Math.cos(angle + Math.PI / 6) * size, y - Math.sin(angle + Math.PI / 6) * size);
    arrow.closePath();
    arrow.fill({ color, alpha: 0.9 });
    layer.addChild(arrow);
  }

  private updateLabelVisibility() {
    this.labelLayer.visible = this.zoomLevel > 0.35;
    this.starLabelLayer.visible = this.showStars && this.zoomLevel > 0.4;
  }

  private animateEligibleStars = (ticker: Ticker) => {
    if (!this.namingModeActive || this.eligibleStarSprites.length === 0) return;
    this.pulseElapsed += ticker.deltaTime / 60;
    const alpha = 0.675 + Math.sin(this.pulseElapsed * 2.2) * 0.275;
    this.eligibleStarSprites.forEach((star) => {
      star.alpha = alpha;
    });
  };

  private onResize = () => {
    if (!this.isDestroyed) this.renderBackground();
  };

  private onStageTap = (event: any) => {
    // Sector cards handle their own taps. A tap that lands on the Pixi stage
    // itself is a map-background click and dismisses the HTML inspector.
    if (event.target === this.app.stage) {
      this.onMapBackgroundClick?.();
    }
  };

  private onPointerDown = (event: any) => {
    if (event.pointerType === 'mouse' && event.button !== 0) return;
    this.isDragging = true;
    this.lastDragPos = { x: event.global.x, y: event.global.y };
  };

  private onPointerUp = () => {
    this.isDragging = false;
  };

  private onPointerMove = (event: any) => {
    if (!this.isDragging) return;
    this.viewport.x += event.global.x - this.lastDragPos.x;
    this.viewport.y += event.global.y - this.lastDragPos.y;
    this.lastDragPos = { x: event.global.x, y: event.global.y };
  };

  private onWheel = (event: WheelEvent) => {
    event.preventDefault();
    this.zoom(event.deltaY < 0 ? 0.2 : -0.2, event.offsetX, event.offsetY);
  };
}
