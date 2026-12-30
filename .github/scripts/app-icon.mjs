#!/usr/bin/env node
// No npm packages. Writes the app icon, splash and README icon SVGs from the committed radio glyph.
// Colours come from src/DabRadio.App/Resources/AppIcon/palette.json, which AppIconColourTests also reads.
// The MAUI build rasterises these SVGs: plain paths, solid fills, linearGradient, fill-opacity,
// fill-rule nonzero/evenodd and transform translate only — the rasteriser renders all of these
// (checked against the resizetizer's PNG output for the committed icon set).
//
// Usage: app-icon.mjs
import { readFileSync, writeFileSync } from 'node:fs';
import { join, resolve, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const resources = 'src/DabRadio.App/Resources';
const palette = JSON.parse(readFileSync(join(repo, resources, 'AppIcon/palette.json'), 'utf8'));

function colour(name) {
  const value = palette[name];
  if (!value) throw new Error(`palette.json has no "${name}"`);
  return value;
}

// Android's adaptive-icon canvas. Launchers show the central 72 units; the safe circle is 66 across.
const CANVAS = 108;

// The radio glyph: antenna with its tip dot, body, then three grille slots and two knobs cut out of the
// body with fill-rule="evenodd" — those subpaths wind the other way, so evenodd punches them out.
const GLYPH = 'M64,40 L78,18 L81.4,20.2 L68.8,40 Z M81.36,13.53 a3,3 0 1,0 0,6 a3,3 0 1,0 0,-6 Z M32,40 h44 a12,12 0 0 1 12,12 v24 a12,12 0 0 1 -12,12 h-44 a12,12 0 0 1 -12,-12 v-24 a12,12 0 0 1 12,-12 Z M32.25,50 h23.5 a2.25,2.25 0 0 1 0,4.5 h-23.5 a2.25,2.25 0 0 1 0,-4.5 Z M32.25,58 h23.5 a2.25,2.25 0 0 1 0,4.5 h-23.5 a2.25,2.25 0 0 1 0,-4.5 Z M32.25,66 h23.5 a2.25,2.25 0 0 1 0,4.5 h-23.5 a2.25,2.25 0 0 1 0,-4.5 Z M72,48.5 a5.5,5.5 0 1,0 0,11 a5.5,5.5 0 1,0 0,-11 Z M72,62.5 a5.5,5.5 0 1,0 0,11 a5.5,5.5 0 1,0 0,-11 Z';

// The shadow copy sits 2.2 units under the glyph; the light splash takes the lighter shadow.
const SHADOW = { 'shadow-dark': 0.5, 'shadow-light': 0.32 };

const gradient = (id, prefix) => [
  `  <linearGradient id="${id}" x1="0" y1="0" x2="0" y2="1">`,
  `    <stop offset="0" stop-color="${colour(`${prefix}-top`)}" />`,
  `    <stop offset="0.55" stop-color="${colour(`${prefix}-mid`)}" />`,
  `    <stop offset="1" stop-color="${colour(`${prefix}-bottom`)}" />`,
  '  </linearGradient>',
];

const shadowPath = (shadow, indent) =>
  `${indent}<path d="${GLYPH}" fill="${colour(shadow)}" fill-opacity="${SHADOW[shadow]}" fill-rule="evenodd" transform="translate(0 2.2)" />`;
const bodyPath = (id, indent) => `${indent}<path d="${GLYPH}" fill="url(#${id})" fill-rule="evenodd" />`;
const background = (indent) => `${indent}<rect width="${CANVAS}" height="${CANVAS}" fill="${colour('icon-background')}" />`;

const OUTPUTS = [
  { file: `${resources}/AppIcon/appicon.svg`, lines: [background('  ')] },
  {
    file: `${resources}/AppIcon/appiconfg.svg`,
    lines: [...gradient('signal', 'signal'), shadowPath('shadow-dark', '  '), bodyPath('signal', '  ')],
  },
  {
    file: `${resources}/AppIcon/appicon_monochrome.svg`,
    lines: [`  <path d="${GLYPH}" fill="${colour('monochrome')}" fill-rule="evenodd" />`],
  },
  {
    // The light splash would swallow the bright top of the gradient, so it has its own deeper one.
    file: `${resources}/Splash/splash.svg`,
    lines: [...gradient('signal', 'signal-deep'), shadowPath('shadow-light', '  '), bodyPath('signal', '  ')],
  },
  {
    file: 'docs/images/readme/icon.svg',
    lines: [background('  '), ...gradient('signal', 'signal'), shadowPath('shadow-dark', '  '), bodyPath('signal', '  ')],
  },
];

const open = `<svg xmlns="http://www.w3.org/2000/svg" width="${CANVAS}" height="${CANVAS}" viewBox="0 0 ${CANVAS} ${CANVAS}">`;

for (const { file, lines } of OUTPUTS) {
  writeFileSync(join(repo, file), [open, ...lines, '</svg>', ''].join('\n'));
  console.log(`wrote ${file}`);
}