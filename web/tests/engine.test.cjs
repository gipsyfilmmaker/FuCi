/*
 * Run with any modern Node (the demo itself needs no Node):
 *   node web/tests/engine.test.cjs
 *
 * Covers: parity with the C# core for 9 SHA-256 golden vectors, parameter boundaries,
 * determinism, formatting, and a broad grid of count/line/poem settings.
 */
const assert = require('assert');
const crypto = require('crypto');
const fs = require('fs');
const path = require('path');
const { create } = require('../src/engine.js');

const data = JSON.parse(fs.readFileSync(path.join(__dirname, '..', 'src', 'data.json'), 'utf8'));
const engine = create(data);
let checks = 0;
function check(value, message) { assert.ok(value, message); checks++; }
function equal(actual, expected, message) {
  assert.strictEqual(actual, expected, message + ' :: actual=' + actual + ' expected=' + expected);
  checks++;
}
function sha256(text) { return crypto.createHash('sha256').update(text, 'utf8').digest('hex'); }

// These nine outputs were byte-identical to the desktop C# core (same request, same seed).
// Hashing keeps the test file small while still detecting any accidental change in templates,
// word order, RNG, planner, or punctuation.
const GOLDEN = [
  { count: 1, line: 10, poem: 96, seed: 1, sha256: '1f752da603a940e769f57df150c3388bf283e7e166667114d19855d4e4b9b8ea' },
  { count: 12, line: 4, poem: 240, seed: 42, sha256: '334ddb98a4c5ae7f86dbb1904013e0d75906e2bd1b0bfe40d777fcd33f192abc' },
  { count: 36, line: 24, poem: 240, seed: 1234, sha256: 'f033a8232369c1cb8e6ca157649c036be8922e4f0ac8d161bcac62592ea89e02' },
  { count: 24, line: 4, poem: 24, seed: 99, sha256: '240214fbb9fa90fac113f02d17cceff898cc38b45d024807d4a247dd5e68320e' },
  { count: 7, line: 13, poem: 24, seed: 7, sha256: '12ccfb76a4adcd772c1f1957ff8fecbe463396b22466926909d9114260e4a8bd' },
  { count: 18, line: 11, poem: 110, seed: 314159, sha256: '14055c6b04ce9bf58ac1899cd87e1cc44b79833e0e651b694a40ea048a1d9673' },
  { count: 30, line: 14, poem: 180, seed: 20261220, sha256: 'faa26884c37a90fc901e10268d8f4ef54e7cdc3486b66fb787a6971bc4d3be8f' },
  { count: 5, line: 24, poem: 240, seed: 77, sha256: '21eec1a8a8322f1edc3bdf48300871a5685c5bf62e0455119eb52ccb024e87a9' },
  { count: 3, line: 21, poem: 40, seed: 11, sha256: 'c5e1e43cdbc5756bbbd1586fc70d3e61fdb21d9489d2a8ef7f57d59af4906fab' }
];

function checkBatch(batch, label) {
  equal(batch.poems.length, batch.count, label + ' poem count');
  equal(batch.totalCharacters, batch.count * batch.poemLength, label + ' total Han characters');
  equal(batch.averagePoemLength, batch.poemLength, label + ' average poem length exact');

  let totalCharacters = 0;
  let totalLines = 0;
  const titles = new Set();
  const allowedStyles = ['抒情', '玄思', '公文', '荒诞'];
  for (let p = 0; p < batch.poems.length; p++) {
    const poem = batch.poems[p];
    check(poem.title.length > 0 && poem.title.length <= 28, label + ' title length');
    const titleHan = engine.countHan(poem.title);
    check(titleHan >= 4 && titleHan <= 28, label + ' title Han length');
    check(!titles.has(poem.title), label + ' title must be unique: ' + poem.title);
    titles.add(poem.title);
    check(allowedStyles.indexOf(poem.styleName) >= 0, label + ' style name');
    check(poem.lines.length >= 1, label + ' poem has lines');
    let poemCharacters = 0;
    for (let l = 0; l < poem.lines.length; l++) {
      const line = poem.lines[l];
      const han = engine.countHan(line.text);
      check(han >= 3 && han <= 32, label + ' line Han length 3..32: ' + han + ' / ' + line.text);
      check(/[，。？！；…—]$/.test(line.text), label + ' line ends with punctuation');
      poemCharacters += han;
    }
    equal(poem.characterCount, poemCharacters, label + ' poem Han count consistency');
    equal(poem.lineCount, poem.lines.length, label + ' poem line count consistency');
    if (batch.count > 1) {
      // Mirrors the desktop full-grid oracle: line counts differ by at most one, and each
      // poem's Han count stays inside the planner's allowed band around its proportional share.
      const minLines = Math.floor(batch.totalLines / batch.count);
      const maxLines = Math.ceil(batch.totalLines / batch.count);
      check(poem.lines.length >= minLines && poem.lines.length <= maxLines, label + ' line counts balanced');
      const band = Math.min(24, Math.max(3, Math.round(batch.poemLength * 0.16)));
      const expected = batch.totalCharacters * poem.lines.length / batch.totalLines;
      const minimum = Math.max(6, Math.round(batch.poemLength * 0.35), 3 * poem.lines.length);
      const maximum = Math.min(32 * poem.lines.length, Math.ceil(expected + band) + 2);
      check(poemCharacters >= minimum && poemCharacters <= maximum,
        label + ' poem characters inside planner band: ' + poemCharacters + ' not in [' + minimum + ',' + maximum + ']');
    }
    totalCharacters += poemCharacters;
    totalLines += poem.lines.length;
  }
  equal(totalCharacters, batch.totalCharacters, label + ' summed characters');
  equal(totalLines, batch.totalLines, label + ' summed lines');
  check(Math.abs(batch.averageLineLength - totalCharacters / totalLines) < 1e-12, label + ' average line consistency');

  // At least one 3–32-character feasible total must have been selected by the planner.
  check(totalLines >= batch.count && totalLines <= Math.floor(batch.totalCharacters / 3), label + ' feasible total lines');
  const text = engine.formatPlainText(batch);
  const expectedBlocks = batch.count;
  equal((text.match(/^(\d{2}) \/ (抒情|玄思|公文|荒诞)\r\n《/gm) || []).length, expectedBlocks, label + ' formatted poem blocks');
  check(!/[^\r]\n/.test(text) && !/\r(?!\n)/.test(text), label + ' CRLF only');
  check(text.endsWith('\r\n'), label + ' text ends with CRLF');
  check(!text.includes('\r\n\r\n\r\n\r\n'), label + ' no runaway blank blocks');
}

