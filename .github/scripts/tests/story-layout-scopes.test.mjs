// Run by story-layout-scopes-test.sh (node --test).
import { test } from 'node:test';
import assert from 'node:assert/strict';
import {
  CARD_WIDTH, COMPONENT_WIDTH, PHONE_WIDTH, SCREEN_PAGE_WIDTH, defaultScopes, frameFindings, measureFor, qualifyScope, rightEdge, slug, storiesOf,
} from '../story-layout-scopes.mjs';

const prefix = 'DAB Radio';
const source = (title) => `@attribute [Stories(StoryTitles.Prefix + "/${title}")]\n<Story Name="Mid week" />\n<Story Name="Empty (new)"/>`;

test('slug lowercases and joins words with single dashes', () => {
  assert.equal(slug('DAB Radio/This Week'), 'dab-radio-this-week');
  assert.equal(slug(' Empty (new) '), 'empty-new');
});

test('a scope without the story prefix gets it prepended', () => {
  assert.equal(qualifyScope('Screens/', prefix), 'DAB Radio/Screens/');
  assert.equal(qualifyScope('DAB Radio/Screens/', prefix), 'DAB Radio/Screens/');
});

test('the default scope is the screen stories', () => {
  assert.deepEqual(defaultScopes(prefix), ['DAB Radio/Screens/']);
});

test('storiesOf lists every story of a file inside a scope with its id', () => {
  const found = storiesOf(source('Screens/This Week'), ['DAB Radio/Screens/'], prefix);
  assert.deepEqual(found.map((s) => s.id), ['dab-radio-screens-this-week--mid-week', 'dab-radio-screens-this-week--empty-new']);
  assert.equal(found[0].title, 'DAB Radio/Screens/This Week');
});

test('storiesOf skips a file outside every scope or without a title', () => {
  assert.deepEqual(storiesOf(source('Components/Station/StationRow'), ['DAB Radio/Screens/'], prefix), []);
  assert.deepEqual(storiesOf('<Story Name="Lonely" />', ['DAB Radio/Screens/'], prefix), []);
});

test('a screen story is measured inside a phone narrowed to the narrowest phone', () => {
  const measure = measureFor('DAB Radio/Screens/This Week', prefix);
  assert.equal(measure.kind, 'screen');
  assert.equal(measure.phoneWidth, PHONE_WIDTH);
  assert.equal(measure.label, `${PHONE_WIDTH}px phone`);
  assert.equal(PHONE_WIDTH - 32, CARD_WIDTH, 'a card is the phone less 16px side padding');
  assert.ok(measure.pageWidth >= 6 * 2 + PHONE_WIDTH + 2 * 48, 'the page holds the phone frame and preview padding');
  assert.equal(measure.pageWidth, SCREEN_PAGE_WIDTH);
});

test('a component story is measured on the whole page at the component width', () => {
  const measure = measureFor('DAB Radio/Components/StationRow', prefix);
  assert.equal(measure.kind, 'component');
  assert.equal(measure.phoneWidth, null);
  assert.equal(measure.pageWidth, COMPONENT_WIDTH);
  assert.equal(measure.label, `${COMPONENT_WIDTH}px`);
});

test('only the Screens folder of the story prefix is measured as a screen', () => {
  for (const title of ['DAB Radio/ScreensX/Foo', 'DAB Radio/Components/Screens/X', 'Other/Screens/X']) {
    assert.equal(measureFor(title, prefix).kind, 'component', title);
  }
});

test('an edge is measured from the left edge of the frame', () => {
  assert.equal(rightEdge(400, 40), 360);
  assert.equal(rightEdge(300, 0), 300);
});

test('a phone frame of another width replaces the findings with a kit-changed message', () => {
  const screen = measureFor('DAB Radio/Screens/X', prefix);
  assert.deepEqual(frameFindings(screen, PHONE_WIDTH, ['a']), ['a']);
  assert.deepEqual(frameFindings(screen, 412, ['a']), [`phone frame is 412px wide, not ${PHONE_WIDTH}px; the kit's --stories-phone-width changed`]);
});

test('a missing frame keeps the findings, and a component has no frame to check', () => {
  const screen = measureFor('DAB Radio/Screens/X', prefix);
  assert.deepEqual(frameFindings(screen, undefined, ['no phone frame found']), ['no phone frame found']);
  assert.deepEqual(frameFindings(measureFor('DAB Radio/Components/X', prefix), 999, ['a']), ['a']);
});
