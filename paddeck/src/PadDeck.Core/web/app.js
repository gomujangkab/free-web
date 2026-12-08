/* PadDeck tablet client. Plain ES5 on purpose: it has to run on very old tablet browsers. */
(function () {
  'use strict';

  var TOKEN_KEY = 'paddeck.token';
  var POLL_MS = 1000;
  var DAYS = ['일', '월', '화', '수', '목', '금', '토'];

  var ICONS = {
    play: 'M3 4l9 8-9 8zM14 4h3v16h-3zM19 4h3v16h-3z',
    next: 'M4 4l10 8-10 8zM16 4h3v16h-3z',
    prev: 'M20 4L10 12l10 8zM5 4h3v16H5z',
    volUp: 'M3 9h4l6-5v16l-6-5H3zM16 8h2v8h-2zM20 5h2v14h-2z',
    volDown: 'M3 9h4l6-5v16l-6-5H3zM16 8h2v8h-2z',
    mute: 'M3 9h4l6-5v16l-6-5H3zM15.3 9.7l1.4-1.4L19 10.6l2.3-2.3 1.4 1.4-2.3 2.3 2.3 2.3-1.4 1.4-2.3-2.3-2.3 2.3-1.4-1.4 2.3-2.3z',
    mic: 'M12 2a3 3 0 0 1 3 3v7a3 3 0 0 1-6 0V5a3 3 0 0 1 3-3zM5 11h2a5 5 0 0 0 10 0h2a7 7 0 0 1-6 6.9V21h3v2H8v-2h3v-3.1A7 7 0 0 1 5 11z',
    lock: 'M7 10V7a5 5 0 0 1 10 0v3h1.5A1.5 1.5 0 0 1 20 11.500V20.5a1.5 1.5 0 0 1-1.5 1.5h-13A1.5 1.5 0 0 1 4 20.5v-9A1.5 1.5 0 0 1 5.5 10zm2 0h6V7a3 3 0 0 0-6 0z',
    app: 'M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z',
    folder: 'M3 5h7l2 2h9v12H3z',
    link: 'M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zm0 2c1.2 0 2.600 2.200 3 6H9c.4-3.800 1.800-6 3-6zM4.300 10a8 8 0 0 1 4-5.200C7.600 6.200 7.200 8 7 10zm0 4H7c.2 2 .6 3.800 1.300 5.200a8 8 0 0 1-4-5.200zM9 14h6c-.4 3.800-1.800 6-3 6s-2.600-2.200-3-6zm8 0h2.700a8 8 0 0 1-4 5.200c.7-1.400 1.100-3.200 1.300-5.200zm0-4c-.2-2-.6-3.800-1.300-5.200a8 8 0 0 1 4 5.200z',
    gear: 'M10.500 2h3l.5 2.600 1.700.7 2.200-1.500 2.100 2.100-1.500 2.200.7 1.700 2.600.5v3l-2.600.5-.7 1.700 1.500 2.200-2.100 2.100-2.200-1.500-1.700.7-.5 2.600h-3l-.5-2.600-1.700-.7-2.200 1.500-2.100-2.100 1.500-2.200-.7-1.700L2 13.500v-3l2.600-.5.7-1.700-1.500-2.200 2.100-2.100 2.200 1.500 1.700-.7zM12 8.500a3.500 3.500 0 1 0 0 7 3.500 3.500 0 0 0 0-7z'
  };

  var root = document.getElementById('root');
  var banner = document.getElementById('banner');

  var token = null;
  try { token = window.localStorage.getItem(TOKEN_KEY); } catch (e) { /* private mode */ }

  var layout = null;      // last /api/layout answer
  var state = null;       // last /api/state answer
  var pageIndex = 0;
  var clockOffset = 0;    // PC wall-clock minus this tablet's clock
  var fails = 0;
  var pollTimer = null;
  var live = null;        // elements of the current page that follow state

  // ---------- helpers ----------

  function el(tag, cls, text) {
    var e = document.createElement(tag);
    if (cls) e.className = cls;
    if (text !== undefined && text !== null) e.appendChild(document.createTextNode(text));
    return e;
  }

  function toggle(e, cls, on) {
    if (on) e.classList.add(cls); else e.classList.remove(cls);
  }

  function api(method, path, body, cb) {
    var x = new XMLHttpRequest();
    x.open(method, path, true);
    x.timeout = 5000;
    if (token) x.setRequestHeader('X-Pad-Token', token);
    if (body) x.setRequestHeader('Content-Type', 'application/json');
    x.onreadystatechange = function () {
      if (x.readyState !== 4) return;
      var data = null;
      try { data = JSON.parse(x.responseText); } catch (e) { /* no body */ }
      cb(x.status, data);
    };
    x.send(body ? JSON.stringify(body) : null);
  }

  // Fires on finger-up without the old-Safari 300 ms click delay; also works with a mouse.
  function onTap(e, fn) {
    var sx = 0, sy = 0, moved = false, touched = false;
    e.addEventListener('touchstart', function (ev) {
      var t = ev.touches[0];
      sx = t.clientX; sy = t.clientY; moved = false; touched = true;
      e.classList.add('pressed');
    }, false);
    e.addEventListener('touchmove', function (ev) {
      var t = ev.touches[0];
      if (Math.abs(t.clientX - sx) > 12 || Math.abs(t.clientY - sy) > 12) {
        moved = true;
        e.classList.remove('pressed');
      }
    }, false);
    e.addEventListener('touchend', function (ev) {
      e.classList.remove('pressed');
      setTimeout(function () { touched = false; }, 500);
      if (!moved) { ev.preventDefault(); fn(); }
    }, false);
    e.addEventListener('touchcancel', function () {
      e.classList.remove('pressed');
      touched = false;
    }, false);
    e.addEventListener('click', function () {
      if (!touched) fn();
    }, false);
  }

  function iconNode(name, size) {
    if (name && ICONS[name]) {
      var ns = 'http://www.w3.org/2000/svg';
      var svg = document.createElementNS(ns, 'svg');
      svg.setAttribute('viewBox', '0 0 24 24');
      svg.setAttribute('width', size);
      svg.setAttribute('height', size);
      var p = document.createElementNS(ns, 'path');
      p.setAttribute('d', ICONS[name]);
      svg.appendChild(p);
      return svg;
    }
    if (name) { // any short text or emoji
      var g = el('span', 'glyph', name);
      g.style.fontSize = Math.round(size * 0.9) + 'px';
      return g;
    }
    return null;
  }

  function forget() {
    token = null;
    try { window.localStorage.removeItem(TOKEN_KEY); } catch (e) { /* ignore */ }
    if (pollTimer) { clearTimeout(pollTimer); pollTimer = null; }
    layout = null;
    showPairing();
  }

  // ---------- pairing screen ----------

  function showPairing() {
    root.className = '';
    root.innerHTML = '';
    toggle(banner, 'show', false);

    var code = '';
    var busy = false;
    var box = el('div', 'pair');
    box.appendChild(el('h1', null, 'PC와 연결'));
    box.appendChild(el('p', null, 'PC의 PadDeck 창에 표시된 6자리 코드를 입력하세요.'));
    var digits = el('div', 'digits');
    var cells = [];
    var i;
    for (i = 0; i < 6; i++) { cells.push(el('span', 'digit', '')); digits.appendChild(cells[i]); }
    box.appendChild(digits);
    var msg = el('div', 'msg', '');
    box.appendChild(msg);

    function paint() {
      for (var k = 0; k < 6; k++) cells[k].textContent = code.charAt(k) || '';
    }

    function submit() {
      busy = true;
      msg.textContent = '';
      api('POST', '/api/pair', { code: code }, function (status, data) {
        busy = false;
        if (status === 200 && data && data.token) {
          token = data.token;
          try { window.localStorage.setItem(TOKEN_KEY, token); } catch (e) { /* stays for this visit */ }
          start();
          return;
        }
        code = '';
        paint();
        if (status === 429) msg.textContent = '시도가 너무 많습니다. ' + ((data && data.retryAfter) || 30) + '초 뒤에 새 코드로 다시 해 주세요.';
        else if (status === 403) msg.textContent = '코드가 맞지 않습니다.';
        else msg.textContent = 'PC에 연결할 수 없습니다.';
      });
    }

    function press(k) {
      if (busy) return;
      if (k === 'del') code = code.slice(0, -1);
      else if (code.length < 6) code += k;
      paint();
      if (code.length === 6) submit();
    }

    var keys = el('div', 'keys');
    var order = ['1', '2', '3', '4', '5', '6', '7', '8', '9', '', '0', 'del'];
    function addKey(k) {
      var key = el('div', k === '' ? 'key blank' : 'key', k === 'del' ? '←' : k);
      if (k !== '') onTap(key, function () { press(k); });
      keys.appendChild(key);
    }
    for (i = 0; i < order.length; i++) addKey(order[i]);
    box.appendChild(keys);
    root.appendChild(box);

    document.onkeydown = function (ev) {
      if (layout) return;
      if (ev.keyCode >= 48 && ev.keyCode <= 57) press(String(ev.keyCode - 48));
      else if (ev.keyCode >= 96 && ev.keyCode <= 105) press(String(ev.keyCode - 96));
      else if (ev.keyCode === 8) { ev.preventDefault(); press('del'); }
    };
  }

  // ---------- pad screen ----------

  function start() {
    api('GET', '/api/layout', null, function (status, data) {
      if (status === 401) { forget(); return; }
      if (status !== 200 || !data) { setTimeout(start, 2000); toggle(banner, 'show', true); return; }
      layout = data;
      if (pageIndex >= layout.pages.length) pageIndex = 0;
      document.body.className = layout.theme === 'light' ? 'theme-light' : 'theme-dark';
      render();
      poll();
    });
  }

  function reloadLayout() {
    api('GET', '/api/layout', null, function (status, data) {
      if (status === 401) { forget(); return; }
      if (status !== 200 || !data) return;
      layout = data;
      if (pageIndex >= layout.pages.length) pageIndex = 0;
      document.body.className = layout.theme === 'light' ? 'theme-light' : 'theme-dark';
      render();
    });
  }

  function poll() {
    if (pollTimer) clearTimeout(pollTimer);
    if (!token) return;
    if (document.hidden) { pollTimer = setTimeout(poll, POLL_MS); return; }
    api('GET', '/api/state', null, function (status, data) {
      if (!token) return;
      if (status === 401) { forget(); return; }
      if (status === 200 && data) {
        fails = 0;
        toggle(banner, 'show', false);
        applyState(data);
      } else if (++fails >= 3) {
        toggle(banner, 'show', true);
      }
      pollTimer = setTimeout(poll, POLL_MS);
    });
  }

  function applyState(s) {
    state = s;
    clockOffset = s.nowLocalMs - new Date().getTime();
    if (layout && s.layoutVersion !== layout.version) { reloadLayout(); return; }
    paintState();
  }

  function paintState() {
    if (!live || !state) return;
    var i;
    for (i = 0; i < live.mics.length; i++) {
      var m = live.mics[i];
      var known = state.micMuted !== null && state.micMuted !== undefined;
      toggle(m.tile, 'mic-live', known && !state.micMuted);
      toggle(m.tile, 'is-off', !known);
      m.sub.textContent = !known ? '마이크 없음' : (state.micMuted ? '꺼짐' : '켜짐');
    }
    for (i = 0; i < live.mutes.length; i++) {
      toggle(live.mutes[i].tile, 'c-red', !!state.muted);
      live.mutes[i].sub.textContent = state.muted ? '음소거 중' : '';
    }
    for (i = 0; i < live.sliders.length; i++) {
      var v = live.sliders[i];
      if (v.dragging) continue;
      toggle(v.tile, 'is-muted', !!state.muted);
      v.set(state.volume === null || state.volume === undefined ? 0 : state.volume);
    }
    paintClocks();
  }

  function pad2(n) { return n < 10 ? '0' + n : '' + n; }

  function paintClocks() {
    if (!live) return;
    var d = new Date(new Date().getTime() + clockOffset);
    var time = pad2(d.getUTCHours()) + ':' + pad2(d.getUTCMinutes());
    var date = (d.getUTCMonth() + 1) + '월 ' + d.getUTCDate() + '일 ' + DAYS[d.getUTCDay()] + '요일';
    for (var i = 0; i < live.clocks.length; i++) {
      live.clocks[i].time.textContent = time;
      live.clocks[i].date.textContent = date;
    }
  }

  function pressTile(t, tile) {
    api('POST', '/api/press', { id: t.id, version: layout.version }, function (status, data) {
      if (status === 401) { forget(); return; }
      if (status === 409) { reloadLayout(); return; }
      if (status === 200 && data) { applyState(data); return; }
      tile.classList.add('flash-bad');
      setTimeout(function () { tile.classList.remove('flash-bad'); }, 600);
    });
  }

  function buildSlider(t, tile, h) {
    tile.className += ' vol';
    var mid = el('div', 'mid');
    var head = el('span', 'head');
    head.style.fontSize = Math.max(13, Math.round(h * 0.15)) + 'px';
    head.appendChild(document.createTextNode((t.label || '볼륨') + ' '));
    var num = el('span', 'num', '');
    head.appendChild(num);
    var track = el('div', 'track');
    track.style.height = Math.max(22, Math.round(h * 0.24)) + 'px';
    var fill = el('div', 'fill');
    track.appendChild(fill);
    mid.appendChild(head);
    mid.appendChild(track);
    tile.appendChild(mid);

    var v = { tile: tile, dragging: false, value: 0 };
    v.set = function (n) {
      v.value = n;
      fill.style.width = n + '%';
      num.textContent = n;
    };

    var lastSent = 0, pending = null;
    function send(force) {
      var now = new Date().getTime();
      if (!force && now - lastSent < 120) {
        if (!pending) pending = setTimeout(function () { pending = null; send(true); }, 120);
        return;
      }
      lastSent = now;
      api('POST', '/api/volume', { value: v.value }, function (status, data) {
        if (status === 401) forget();
        else if (status === 200 && data && !v.dragging) applyState(data);
      });
    }
    function at(clientX) {
      var r = track.getBoundingClientRect();
      var n = Math.round((clientX - r.left) / r.width * 100);
      v.set(Math.max(0, Math.min(100, n)));
    }

    track.addEventListener('touchstart', function (ev) {
      ev.preventDefault(); ev.stopPropagation();
      v.dragging = true; at(ev.touches[0].clientX); send(false);
    }, false);
    track.addEventListener('touchmove', function (ev) {
      ev.preventDefault(); ev.stopPropagation();
      at(ev.touches[0].clientX); send(false);
    }, false);
    function endTouch(ev) {
      ev.stopPropagation();
      v.dragging = false; send(true);
    }
    track.addEventListener('touchend', endTouch, false);
    track.addEventListener('touchcancel', endTouch, false);

    track.addEventListener('mousedown', function (ev) {
      ev.preventDefault();
      v.dragging = true; at(ev.clientX); send(false);
      function move(e2) { at(e2.clientX); send(false); }
      function up() {
        document.removeEventListener('mousemove', move, false);
        document.removeEventListener('mouseup', up, false);
        v.dragging = false; send(true);
      }
      document.addEventListener('mousemove', move, false);
      document.addEventListener('mouseup', up, false);
    }, false);

    return v;
  }

  function render() {
    var page = layout.pages[pageIndex];
    var cols = layout.columns;
    var tabs = layout.pages.length > 1;
    live = { mics: [], mutes: [], sliders: [], clocks: [] };

    root.innerHTML = '';
    root.className = tabs ? 'has-tabs' : '';
    var grid = el('div', 'grid');
    root.appendChild(grid);

    // Work out the tile size: fill the screen without scrolling when the tiles allow it.
    var rows = 1, cur = 0, i;
    for (i = 0; i < page.tiles.length; i++) {
      var s = Math.min(page.tiles[i].span || 1, cols);
      if (cur + s > cols) { rows++; cur = 0; }
      cur += s;
    }
    var availW = grid.clientWidth - 12;
    var availH = grid.clientHeight - 12;
    var unit = Math.floor(availW / cols);
    var h = Math.min(Math.round(unit * 1.25), Math.floor(availH / rows));
    if (h < 84) { h = 84; grid.className = 'grid scroll'; }

    function addTile(t) {
      var span = Math.min(t.span || 1, cols);
      var cell = el('div', 'cell');
      cell.style.width = (unit * span) + 'px';
      cell.style.height = h + 'px';
      var tile = el('div', 'tile' + (t.color ? ' c-' + t.color : ''));
      cell.appendChild(tile);
      grid.appendChild(cell);

      if (t.type === 'clock') {
        tile.className += ' clock';
        var cm = el('div', 'mid');
        var time = el('span', 'time', '');
        time.style.fontSize = Math.round(Math.min(h * 0.46, unit * span * 0.26)) + 'px';
        var date = el('span', 'date', '');
        date.style.fontSize = Math.max(12, Math.round(h * 0.12)) + 'px';
        cm.appendChild(time); cm.appendChild(date);
        tile.appendChild(cm);
        live.clocks.push({ time: time, date: date });
        return;
      }
      if (t.type === 'volume') {
        live.sliders.push(buildSlider(t, tile, h));
        return;
      }

      tile.className += ' tap';
      var mid = el('div', 'mid');
      var icon = iconNode(t.icon, Math.round(h * 0.34));
      if (icon) mid.appendChild(icon);
      if (t.label) {
        var label = el('span', 'label', t.label);
        label.style.fontSize = Math.max(12, Math.round(h * 0.125)) + 'px';
        if (!icon) { label.style.marginTop = '0'; label.style.fontSize = Math.max(14, Math.round(h * 0.16)) + 'px'; }
        mid.appendChild(label);
      }
      var sub = el('span', 'sub', '');
      sub.style.fontSize = Math.max(11, Math.round(h * 0.1)) + 'px';
      mid.appendChild(sub);
      tile.appendChild(mid);

      if (t.action === 'mic.toggle') live.mics.push({ tile: tile, sub: sub });
      if (t.action === 'volume.mute') live.mutes.push({ tile: tile, sub: sub });
      onTap(tile, function () { pressTile(t, tile); });
    }
    for (i = 0; i < page.tiles.length; i++) addTile(page.tiles[i]);

    // Swipe sideways to change page.
    if (tabs) {
      var sx = 0, sy = 0;
      grid.addEventListener('touchstart', function (ev) {
        sx = ev.touches[0].clientX; sy = ev.touches[0].clientY;
      }, false);
      grid.addEventListener('touchend', function (ev) {
        var t = ev.changedTouches[0];
        var dx = t.clientX - sx, dy = t.clientY - sy;
        if (Math.abs(dx) > 70 && Math.abs(dx) > 2 * Math.abs(dy)) goPage(pageIndex + (dx < 0 ? 1 : -1));
      }, false);

      var bar = el('div', 'tabs');
      var addTab = function (idx) {
        var tab = el('span', 'tab' + (idx === pageIndex ? ' on' : ''), layout.pages[idx].name || String(idx + 1));
        onTap(tab, function () { goPage(idx); });
        bar.appendChild(tab);
      };
      for (i = 0; i < layout.pages.length; i++) addTab(i);
      root.appendChild(bar);
    }

    paintState();
    paintClocks();
  }

  function goPage(idx) {
    if (!layout || idx < 0 || idx >= layout.pages.length || idx === pageIndex) return;
    pageIndex = idx;
    render();
  }

  // ---------- boot ----------

  var resizeTimer = null;
  function onResize() {
    if (resizeTimer) clearTimeout(resizeTimer);
    resizeTimer = setTimeout(function () { if (layout) render(); }, 150);
  }
  window.addEventListener('resize', onResize, false);
  window.addEventListener('orientationchange', onResize, false);
  setInterval(paintClocks, 1000);

  // Stop the rubber-band page bounce; a page with too many tiles still scrolls.
  document.addEventListener('touchmove', function (ev) {
    var n = ev.target;
    while (n && n !== document.body) {
      if (n.classList && n.classList.contains('scroll')) return;
      n = n.parentNode;
    }
    ev.preventDefault();
  }, false);

  if (token) start(); else showPairing();
})();