function main() {
  console.log('Word entries: ' + Object.values(data.words).reduce((a, b) => a + b.length, 0));
  equal(Object.values(data.words).reduce((a, b) => a + b.length, 0), 2473, 'lexicon entries');
  equal(data.shared.length, 58, 'shared templates');
  equal(data.titles.lyric.length + data.titles.treatise.length + data.titles.bureaucratic.length + data.titles.absurd.length, 42, 'title templates');

  // C#/JS parity goldens
  GOLDEN.forEach((g, i) => {
    const batch = engine.generate({ count: g.count, line: g.line, poem: g.poem, seed: g.seed });
    checkBatch(batch, 'golden#' + i);
    equal(sha256(engine.formatPlainText(batch)), g.sha256, 'golden#' + i + ' sha256');
    equal(batch.seed, g.seed, 'golden#' + i + ' seed echoed');
  });

  // Determinism and seed sensitivity
  const a = engine.formatPlainText(engine.generate({ count: 12, line: 10, poem: 96, seed: 20261220 }));
  const b = engine.formatPlainText(engine.generate({ count: 12, line: 10, poem: 96, seed: 20261220 }));
  const c = engine.formatPlainText(engine.generate({ count: 12, line: 10, poem: 96, seed: 20261221 }));
  equal(a, b, 'same seed is deterministic');
  check(a !== c, 'different seed changes the batch');
  const randomSeedBatch = engine.generate({ count: 1, line: 10, poem: 24 });
  check(Number.isInteger(randomSeedBatch.seed) && randomSeedBatch.seed >= 0 && randomSeedBatch.seed <= 0xFFFFFFFF, 'auto seed in uint32');

  // Validation boundaries
  const bad = [
    { count: 0, line: 10, poem: 96 }, { count: 37, line: 10, poem: 96 },
    { count: 12, line: 3, poem: 96 }, { count: 12, line: 25, poem: 96 },
    { count: 12, line: 10, poem: 23 }, { count: 12, line: 10, poem: 241 },
    { count: 1.5, line: 10, poem: 96 }, { count: 12, line: 10.5, poem: 96 }
  ];
  bad.forEach((options, i) => {
    let threw = false;
    try { engine.generate(options); } catch (error) { threw = true; }
    check(threw, 'invalid input rejected #' + i);
  });

  // Broad parameter grid: every count × line length × poem length (one derived seed each).
  const counts = [1, 2, 3, 7, 12, 18, 24, 30, 36];
  const lines = [4, 8, 10, 14, 20, 24];
  const poems = [24, 40, 56, 96, 110, 180, 240];
  let batches = 0;
  const started = performance.now();
  for (const count of counts) {
    for (const line of lines) {
      for (const poem of poems) {
        const seed = ((count * 1000003) ^ (line * 10007) ^ (poem * 131) ^ 0xA5A5A5) >>> 0;
        const batch = engine.generate({ count, line, poem, seed });
        checkBatch(batch, 'grid ' + count + '/' + line + '/' + poem);
        batches++;
      }
    }
  }
  const elapsed = performance.now() - started;
  console.log('Grid: ' + batches + ' batches in ' + elapsed.toFixed(0) + ' ms');
  console.log('Max batch peak (36 × 240 chars, 4 chars/line):');
  const t0 = performance.now();
  const maxBatch = engine.generate({ count: 36, line: 4, poem: 240, seed: 1234 });
  const maxMs = performance.now() - t0;
  checkBatch(maxBatch, 'max batch');
  equal(maxBatch.totalCharacters, 8640, 'max batch Han total');
  equal(maxBatch.totalLines, 2160, 'max batch line total');
  console.log('  ' + maxBatch.totalLines + ' lines, ' + maxBatch.totalCharacters + ' Han, ' + maxMs.toFixed(1) + ' ms');
  console.log('==== WEB ENGINE TEST: ' + checks + ' checks passed; ' + batches + ' grid batches + 9 golden vectors ====');
}

try { main(); } catch (error) { console.error('FAIL: ' + (error && error.stack || error)); process.exit(1); }
