/*
 * 浮辞 · 网页轻量版 —— 离线造诗引擎
 *
 * 这是桌面版 FuCi.Core 的 JavaScript 移植：
 *   DeterministicRandom / BatchPlanner / LineWorkshop / TitleWorkshop / PoemComposer
 * 使用相同的内置词库、模板、种子算法与排版约束，因此同一颗种子在桌面版与网页版会得到同一首诗。
 * 不依赖 DOM、网络、第三方库或构建工具；在浏览器里挂在 window.FuCiEngine，在 Node 里可 require。
 */
(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory();
  } else {
    root.FuCiEngine = factory();
  }
})(typeof globalThis !== 'undefined' ? globalThis : this, function () {
  'use strict';

  var STYLE_KEYS = ['lyric', 'treatise', 'bureaucratic', 'absurd'];
  var STYLE_NAMES = ['抒情', '玄思', '公文', '荒诞'];
  var MIN_LINE_LENGTH = 3;
  var MAX_LINE_LENGTH = 32;
  var RECENT_WORD_WINDOW = 5;
  var MASK64 = (1n << 64n) - 1n;

  var AUXILIARIES = [
    '正在', '已经', '还在', '还没有', '还没', '没有', '忘了', '学会了', '不能', '也会', '决定',
    '已', '还要', '仍在', '打算去', '负责'
  ];

  /** 字数口径与桌面版一致：只数汉字，标点、空白、标题、序号都不算。 */
  function countHan(text) {
    if (!text) return 0;
    var count = 0;
    for (var i = 0; i < text.length; i++) {
      var code = text.charCodeAt(i);
      if ((code >= 0x4E00 && code <= 0x9FFF) || (code >= 0x3400 && code <= 0x4DBF)) count++;
    }
    return count;
  }

  /** SplitMix64，带无偏拒绝采样。与桌面版 DeterministicRandom 逐位一致。 */
  function DeterministicRandom(seed) {
    var state = (BigInt(seed >>> 0) * 0x9E3779B97F4A7C15n) & MASK64;
    this._state = state ^ 0xD1B54A32D192ED03n;
  }

  DeterministicRandom.prototype.nextUInt32 = function () {
    this._state = (this._state + 0x9E3779B97F4A7C15n) & MASK64;
    var z = this._state;
    z = ((z ^ (z >> 30n)) * 0xBF58476D1CE4E5B9n) & MASK64;
    z = ((z ^ (z >> 27n)) * 0x94D049BB133111EBn) & MASK64;
    z = z ^ (z >> 31n);
    return Number(z >> 32n) >>> 0;
  };

  DeterministicRandom.prototype.nextInt = function (maxExclusive) {
    if (maxExclusive <= 0) throw new RangeError('maxExclusive must be positive');
    var limit = 0xFFFFFFFF - (0xFFFFFFFF % maxExclusive);
    var sample;
    do {
      sample = this.nextUInt32();
    } while (sample >= limit);
    return sample % maxExclusive;
  };

  DeterministicRandom.prototype.nextRange = function (minInclusive, maxInclusive) {
    if (maxInclusive < minInclusive) throw new RangeError('invalid range');
    return minInclusive + this.nextInt(maxInclusive - minInclusive + 1);
  };

  DeterministicRandom.prototype.nextDouble = function () {
    return (this.nextUInt32() >>> 8) / 16777216.0;
  };

  DeterministicRandom.prototype.pick = function (items) {
    if (!items || items.length === 0) throw new Error('cannot pick from an empty list');
    return items[this.nextInt(items.length)];
  };

  DeterministicRandom.prototype.shuffle = function (items) {
    for (var i = items.length - 1; i > 0; i--) {
      var j = this.nextInt(i + 1);
      var temp = items[i];
      items[i] = items[j];
      items[j] = temp;
    }
    return items;
  };

  function randomSeed() {
    if (typeof crypto !== 'undefined' && crypto && typeof crypto.getRandomValues === 'function') {
      var buffer = new Uint32Array(1);
      crypto.getRandomValues(buffer);
      return buffer[0] >>> 0;
    }
    return Math.floor(Math.random() * 0x100000000) >>> 0;
  }

  function parsePattern(pattern) {
    var parts = [];
    var literal = '';
    var known = 'NAOMVPQD';

    function flushLiteral() {
      if (literal.length > 0) {
        parts.push({ slot: false, text: literal });
        literal = '';
      }
    }

    for (var i = 0; i < pattern.length; i++) {
      var ch = pattern[i];
      if (ch === '{') {
        flushLiteral();
        var close = pattern.indexOf('}', i + 1);
        if (close < 0 || close !== i + 2 || known.indexOf(pattern[i + 1]) < 0) {
          throw new Error('模板占位符无效：' + pattern);
        }
        parts.push({ slot: true, kind: pattern[i + 1] });
        i = close;
      } else if (ch === '}') {
        throw new Error('模板花括号不成对：' + pattern);
      } else {
        literal += ch;
      }
    }
    flushLiteral();
    return parts;
  }

  function makeLineTemplate(pattern) {
    var parts = parsePattern(pattern);
    var kinds = [];
    var fixedHan = 0;
    for (var i = 0; i < parts.length; i++) {
      if (parts[i].slot) kinds.push(parts[i].kind);
      else fixedHan += countHan(parts[i].text);
    }
    return { pattern: pattern, parts: parts, kinds: kinds, fixedHan: fixedHan };
  }

  function prepareModel(data) {
    if (!data || !data.words) throw new Error('缺少词库数据');
    var kinds = ['N', 'A', 'O', 'M', 'V', 'P', 'Q', 'D'];
    var pools = {};
    var lengths = {};

    for (var k = 0; k < kinds.length; k++) {
      var kind = kinds[k];
      var source = data.words[kind] || [];
      var grouped = {};
      var lengthSet = {};
      for (var i = 0; i < source.length; i++) {
        var len = countHan(source[i]);
        if (len <= 0) continue;
        if (!grouped[len]) grouped[len] = [];
        grouped[len].push(source[i]);
        lengthSet[len] = true;
      }
      pools[kind] = grouped;
      lengths[kind] = Object.keys(lengthSet).map(Number).sort(function (a, b) { return a - b; });
    }

    var shared = data.shared.map(makeLineTemplate);
    var own = STYLE_KEYS.map(function (key) { return data.own[key].map(makeLineTemplate); });
    var titles = STYLE_KEYS.map(function (key) { return data.titles[key].map(parsePattern); });

    return { words: data.words, pools: pools, lengths: lengths, shared: shared, own: own, titles: titles };
  }

  function create(data) {
    var model = prepareModel(data);

    // ---------- BatchPlanner ----------
    function chooseClosestLineTotal(totalCharacters, targetLineLength, minimumLines, maximumLines) {
      if (maximumLines < minimumLines) throw new Error('可行行数区间为空');
      var ideal = totalCharacters / targetLineLength;
      if (ideal <= minimumLines) return minimumLines;
      if (ideal >= maximumLines) return maximumLines;
      var from = Math.max(minimumLines, Math.floor(ideal) - 2);
      var to = Math.min(maximumLines, Math.ceil(ideal) + 2);
      var best = -1;
      var bestError = Infinity;
      var bestDistance = Infinity;
      for (var lines = from; lines <= to; lines++) {
        var actual = totalCharacters / lines;
        var error = Math.abs(actual - targetLineLength);
        var distance = Math.abs(lines - ideal);
        if (error < bestError - 1e-12 || (Math.abs(error - bestError) <= 1e-12 && distance < bestDistance)) {
          best = lines;
          bestError = error;
          bestDistance = distance;
        }
      }
      if (best < 0) throw new Error('未能在可行行数区间内找到解');
      return best;
    }

    function allocateLineCounts(totalLines, count, rng) {
      if (count <= 0) throw new RangeError('count must be positive');
      if (totalLines < count) throw new Error('总行数少于诗的本数');
      var counts = new Array(count);
      var base = Math.floor(totalLines / count);
      var remainder = totalLines % count;
      for (var i = 0; i < count; i++) counts[i] = base + (i < remainder ? 1 : 0);
      rng.shuffle(counts);
      return counts;
    }

    function allocateCharacterCounts(totalCharacters, lineCounts, targetPoemLength, rng) {
      var count = lineCounts.length;
      var totalLines = 0;
      for (var i = 0; i < count; i++) totalLines += lineCounts[i];

      var minimums = new Array(count);
      var caps = new Array(count);
      var exact = new Array(count);
      var characters = new Array(count);
      var sum = 0;
      for (i = 0; i < count; i++) {
        minimums[i] = lineCounts[i] * MIN_LINE_LENGTH;
        caps[i] = lineCounts[i] * MAX_LINE_LENGTH;
        exact[i] = totalCharacters * lineCounts[i] / totalLines;
        var initial = Math.floor(exact[i] + 1e-12);
        if (initial < minimums[i]) initial = minimums[i];
        if (initial > caps[i]) initial = caps[i];
        characters[i] = initial;
        sum += initial;
      }

      var guard = 0;
      while (sum < totalCharacters) {
        var pick = -1;
        var bestScore = -Infinity;
        for (i = 0; i < count; i++) {
          if (characters[i] >= caps[i]) continue;
          var score = exact[i] - characters[i];
          if (score > bestScore + 1e-12) {
            bestScore = score;
            pick = i;
          }
        }
        if (pick < 0) throw new Error('无法分配目标字数');
        characters[pick]++;
        sum++;
        if (++guard > totalCharacters + count + 8) throw new Error('字数分配未收敛');
      }

      while (sum > totalCharacters) {
        pick = -1;
        var worstScore = Infinity;
        for (i = 0; i < count; i++) {
          if (characters[i] <= minimums[i]) continue;
          score = exact[i] - characters[i];
          if (score < worstScore - 1e-12) {
            worstScore = score;
            pick = i;
          }
        }
        if (pick < 0) throw new Error('无法回收多余字数');
        characters[pick]--;
        sum--;
        if (++guard > totalCharacters + count + 16) throw new Error('字数回收未收敛');
      }

      if (count >= 2) {
        var band = Math.min(24, Math.max(3, Math.round(targetPoemLength * 0.16)));
        var lowers = new Array(count);
        var uppers = new Array(count);
        for (i = 0; i < count; i++) {
          lowers[i] = Math.max(minimums[i], Math.floor(exact[i] - band));
          uppers[i] = Math.min(caps[i], Math.ceil(exact[i] + band));
          if (lowers[i] > characters[i]) lowers[i] = characters[i];
          if (uppers[i] < characters[i]) uppers[i] = characters[i];
        }

        var maxStep = Math.max(1, Math.min(6, Math.floor(band / 3)));
        var operations = Math.min(240, count * 3);
        for (var op = 0; op < operations; op++) {
          var donor = rng.nextInt(count);
          var receiver = rng.nextInt(count - 1);
          if (receiver >= donor) receiver++;
          if (rng.nextInt(2) === 0) {
            var temporary = donor;
            donor = receiver;
            receiver = temporary;
          }
          var available = characters[donor] - lowers[donor];
          var room = uppers[receiver] - characters[receiver];
          var step = rng.nextRange(1, maxStep);
          if (step > available) step = available;
          if (step > room) step = room;
          if (step <= 0) continue;
          characters[donor] -= step;
          characters[receiver] += step;
        }
      }
      return characters;
    }

    function createPlan(count, targetLineLength, targetPoemLength, rng) {
      var totalCharacters = count * targetPoemLength;
      var totalLines = chooseClosestLineTotal(
        totalCharacters, targetLineLength, count, Math.floor(totalCharacters / MIN_LINE_LENGTH));
      var lineCounts = allocateLineCounts(totalLines, count, rng);
      var characterCounts = allocateCharacterCounts(totalCharacters, lineCounts, targetPoemLength, rng);
      return {
        characterCounts: characterCounts,
        lineCounts: lineCounts,
        totalCharacters: totalCharacters,
        totalLines: totalLines
      };
    }

    function distributeLineLengths(characters, lineCount, rng) {
      if (lineCount <= 0) throw new RangeError('lineCount must be positive');
      if (characters < lineCount * MIN_LINE_LENGTH || characters > lineCount * MAX_LINE_LENGTH) {
        throw new Error('字数与行数不匹配，无法排版');
      }
      var base = Math.floor(characters / lineCount);
      var remainder = characters % lineCount;
      var lengths = new Array(lineCount);
      for (var i = 0; i < lineCount; i++) lengths[i] = base + (i < remainder ? 1 : 0);
      rng.shuffle(lengths);

      if (lineCount >= 2) {
        var operations = Math.min(160, Math.max(8, lineCount * 3));
        for (var op = 0; op < operations; op++) {
          var donor = rng.nextInt(lineCount);
          var receiver = rng.nextInt(lineCount - 1);
          if (receiver >= donor) receiver++;
          if (rng.nextInt(2) === 0) {
            var temporary = donor;
            donor = receiver;
            receiver = temporary;
          }
          var available = lengths[donor] - MIN_LINE_LENGTH;
          var room = MAX_LINE_LENGTH - lengths[receiver];
          var step = rng.nextRange(1, 4);
          if (step > available) step = available;
          if (step > room) step = room;
          if (step <= 0) continue;
          lengths[donor] -= step;
          lengths[receiver] += step;
        }
      }
      return lengths;
    }

    // ---------- LineWorkshop ----------
    function buildFeasibility(slotKinds, remainder) {
      var can = new Array(slotKinds.length + 1);
      for (var i = 0; i <= slotKinds.length; i++) can[i] = new Uint8Array(remainder + 1);
      can[slotKinds.length][0] = 1;
      for (var slot = slotKinds.length - 1; slot >= 0; slot--) {
        var availableLengths = model.lengths[slotKinds[slot]];
        for (var left = 0; left <= remainder; left++) {
          for (var k = 0; k < availableLengths.length; k++) {
            var len = availableLengths[k];
            if (len <= left && can[slot + 1][left - len]) {
              can[slot][left] = 1;
              break;
            }
          }
        }
      }
      return can;
    }

    function canFill(template, targetLength) {
      var remainder = targetLength - template.fixedHan;
      if (remainder < 0) return false;
      return !!buildFeasibility(template.kinds, remainder)[0][remainder];
    }

    function collectCandidates(kind, left, slotIndex, can, usedInLine, allowLineReuse) {
      var result = [];
      var availableLengths = model.lengths[kind];
      for (var i = 0; i < availableLengths.length; i++) {
        var len = availableLengths[i];
        if (len > left) continue;
        if (!can[slotIndex + 1][left - len]) continue;
        var bucket = model.pools[kind][len];
        if (!bucket) continue;
        for (var j = 0; j < bucket.length; j++) {
          var word = bucket[j];
          if (!allowLineReuse && usedInLine.indexOf(word) >= 0) continue;
          result.push(word);
        }
      }
      return result;
    }

    function preferNaturalAspect(template, partIndex, kind, candidates) {
      if (kind !== 'V' || candidates.length === 0) return candidates;
      var previousLiteral = partIndex > 0 && !template.parts[partIndex - 1].slot
        ? template.parts[partIndex - 1].text : '';
      var nextLiteral = partIndex + 1 < template.parts.length && !template.parts[partIndex + 1].slot
        ? template.parts[partIndex + 1].text : '';
      var auxiliaryBefore = false;
      for (var i = 0; i < AUXILIARIES.length; i++) {
        if (previousLiteral.endsWith(AUXILIARIES[i])) {
          auxiliaryBefore = true;
          break;
        }
      }
      var particleAfter = nextLiteral.length > 0 && '了着过成掉'.indexOf(nextLiteral[0]) >= 0;
      if (!auxiliaryBefore && !particleAfter) return candidates;
      var filtered = [];
      for (i = 0; i < candidates.length; i++) {
        var word = candidates[i];
        if (!word.endsWith('了') && !word.endsWith('着') && !word.endsWith('过')) filtered.push(word);
      }
      return filtered.length > 0 ? filtered : candidates;
    }

    function selectTemplate(ctx, targetLength) {
      var own = model.own[ctx.mode];
      var shared = model.shared;
      for (var pass = 0; pass < 2; pass++) {
        var skipRecent = pass === 0;
        var ownFeasible = [];
        var sharedFeasible = [];
        for (var i = 0; i < own.length; i++) {
          if ((!skipRecent || !ctx.isRecentTemplate(own[i].pattern)) && canFill(own[i], targetLength)) {
            ownFeasible.push(own[i]);
          }
        }
        for (i = 0; i < shared.length; i++) {
          if ((!skipRecent || !ctx.isRecentTemplate(shared[i].pattern)) && canFill(shared[i], targetLength)) {
            sharedFeasible.push(shared[i]);
          }
        }
        var preferOwn = ctx.rng.nextDouble() < 0.72;
        if (preferOwn) {
          if (ownFeasible.length > 0) return ctx.rng.pick(ownFeasible);
          if (sharedFeasible.length > 0) return ctx.rng.pick(sharedFeasible);
        } else {
          if (sharedFeasible.length > 0) return ctx.rng.pick(sharedFeasible);
          if (ownFeasible.length > 0) return ctx.rng.pick(ownFeasible);
        }
      }
      return null;
    }

    function tryFillLine(template, ctx, targetLength) {
      var remainder = targetLength - template.fixedHan;
      if (remainder < 0) return null;
      var can = buildFeasibility(template.kinds, remainder);
      if (!can[0][remainder]) return null;

      var builder = '';
      var usedInLine = [];
      var slotIndex = 0;
      var left = remainder;

      for (var partIndex = 0; partIndex < template.parts.length; partIndex++) {
        var part = template.parts[partIndex];
        if (!part.slot) {
          builder += part.text;
          continue;
        }
        var kind = part.kind;
        var candidates = collectCandidates(kind, left, slotIndex, can, usedInLine, false);
        candidates = preferNaturalAspect(template, partIndex, kind, candidates);
        if (candidates.length === 0) {
          candidates = collectCandidates(kind, left, slotIndex, can, usedInLine, true);
          candidates = preferNaturalAspect(template, partIndex, kind, candidates);
          if (candidates.length === 0) return null;
        }

        var preferred = [];
        for (var i = 0; i < candidates.length; i++) {
          var word = candidates[i];
          var usedRecently = ctx.lastUsed.has(word) && ctx.lineIndex - ctx.lastUsed.get(word) <= RECENT_WORD_WINDOW;
          var isActiveMotif = word === ctx.motif && ctx.motifUses < 2;
          if (!usedRecently || isActiveMotif) preferred.push(word);
        }
        if (preferred.length === 0) preferred = candidates;

        var chosen = null;
        if (kind === ctx.motifKind && candidates.indexOf(ctx.motif) >= 0
          && usedInLine.indexOf(ctx.motif) < 0 && ctx.motifUses < 2) {
          var motifChance = ctx.motifUses === 0 ? 0.86 : 0.22;
          if (ctx.rng.nextDouble() < motifChance) chosen = ctx.motif;
        }
        if (chosen === null) chosen = preferred[ctx.rng.nextInt(preferred.length)];

        usedInLine.push(chosen);
        builder += chosen;
        left -= countHan(chosen);
        slotIndex++;
      }

      if (left !== 0) return null;
      for (i = 0; i < usedInLine.length; i++) {
        var usedWord = usedInLine[i];
        ctx.lastUsed.set(usedWord, ctx.lineIndex);
        if (usedWord === ctx.motif) ctx.motifUses++;
      }
      return builder;
    }

    function composeLine(ctx, targetLength) {
      for (var retry = 0; retry < 16; retry++) {
        var template = selectTemplate(ctx, targetLength);
        if (!template) break;
        var text = tryFillLine(template, ctx, targetLength);
        if (text !== null) {
          ctx.rememberTemplate(template.pattern);
          return text;
        }
      }
      throw new Error('没有找到能写满 ' + targetLength + ' 字的诗行模板');
    }

    function pickPunctuation(mode, isFinal, rng) {
      var marks;
      var weights;
      if (mode === 0) {
        if (isFinal) {
          marks = ['。', '……', '？', '！', '——']; weights = [60, 17, 10, 5, 8];
        } else {
          marks = ['，', '。', '……', '？', '；', '——']; weights = [68, 13, 8, 5, 2, 4];
        }
      } else if (mode === 1) {
        if (isFinal) {
          marks = ['。', '？', '……', '！']; weights = [82, 10, 6, 2];
        } else {
          marks = ['，', '。', '；', '？', '……']; weights = [54, 30, 8, 4, 4];
        }
      } else if (mode === 2) {
        if (isFinal) {
          marks = ['。', '？', '……']; weights = [92, 5, 3];
        } else {
          marks = ['，', '。', '；', '？']; weights = [50, 38, 10, 2];
        }
      } else {
        if (isFinal) {
          marks = ['。', '？', '！', '……', '——']; weights = [50, 24, 8, 12, 6];
        } else {
          marks = ['，', '。', '？', '！', '……', '——']; weights = [56, 24, 9, 4, 5, 2];
        }
      }
      var total = 0;
      for (var i = 0; i < weights.length; i++) total += weights[i];
      var pick = rng.nextInt(total);
      for (i = 0; i < marks.length; i++) {
        pick -= weights[i];
        if (pick < 0) return marks[i];
      }
      return marks[0];
    }

    // ---------- TitleWorkshop ----------
    function fillTitle(template, ctx) {
      var builder = '';
      var used = [];
      for (var partIndex = 0; partIndex < template.length; partIndex++) {
        var part = template[partIndex];
        if (!part.slot) {
          builder += part.text;
          continue;
        }
        var kind = part.kind;
        var chosen = null;
        if (kind === ctx.motifKind && used.indexOf(ctx.motif) < 0 && ctx.rng.nextDouble() < 0.82) {
          chosen = ctx.motif;
        }
        if (chosen === null) {
          var pool = model.words[kind];
          for (var tries = 0; tries < 24; tries++) {
            var candidate = pool[ctx.rng.nextInt(pool.length)];
            if (used.indexOf(candidate) < 0 && !(candidate === ctx.motif && used.indexOf(ctx.motif) >= 0)) {
              chosen = candidate;
              break;
            }
          }
          if (chosen === null) chosen = pool[ctx.rng.nextInt(pool.length)];
        }
        builder += chosen;
        if (used.indexOf(chosen) < 0) used.push(chosen);
      }
      return builder;
    }

    function toChineseNumber(value) {
      var digits = '零一二三四五六七八九';
      if (value <= 0) return '零';
      if (value < 10) return digits[value];
      if (value < 20) return '十' + (value % 10 === 0 ? '' : digits[value % 10]);
      if (value < 100) return digits[Math.floor(value / 10)] + '十' + (value % 10 === 0 ? '' : digits[value % 10]);
      if (value < 1000) {
        var hundreds = Math.floor(value / 100);
        var rest = value % 100;
        var tail;
        if (rest === 0) tail = '';
        else if (rest < 10) tail = '零' + digits[rest];
        else if (rest < 20) tail = '一' + toChineseNumber(rest);
        else tail = toChineseNumber(rest);
        return digits[hundreds] + '百' + tail;
      }
      return String(value);
    }

    function composeTitle(ctx, existingTitles) {
      var templates = model.titles[ctx.mode];
      for (var attempt = 0; attempt < 120; attempt++) {
        var template = templates[ctx.rng.nextInt(templates.length)];
        var title = fillTitle(template, ctx);
        var length = countHan(title);
        if (length < 4 || length > 28) continue;
        if (!existingTitles.has(title)) return title;
      }
      var baseTitle = fillTitle(templates[ctx.rng.nextInt(templates.length)], ctx);
      for (var suffix = 1; suffix <= 2000; suffix++) {
        var candidate = baseTitle + '（其' + toChineseNumber(suffix) + '）';
        if (!existingTitles.has(candidate)) return candidate;
      }
      throw new Error('无法生成不重复的标题');
    }

    // ---------- PoemComposer ----------
    function nextMode(bag, rng) {
      if (bag.length === 0) {
        for (var i = 0; i < STYLE_KEYS.length; i++) bag.push(i);
        rng.shuffle(bag);
      }
      return bag.pop();
    }

    function pickMotif(mode, rng) {
      var roll = rng.nextDouble();
      var kind;
      if (mode === 0) kind = 'N';
      else if (mode === 1) kind = roll < 0.62 ? 'A' : 'N';
      else if (mode === 2) kind = roll < 0.66 ? 'O' : 'N';
      else if (roll < 0.45) kind = 'N';
      else if (roll < 0.72) kind = 'O';
      else kind = 'P';
      var pool = model.words[kind];
      return { kind: kind, word: pool[rng.nextInt(pool.length)] };
    }

    function planStanzas(lineCount, rng) {
      var ends = new Array(lineCount);
      for (var i = 0; i < lineCount; i++) ends[i] = false;
      var remaining = lineCount;
      var cursor = 0;
      while (remaining > 0) {
        var size;
        if (remaining <= 6) size = remaining;
        else size = rng.nextRange(3, Math.min(6, remaining - 3));
        cursor += size;
        ends[cursor - 1] = true;
        remaining -= size;
      }
      return ends;
    }

    function makeContext(rng, mode, motifKind, motif) {
      return {
        rng: rng,
        mode: mode,
        motifKind: motifKind,
        motif: motif,
        motifUses: 0,
        lineIndex: 0,
        lastUsed: new Map(),
        recentTemplates: [],
        isRecentTemplate: function (pattern) { return this.recentTemplates.indexOf(pattern) >= 0; },
        rememberTemplate: function (pattern) {
          this.recentTemplates.push(pattern);
          if (this.recentTemplates.length > 4) this.recentTemplates.shift();
        }
      };
    }

    function generate(options) {
      options = options || {};
      var count = options.count === undefined ? 12 : Number(options.count);
      var lineLength = options.line === undefined ? 10 : Number(options.line);
      var poemLength = options.poem === undefined ? 96 : Number(options.poem);

      if (!Number.isInteger(count) || !Number.isInteger(lineLength) || !Number.isInteger(poemLength)) {
        throw new RangeError('生成数量、平均单句长度、平均每首字数都必须是整数');
      }
      if (count < 1 || count > 36) throw new RangeError('网页轻量版生成数量范围是 1–36 首');
      if (lineLength < 4 || lineLength > 24) throw new RangeError('平均单句长度范围是 4–24 字');
      if (poemLength < 24 || poemLength > 240) throw new RangeError('平均每首诗字数范围是 24–240 字');

      var seed = options.seed === undefined || options.seed === null ? randomSeed() : (Number(options.seed) >>> 0);
      var rng = new DeterministicRandom(seed);
      var plan = createPlan(count, lineLength, poemLength, rng);
      var poems = [];
      var existingTitles = new Set();
      var modeBag = [];

      for (var poemIndex = 0; poemIndex < count; poemIndex++) {
        var mode = nextMode(modeBag, rng);
        var motif = pickMotif(mode, rng);
        var ctx = makeContext(rng, mode, motif.kind, motif.word);
        var title = composeTitle(ctx, existingTitles);
        existingTitles.add(title);

        var lineLengths = distributeLineLengths(plan.characterCounts[poemIndex], plan.lineCounts[poemIndex], rng);
        var stanzaEnds = planStanzas(lineLengths.length, rng);
        var lines = [];
        for (var lineIndex = 0; lineIndex < lineLengths.length; lineIndex++) {
          var body = composeLine(ctx, lineLengths[lineIndex]);
          var actualCharacters = countHan(body);
          if (actualCharacters !== lineLengths[lineIndex]) {
            throw new Error('诗行字数偏离计划：期望 ' + lineLengths[lineIndex] + '，实际 ' + actualCharacters);
          }
          var punctuation = pickPunctuation(mode, lineIndex === lineLengths.length - 1, rng);
          lines.push({ text: body + punctuation, endsStanza: stanzaEnds[lineIndex] });
          ctx.lineIndex++;
        }

        var characterCount = 0;
        var lineCount = lines.length;
        for (var i = 0; i < lines.length; i++) {
          characterCount += countHan(lines[i].text);
        }
        if (characterCount !== plan.characterCounts[poemIndex]) throw new Error('诗稿字数偏离批次计划');
        poems.push({
          title: title,
          styleKey: STYLE_KEYS[mode],
          styleName: STYLE_NAMES[mode],
          lines: lines,
          characterCount: characterCount,
          lineCount: lineCount
        });
      }

      var totalCharacters = 0;
      var totalLines = 0;
      for (var p = 0; p < poems.length; p++) {
        totalCharacters += poems[p].characterCount;
        totalLines += poems[p].lineCount;
      }
      return {
        seed: seed,
        count: count,
        lineLength: lineLength,
        poemLength: poemLength,
        poems: poems,
        totalCharacters: totalCharacters,
        totalLines: totalLines,
        averageLineLength: totalCharacters / totalLines,
        averagePoemLength: totalCharacters / count
      };
    }

    function formatPlainText(batch) {
      if (!batch || !batch.poems) throw new TypeError('batch is required');
      var builder = '';
      for (var poemIndex = 0; poemIndex < batch.poems.length; poemIndex++) {
        if (poemIndex > 0) builder += '\r\n\r\n';
        var poem = batch.poems[poemIndex];
        builder += String(poemIndex + 1).padStart(2, '0') + ' / ' + poem.styleName + '\r\n';
        builder += '《' + poem.title + '》\r\n\r\n';
        for (var lineIndex = 0; lineIndex < poem.lines.length; lineIndex++) {
          var line = poem.lines[lineIndex];
          builder += line.text + '\r\n';
          if (line.endsStanza && lineIndex < poem.lines.length - 1) builder += '\r\n';
        }
      }
      return builder;
    }

    return {
      generate: generate,
      formatPlainText: formatPlainText,
      countHan: countHan,
      limits: { count: [1, 36], line: [4, 24], poem: [24, 240] },
      styles: STYLE_NAMES.slice()
    };
  }

  return { create: create };
});
