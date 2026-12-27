(function () {
  'use strict';

  var PRESETS = [
    { key: 'tipsy', count: 6, line: 8, poem: 56 },
    { key: 'addictive', count: 18, line: 11, poem: 110 },
    { key: 'wild', count: 30, line: 14, poem: 180 }
  ];

  function init() {
    if (!window.FuCiEngine || !window.FUCI_DATA) {
      document.body.innerHTML = '<p style="padding:24px;font-family:sans-serif">页面数据没有加载完整，请重新下载这份 HTML 文件。</p>';
      return;
    }

    var engine = window.FuCiEngine.create(window.FUCI_DATA);
    var $ = function (id) { return document.getElementById(id); };
    var els = {
      count: $('count'),
      line: $('line'),
      poem: $('poem'),
      countOut: $('countOut'),
      lineOut: $('lineOut'),
      poemOut: $('poemOut'),
      generateBtn: $('generateBtn'),
      presets: Array.prototype.slice.call(document.querySelectorAll('.chip[data-preset]')),
      copyBtn: $('copyBtn'),
      downloadBtn: $('downloadBtn'),
      copyLabel: $('copyLabel'),
      paperScroll: $('paperScroll'),
      emptyState: $('emptyState'),
      poems: $('poems'),
      batchBadge: $('batchBadge'),
      statLeft: $('statLeft'),
      statRight: $('statRight'),
      toast: $('toast'),
      liveRegion: $('liveRegion')
    };

    var state = {
      batch: null,
      elapsedMs: 0,
      copyTimer: null,
      toastTimer: null
    };

    function pad2(value) { return value < 10 ? '0' + value : String(value); }

    function groupThousands(value) {
      return String(value).replace(/\B(?=(\d{3})+(?!\d))/g, ',');
    }

    function escapeHtml(value) {
      return String(value).replace(/[&<>"']/g, function (ch) {
        if (ch === '&') return '&amp;';
        if (ch === '<') return '&lt;';
        if (ch === '>') return '&gt;';
        if (ch === '"') return '&quot;';
        return '&#39;';
      });
    }

    function readParams() {
      return {
        count: Number(els.count.value),
        line: Number(els.line.value),
        poem: Number(els.poem.value)
      };
    }

    function updateSlider(input, output) {
      var min = Number(input.min);
      var max = Number(input.max);
      var value = Number(input.value);
      var percent = ((value - min) / (max - min)) * 100;
      input.style.setProperty('--p', percent.toFixed(2) + '%');
      output.textContent = String(value);
    }

    function syncPresetButtons(params) {
      for (var i = 0; i < els.presets.length; i++) {
        var button = els.presets[i];
        var preset = null;
        for (var j = 0; j < PRESETS.length; j++) {
          if (PRESETS[j].key === button.getAttribute('data-preset')) preset = PRESETS[j];
        }
        var active = !!preset && preset.count === params.count && preset.line === params.line && preset.poem === params.poem;
        button.setAttribute('aria-pressed', active ? 'true' : 'false');
      }
    }

    function syncControls() {
      updateSlider(els.count, els.countOut);
      updateSlider(els.line, els.lineOut);
      updateSlider(els.poem, els.poemOut);
      var params = readParams();
      syncPresetButtons(params);
      if (!state.batch) {
        els.statLeft.textContent = '配方：' + params.count + ' 首 · 平均 ' + params.line + ' 字/行 · ' + params.poem + ' 字/首';
      }
    }

    function applyPreset(preset) {
      els.count.value = String(preset.count);
      els.line.value = String(preset.line);
      els.poem.value = String(preset.poem);
      syncControls();
    }

    function clearCopyFlash() {
      if (state.copyTimer) {
        clearTimeout(state.copyTimer);
        state.copyTimer = null;
      }
      els.copyLabel.textContent = '复制全部';
      els.copyBtn.classList.remove('copied');
      els.copyBtn.setAttribute('aria-label', '复制全部诗稿');
    }

    function flashCopied(count) {
      if (state.copyTimer) clearTimeout(state.copyTimer);
      els.copyLabel.textContent = '已复制';
      els.copyBtn.classList.add('copied');
      els.copyBtn.setAttribute('aria-label', '已复制 ' + count + ' 首诗稿');
      state.copyTimer = setTimeout(clearCopyFlash, 1800);
    }

    function showToast(message, isError) {
      if (state.toastTimer) clearTimeout(state.toastTimer);
      els.toast.textContent = message;
      els.toast.classList.toggle('error', !!isError);
      els.toast.classList.add('show');
      state.toastTimer = setTimeout(function () { els.toast.classList.remove('show'); }, 3000);
    }

    function announce(message) {
      els.liveRegion.textContent = '';
      window.setTimeout(function () { els.liveRegion.textContent = message; }, 20);
    }

    function renderPoemMarkup(poem, index) {
      var stanzas = [];
      var currentStanza = [];
      for (var i = 0; i < poem.lines.length; i++) {
        var line = poem.lines[i];
        currentStanza.push('<span class="poem-line">' + escapeHtml(line.text) + '</span>');
        if (line.endsStanza || i === poem.lines.length - 1) {
          stanzas.push('<p class="stanza">' + currentStanza.join('') + '</p>');
          currentStanza = [];
        }
      }

      return '<article class="poem" style="--i:' + Math.min(index, 6) + '" aria-label="第 ' + (index + 1)
        + ' 首，' + poem.styleName + '：' + escapeHtml(poem.title) + '">'
        + '<div class="poem-meta"><span class="poem-no">' + pad2(index + 1) + '</span>'
        + '<span class="poem-slash" aria-hidden="true">/</span>'
        + '<span class="poem-tone">' + poem.styleName + '</span></div>'
        + '<h2 class="poem-title">《' + escapeHtml(poem.title) + '》</h2>'
        + stanzas.join('')
        + '</article>';
    }

    function renderBatch(batch) {
      var chunks = [];
      for (var i = 0; i < batch.poems.length; i++) {
        if (i > 0) {
          chunks.push('<div class="poem-divider" aria-hidden="true"><span>·</span><span>·</span><span>·</span></div>');
        }
        chunks.push(renderPoemMarkup(batch.poems[i], i));
      }

      els.poems.innerHTML = chunks.join('');
      els.poems.dataset.seed = String(batch.seed);
      els.emptyState.hidden = true;
      els.poems.hidden = false;
      els.batchBadge.textContent = '已得 ' + batch.count + ' 首';
      els.batchBadge.classList.add('has-poems');
      els.statLeft.textContent = '实测 ' + batch.averageLineLength.toFixed(1) + ' 字/行 · '
        + batch.averagePoemLength.toFixed(1) + ' 字/首 · 共 ' + groupThousands(batch.totalCharacters) + ' 字';
      var elapsed = state.elapsedMs;
      els.statRight.textContent = batch.count + ' 首 · 用时 ' + (Math.max(elapsed, 1) / 1000).toFixed(2) + ' 秒';
      els.copyBtn.disabled = false;
      els.downloadBtn.disabled = false;
      els.paperScroll.scrollTop = 0;
      document.documentElement.dataset.generated = String(batch.count);
      clearCopyFlash();
    }

    function generateBatch() {
      var params = readParams();
      var batch;
      var start = performance.now();
      try {
        batch = engine.generate({ count: params.count, line: params.line, poem: params.poem });
      } catch (error) {
        showToast(error && error.message ? error.message : '这一炉没有写成，请再试一次。', true);
        return;
      }
      state.elapsedMs = performance.now() - start;
      state.batch = batch;
      renderBatch(batch);
      announce('已生成 ' + batch.count + ' 首现代诗，共 ' + groupThousands(batch.totalCharacters) + ' 个汉字。');
    }

    function legacyCopy(text) {
      var textarea = document.createElement('textarea');
      textarea.value = text;
      textarea.setAttribute('readonly', '');
      textarea.style.cssText = 'position:fixed;left:-9999px;top:0;opacity:0;';
      document.body.appendChild(textarea);
      var previousFocus = document.activeElement;
      textarea.focus();
      textarea.select();
      textarea.setSelectionRange(0, textarea.value.length);
      var ok = false;
      try {
        ok = document.execCommand('copy');
      } catch (error) {
        ok = false;
      }
      textarea.remove();
      if (previousFocus && typeof previousFocus.focus === 'function') previousFocus.focus();
      return ok;
    }

    async function copyAll() {
      if (!state.batch) return;
      var text = engine.formatPlainText(state.batch);
      var ok = false;
      try {
        if (navigator.clipboard && typeof navigator.clipboard.writeText === 'function') {
          await navigator.clipboard.writeText(text);
          ok = true;
        }
      } catch (error) {
        ok = false;
      }
      if (!ok) ok = legacyCopy(text);

      if (ok) {
        flashCopied(state.batch.count);
        showToast('已复制 ' + state.batch.count + ' 首 · 含标题、序号与标点');
        announce('已复制全部 ' + state.batch.count + ' 首诗稿到剪贴板');
      } else {
        showToast('这个浏览器不允许写入剪贴板。请全选右侧诗稿后按 Ctrl+C 复制。', true);
      }
    }

    function exportFilename(now) {
      var date = now || new Date();
      return '浮辞诗稿_' + date.getFullYear() + pad2(date.getMonth() + 1) + pad2(date.getDate())
        + '_' + pad2(date.getHours()) + pad2(date.getMinutes()) + '.txt';
    }

    function downloadTXT() {
      if (!state.batch) return;
      var text = engine.formatPlainText(state.batch);
      var filename = exportFilename();
      var blob = new Blob(['\uFEFF', text], { type: 'text/plain;charset=utf-8' });
      var url = URL.createObjectURL(blob);
      var link = document.createElement('a');
      link.href = url;
      link.download = filename;
      link.style.display = 'none';
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.setTimeout(function () { URL.revokeObjectURL(url); }, 2000);
      showToast('已导出 TXT · ' + filename);
      announce('已将诗稿导出为 TXT 文件 ' + filename);
    }

    for (var i = 0; i < els.presets.length; i++) {
      (function (button) {
        button.addEventListener('click', function () {
          var key = button.getAttribute('data-preset');
          for (var j = 0; j < PRESETS.length; j++) {
            if (PRESETS[j].key === key) applyPreset(PRESETS[j]);
          }
        });
      })(els.presets[i]);
    }

    [els.count, els.line, els.poem].forEach(function (input) {
      input.addEventListener('input', syncControls);
    });

    els.generateBtn.addEventListener('click', generateBatch);
    els.copyBtn.addEventListener('click', copyAll);
    els.downloadBtn.addEventListener('click', downloadTXT);

    document.addEventListener('keydown', function (event) {
      if ((event.ctrlKey || event.metaKey) && event.key === 'Enter' && !event.altKey) {
        event.preventDefault();
        generateBatch();
      }
    });

    syncControls();
    document.documentElement.dataset.ready = 'true';

    // Small debugging/automation surface; the UI itself never depends on it.
    window.FuCiDemo = Object.freeze({
      getBatch: function () { return state.batch; },
      generate: function (options) { return engine.generate(options); },
      formatPlainText: engine.formatPlainText,
      exportFilename: exportFilename
    });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
