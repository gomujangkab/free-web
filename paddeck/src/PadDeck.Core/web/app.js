/* PadDeck tablet client. Plain ES5 on purpose: it has to run on very old tablet browsers. */
(function () {
  'use strict';

  var Kit = window.PadKit;
  var TOKEN_KEY = 'paddeck.token';
  var POLL_MS = 1000;
  var T = window.PadT;
  var EN = window.PadLang === "en";
  var DAYS = EN ? ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"] : ["일", "월", "화", "수", "목", "금", "토"];
  var MONTHS = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

  var root = document.getElementById('root');
  var banner = document.getElementById('banner');
  banner.textContent = T('PC와 연결이 끊겼습니다. 다시 연결하는 중…');

  // Preview mode: the editor on the PC shows this same page in a frame.
  // Taps select a tile for editing instead of pressing it.
  var preview = /[?&]preview=1/.test(window.location.search);
  var adminKey = null;
  if (preview) {
    var hk = /[#&]k=([0-9A-Fa-f]+)/.exec(window.location.hash);
    adminKey = hk ? hk[1] : null;
  }

  var token = null;
  if (!preview) {
    try { token = window.localStorage.getItem(TOKEN_KEY); } catch (e) { /* private mode */ }
  }

  var layout = null;      // last /api/layout answer
  var state = null;       // last /api/state answer
  var pageIndex = 0;
  var clockOffset = 0;    // PC wall-clock minus this tablet's clock
  var utcOffset = 0;      // true UTC minus this tablet's clock
  var photoJobs = [];     // slideshow timers of the page on screen
  var fails = 0;
  var pollTimer = null;
  var live = null;        // elements of the current page that follow state
  var selectedId = null;  // preview mode: tile being edited
  var timers = {};        // timer widgets keep counting across page changes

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

  function has(v) { return v !== null && v !== undefined; }

  function api(method, path, body, cb) {
    var x = new XMLHttpRequest();
    x.open(method, path, true);
    x.timeout = 5000;
    if (token) x.setRequestHeader('X-Pad-Token', token);
    if (adminKey) x.setRequestHeader('X-Pad-Admin', adminKey);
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
  // holdFn (optional) fires instead when the finger stays down.
  function onTap(e, fn, holdFn) {
    var sx = 0, sy = 0, moved = false, touched = false, held = false, holdTimer = null;
    function arm() {
      held = false;
      if (!holdFn) return;
      holdTimer = setTimeout(function () { held = true; e.classList.remove('pressed'); holdFn(); }, 650);
    }
    function disarm() {
      if (holdTimer) { clearTimeout(holdTimer); holdTimer = null; }
    }
    e.addEventListener('touchstart', function (ev) {
      var t = ev.touches[0];
      sx = t.clientX; sy = t.clientY; moved = false; touched = true;
      e.classList.add('pressed');
      arm();
    }, false);
    e.addEventListener('touchmove', function (ev) {
      var t = ev.touches[0];
      if (Math.abs(t.clientX - sx) > 12 || Math.abs(t.clientY - sy) > 12) {
        moved = true;
        disarm();
        e.classList.remove('pressed');
      }
    }, false);
    e.addEventListener('touchend', function (ev) {
      disarm();
      e.classList.remove('pressed');
      setTimeout(function () { touched = false; }, 500);
      if (!moved) { ev.preventDefault(); if (!held) fn(); }
    }, false);
    e.addEventListener('touchcancel', function () {
      disarm();
      e.classList.remove('pressed');
      touched = false;
    }, false);
    e.addEventListener('mousedown', function () { if (!touched) arm(); }, false);
    e.addEventListener('mouseleave', disarm, false);
    e.addEventListener('click', function () {
      disarm();
      if (!touched && !held) fn();
    }, false);
  }

  function forget() {
    if (preview) return;
    token = null;
    try { window.localStorage.removeItem(TOKEN_KEY); } catch (e) { /* ignore */ }
    if (pollTimer) { clearTimeout(pollTimer); pollTimer = null; }
    layout = null;
    closeViewer();
    showPairing();
  }

  function pad2(n) { return n < 10 ? '0' + n : '' + n; }

  // ---------- pairing screen ----------

  function showPairing() {
    root.className = '';
    root.innerHTML = '';
    toggle(banner, 'show', false);

    var code = '';
    var busy = false;
    var box = el('div', 'pair');
    box.appendChild(el('h1', null, T('PC와 연결')));
    box.appendChild(el('p', null, T('PC의 PadDeck 창에 표시된 6자리 코드를 입력하세요.')));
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
        if (status === 429) msg.textContent = T("시도가 너무 많습니다. {n}초 뒤에 새 코드로 다시 해 주세요.").replace('{n}', (data && data.retryAfter) || 30);
        else if (status === 403) msg.textContent = T('코드가 맞지 않습니다.');
        else msg.textContent = T('PC에 연결할 수 없습니다.');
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

  // Browsers only allow full screen from inside a touch, so ask on each touch until it sticks.
  // Old iPads have no such call; there the page goes full screen when opened from the home screen.
  function wantFullscreen() {
    if (preview || !layout || layout.fullscreen === false) return;
    if (window.navigator.standalone) return;
    var d = document, e = d.documentElement;
    if (d.fullscreenElement || d.webkitFullscreenElement || d.webkitIsFullScreen) return;
    var ask = e.requestFullscreen || e.webkitRequestFullscreen || e.webkitRequestFullScreen;
    if (!ask) return;
    try {
      var p = ask.call(e);
      if (p && p['catch']) p['catch'](function () {});
    } catch (err) {}
  }
  document.addEventListener('touchend', wantFullscreen, false);
  document.addEventListener('click', wantFullscreen, false);

  // Keeping the tablet's screen on. The proper call (Wake Lock) only exists on https pages, and the pad is
  // opened over plain http, so the fallback is what usually runs: a tiny silent video played in a loop,
  // which browsers treat like watching a film. Both may only start from inside a touch.
  var awake = { lock: null, asking: false, video: null };
  function wantAwake() {
    if (preview || !layout) return;
    if (layout.keepScreenOn === false) { letSleep(); return; }
    if (document.hidden) return;
    var nav = window.navigator;
    if (nav.wakeLock && nav.wakeLock.request) {
      if (awake.lock || awake.asking) return;
      awake.asking = true;
      nav.wakeLock.request('screen').then(function (lock) {
        awake.asking = false;
        awake.lock = lock;
        lock.addEventListener('release', function () { if (awake.lock === lock) awake.lock = null; });
      }, function () { awake.asking = false; playAwake(); });
      return;
    }
    playAwake();
  }
  function playAwake() {
    var v = awake.video;
    if (!v) {
      v = awake.video = document.createElement('video');
      v.setAttribute('playsinline', '');
      v.setAttribute('webkit-playsinline', '');
      v.setAttribute('aria-hidden', 'true');
      v.loop = true;
      v.src = 'awake.mp4';
      v.style.cssText = 'position:fixed;left:0;bottom:0;width:2px;height:2px;opacity:0.01;pointer-events:none;';
      document.body.appendChild(v);
    }
    if (!v.paused) return;
    try {
      var p = v.play();
      if (p && p['catch']) p['catch'](function () {});
    } catch (err) {}
  }
  function letSleep() {
    if (awake.lock) { try { awake.lock.release(); } catch (err) {} awake.lock = null; }
    if (awake.video && !awake.video.paused) awake.video.pause();
  }
  document.addEventListener('touchend', wantAwake, false);
  document.addEventListener('click', wantAwake, false);
  // The browser lets go of both when the page is put in the background; take them back on return.
  document.addEventListener('visibilitychange', function () { if (!document.hidden) wantAwake(); }, false);

  function adopt(data) {
    // The PC switched language: start over so every text is rebuilt.
    if (data.lang && data.lang !== window.PadLang && !adopt.reloaded) { adopt.reloaded = true; window.location.reload(); return; }
    layout = data;
    closeViewer();
    if (pageIndex >= layout.pages.length) pageIndex = layout.pages.length - 1;
    if (pageIndex < 0) pageIndex = 0;
    grow = (Kit.THEMES[layout.theme] || {}).grow || 1;
    Kit.applyTheme(document, layout.theme, layout.rounded);
    render();
    refitLater();
  }

  function start() {
    api('GET', '/api/layout', null, function (status, data) {
      if (status === 401) { forget(); return; }
      if (status !== 200 || !data) { setTimeout(start, 2000); toggle(banner, 'show', true); return; }
      adopt(data);
      poll();
    });
  }

  function reloadLayout() {
    api('GET', '/api/layout', null, function (status, data) {
      if (status === 401) { forget(); return; }
      if (status === 200 && data) adopt(data);
    });
  }

  function poll() {
    if (pollTimer) clearTimeout(pollTimer);
    if (!token && !preview) return;
    if (document.hidden) { pollTimer = setTimeout(poll, POLL_MS); return; }
    api('GET', '/api/state', null, function (status, data) {
      if (!token && !preview) return;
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
    if (has(s.nowUtcMs)) utcOffset = s.nowUtcMs - new Date().getTime();
    if (layout && s.layoutVersion !== layout.version) { reloadLayout(); return; }
    paintState();
  }

  function paintState() {
    if (!live || !state) return;
    var i;
    for (i = 0; i < live.mics.length; i++) {
      var m = live.mics[i];
      var known = has(state.micMuted);
      toggle(m.tile, 'alert', known && !state.micMuted);
      toggle(m.tile, 'is-off', !known);
      m.sub.textContent = !known ? T('마이크 없음') : (state.micMuted ? T('꺼짐') : T('켜짐'));
    }
    for (i = 0; i < live.mutes.length; i++) {
      toggle(live.mutes[i].tile, 'alert', !!state.muted);
      live.mutes[i].sub.textContent = state.muted ? T('음소거 중') : '';
    }
    for (i = 0; i < live.sliders.length; i++) {
      var v = live.sliders[i];
      if (v.dragging) continue;
      toggle(v.tile, 'is-muted', !!state.muted);
      v.set(has(state.volume) ? state.volume : 0);
    }
    for (i = 0; i < live.nows.length; i++) {
      var n = live.nows[i], np = state.nowPlaying;
      n.title.textContent = np && np.title ? np.title : T('재생 중인 곡 없음');
      n.sub.textContent = np ? ((np.artist ? np.artist + ' · ' : '') + (np.playing ? T('재생 중') : T('일시정지'))) : '';
      toggle(n.tile, 'is-off', !np);
    }
    for (i = 0; i < live.stats.length; i++) {
      var st = live.stats[i], ss = state.stats;
      st.cpu.textContent = ss ? ss.cpu + '%' : '–';
      st.mem.textContent = ss ? ss.memory + '%' : '–';
      st.cpuBar.style.width = (ss ? ss.cpu : 0) + '%';
      st.memBar.style.width = (ss ? ss.memory : 0) + '%';
      var hasBat = !!ss && has(ss.battery);
      st.batRow.style.display = hasBat ? '' : 'none';
      st.fit(hasBat ? 3 : 2);
      if (hasBat) {
        st.bat.textContent = ss.battery + '%' + (ss.charging ? ' ⚡' : '');
        st.batBar.style.width = ss.battery + '%';
      }
    }
    for (i = 0; i < live.nets.length; i++) {
      live.nets[i].down.textContent = state.net ? speed(state.net.down) : '–';
      live.nets[i].up.textContent = state.net ? speed(state.net.up) : '–';
    }
    for (i = 0; i < live.awakes.length; i++) {
      toggle(live.awakes[i].tile, 'on', !!state.keepAwake);
      live.awakes[i].sub.textContent = state.keepAwake ? T('켜짐') : T('꺼짐');
    }
    for (i = 0; i < live.outs.length; i++) live.outs[i].sub.textContent = state.outputDevice || '';
    for (i = 0; i < live.weathers.length; i++) {
      var ww = live.weathers[i];
      var wx = state.weather && ww.place ? state.weather[ww.place] : null;
      ww.temp.textContent = wx ? wx.icon + ' ' + wx.temp + '°' : '–';
      ww.sub.textContent = !wx ? T('날씨 정보를 기다리는 중')
        : EN ? wx.text + " · High " + wx.high + "° / Low " + wx.low + "°"
        : wx.text + " · 최고 " + wx.high + "° / 최저 " + wx.low + "°";
    }
    tick();
  }

  // Once a second: clocks and timers.
  function tick() {
    if (!live) return;
    var now = new Date().getTime();
    var i;
    for (i = 0; i < live.clocks.length; i++) {
      var c = live.clocks[i];
      // Another city's clock when its zone is known; otherwise the PC's own time.
      var zoned = c.zone && state && state.zones && has(state.zones[c.zone]);
      var d = new Date(zoned ? now + utcOffset + state.zones[c.zone] * 60000 : now + clockOffset);
      var hh = d.getUTCHours();
      var time;
      var h12 = (hh % 12 === 0 ? 12 : hh % 12) + ':' + pad2(d.getUTCMinutes());
      if (c.hour12) time = EN ? h12 + (hh < 12 ? " AM" : " PM") : (hh < 12 ? "오전 " : "오후 ") + h12;
      else time = pad2(hh) + ':' + pad2(d.getUTCMinutes());
      c.time.textContent = time;
      c.date.textContent = (c.name ? c.name + ' · ' : '') + (EN
        ? DAYS[d.getUTCDay()] + ", " + MONTHS[d.getUTCMonth()] + " " + d.getUTCDate()
        : (d.getUTCMonth() + 1) + "월 " + d.getUTCDate() + "일 " + DAYS[d.getUTCDay()] + "요일");
    }
    for (i = 0; i < live.timers.length; i++) paintTimer(live.timers[i], now);
    fitAll();
  }

  function timerOf(t) {
    var full = (t.minutes || 25) * 60000;
    var tm = timers[t.id];
    if (!tm || tm.full !== full) tm = timers[t.id] = { full: full, left: full, endAt: null };
    return tm;
  }

  function paintTimer(w, now) {
    var tm = w.tm;
    var left = tm.endAt ? Math.max(0, tm.endAt - now) : tm.left;
    var done = tm.endAt !== null && left === 0;
    var secs = Math.ceil(left / 1000);
    w.big.textContent = pad2(Math.floor(secs / 60)) + ':' + pad2(secs % 60);
    toggle(w.tile, 'running', tm.endAt !== null && !done);
    toggle(w.tile, 'done', done);
    w.sub.textContent = done ? T('끝! 눌러서 초기화')
      : tm.endAt ? T('진행 중')
      : tm.left < tm.full ? T('멈춤 · 길게 눌러 초기화') : T('눌러서 시작');
  }

  function speed(bytes) {
    if (bytes >= 1048576) return (bytes / 1048576).toFixed(1) + ' MB/s';
    if (bytes >= 1024) return Math.round(bytes / 1024) + ' KB/s';
    return bytes + ' B/s';
  }

  function pageByName(name) {
    for (var i = 0; i < layout.pages.length; i++) if (layout.pages[i].name === name) return i;
    return -1;
  }

  // Slideshow: fetch each picture with the pairing token and show it as the tile's background.
  function startPhotos(t, tile, note) {
    var job = { n: 0, timer: null, url: null, dead: false };
    photoJobs.push(job);
    function next() {
      if (job.dead) return;
      var x = new XMLHttpRequest();
      x.open('GET', '/api/photo?id=' + encodeURIComponent(t.id) + '&n=' + job.n, true);
      x.responseType = 'blob';
      if (token) x.setRequestHeader('X-Pad-Token', token);
      if (adminKey) x.setRequestHeader('X-Pad-Admin', adminKey);
      x.onload = function () {
        if (job.dead) return;
        if (x.status === 200 && x.response) {
          var old = job.url;
          job.url = window.URL.createObjectURL(x.response);
          tile.style.backgroundImage = 'url(' + job.url + ')';
          note.style.display = 'none';
          if (old) window.URL.revokeObjectURL(old);
          job.n++;
        } else {
          note.style.display = '';
          note.textContent = job.n === 0 ? T('폴더에 사진이 없습니다') : '';
          job.n = 0;
        }
        job.timer = setTimeout(next, Math.max(5, t.seconds || 15) * 1000);
      };
      x.onerror = function () { if (!job.dead) job.timer = setTimeout(next, 15000); };
      x.send(null);
    }
    next();
  }

  // View-only picture of the PC screen, fetched again a moment after each one arrives.
  function watchScreen(t, target, note, big) {
    var job = { timer: null, url: null, dead: false };
    var every = Math.max(1, t.seconds || 2) * 1000;
    function next() {
      if (job.dead) return;
      if (document.hidden) { job.timer = setTimeout(next, every); return; }
      var x = new XMLHttpRequest();
      x.open('GET', '/api/screen?id=' + encodeURIComponent(t.id) + (big ? '&big=1' : '') + '&t=' + new Date().getTime(), true);
      x.responseType = 'blob';
      if (token) x.setRequestHeader('X-Pad-Token', token);
      if (adminKey) x.setRequestHeader('X-Pad-Admin', adminKey);
      x.onload = function () {
        if (job.dead) return;
        if (x.status === 200 && x.response) {
          var old = job.url;
          job.url = window.URL.createObjectURL(x.response);
          target.style.backgroundImage = 'url(' + job.url + ')';
          if (note) note.style.display = 'none';
          // The old picture stays up until the new one has had time to be drawn.
          if (old) setTimeout(function () { window.URL.revokeObjectURL(old); }, 1000);
        } else if (note) {
          note.style.display = '';
          note.textContent = x.status === 503 ? T('PC 화면을 볼 수 없습니다 (잠금 화면)') : T('PC 화면을 불러올 수 없습니다');
        }
        job.timer = setTimeout(next, every);
      };
      x.onerror = function () { if (!job.dead) job.timer = setTimeout(next, 3000); };
      x.send(null);
    }
    next();
    return job;
  }

  function stopJob(job) {
    job.dead = true;
    if (job.timer) clearTimeout(job.timer);
    if (job.url) window.URL.revokeObjectURL(job.url);
  }

  // Tap a screen tile to see it over the whole tablet; tap again to go back.
  var viewer = null;
  function closeViewer() {
    if (!viewer) return;
    stopJob(viewer.job);
    if (viewer.box.parentNode) viewer.box.parentNode.removeChild(viewer.box);
    viewer = null;
  }
  function openViewer(t) {
    closeViewer();
    var box = el('div', 'viewer');
    var note = el('span', 'viewer-note', T('PC 화면을 불러오는 중'));
    box.appendChild(note);
    document.body.appendChild(box);
    viewer = { box: box, job: watchScreen(t, box, note, true) };
    onTap(box, closeViewer);
  }

  function stopPhotos() {
    for (var i = 0; i < photoJobs.length; i++) {
      photoJobs[i].dead = true;
      if (photoJobs[i].timer) clearTimeout(photoJobs[i].timer);
      if (photoJobs[i].url) window.URL.revokeObjectURL(photoJobs[i].url);
    }
    photoJobs = [];
  }

  function pressTile(t, tile) {
    if (t.action === 'page') { goPage(pageByName(t.page)); return; }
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
    tile._mid = mid;
    var head = el('span', 'head');
    px(head, Math.max(13, h * 0.15));
    var num = el('span', 'num', '');
    head.appendChild(num);
    head.appendChild(document.createTextNode(t.label || T('볼륨')));
    var track = el('div', 'track');
    tall(track, Math.max(22, h * 0.24));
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
    if (preview) return v;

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

  function tall(e, n) { e._ht = n; e.style.height = Math.round(n) + 'px'; }
  var grow = 1;   // some theme fonts are drawn small and need a larger size
  function px(e, n) { n = n * grow; e._fs = n; e.style.fontSize = Math.round(n) + 'px'; }

  // ---------- keeping text inside its tile ----------
  // Every tile is laid out at its ideal size first, then shrunk step by step until nothing
  // sticks out. Lines that may be cut with "…" only shrink a little before they are cut.

  function scaleTile(mid, k) {
    var all = mid.getElementsByTagName('*'), i, e;
    mid.style.fontSize = Math.max(7, Math.round(16 * k)) + 'px';   // margins are in em
    for (i = 0; i < all.length; i++) {
      e = all[i];
      if (e._fs) e.style.fontSize = Math.max(7, Math.round(e._fs * k)) + 'px';
      if (e._ht) e.style.height = Math.max(3, Math.round(e._ht * k)) + 'px';
      if (e._sz) {
        var s = Math.max(10, Math.round(e._sz * k));
        e.setAttribute('width', s); e.setAttribute('height', s);
        e.style.width = s + 'px'; e.style.height = s + 'px';
      }
    }
  }

  function sticksOut(tile, mid, k) {
    if (mid.offsetHeight > tile.clientHeight - 10) return true;
    var all = mid.getElementsByTagName('*'), i, e, c;
    for (i = 0; i < all.length; i++) {
      e = all[i];
      c = ' ' + (e.getAttribute('class') || '') + ' ';
      var strict = c.indexOf(' big ') >= 0;
      var soft = c.indexOf(' sub ') >= 0 || c.indexOf(' title ') >= 0 || c.indexOf(' head ') >= 0 || c.indexOf(' date ') >= 0 || c.indexOf(' cap ') >= 0;
      if ((strict || (soft && k > 0.72)) && e.scrollWidth > e.clientWidth + 1) return true;
    }
    return false;
  }

  function fitTile(tile) {
    var mid = tile._mid;
    if (!mid) return;
    var sig = mid.textContent;
    if (tile._sig === sig) return;
    tile._sig = sig;
    var k = 1;
    scaleTile(mid, k);
    while (k > 0.3 && sticksOut(tile, mid, k)) { k *= 0.92; scaleTile(mid, k); }
  }

  // A theme font arrives after the first layout and has its own widths: measure again then.
  function refit() {
    if (!live) return;
    for (var id in live.tiles) if (live.tiles.hasOwnProperty(id)) live.tiles[id]._sig = null;
    fitAll();
  }
  function refitLater() {
    setTimeout(refit, 400); setTimeout(refit, 1500); setTimeout(refit, 4000);
    if (document.fonts && document.fonts.ready && document.fonts.ready.then) document.fonts.ready.then(refit);
  }

  function fitAll() {
    if (!live) return;
    for (var id in live.tiles) if (live.tiles.hasOwnProperty(id)) fitTile(live.tiles[id]);
  }

  function render() {
    var page = layout.pages[pageIndex];
    var cols = layout.columns;
    var tabs = layout.pages.length > 1;
    live = { mics: [], mutes: [], sliders: [], clocks: [], nows: [], stats: [], timers: [], nets: [], awakes: [], outs: [], weathers: [], tiles: {} };
    stopPhotos();

    root.innerHTML = '';
    root.className = tabs ? 'has-tabs' : '';
    var grid = el('div', 'grid');
    root.appendChild(grid);
    if (page.tiles.length === 0) grid.appendChild(el('div', 'empty', preview ? T('버튼을 추가해 보세요') : T('버튼이 없습니다')));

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
      var w = unit * span;
      var cell = el('div', 'cell');
      cell.style.width = w + 'px';
      cell.style.height = h + 'px';
      var tile = el('div', 'tile');
      Kit.paintTile(tile, t.color);
      cell.appendChild(tile);
      grid.appendChild(cell);
      live.tiles[t.id] = tile;
      var mid = el('div', 'mid');
      tile._mid = mid;
      var sub;

      if (preview) {
        tile.className += ' tap';
        toggle(tile, 'sel', t.id === selectedId);
        onTap(tile, function () { window.parent.postMessage({ pad: 'select', id: t.id }, window.location.origin); });
      }

      if (t.type === 'clock') {
        tile.className += ' clock';
        var time = el('span', 'big', '');
        px(time, Math.min(h * 0.46, w * 0.26));
        var date = el('span', 'date', '');
        px(date, Math.max(12, h * 0.12));
        mid.appendChild(time); mid.appendChild(date);
        tile.appendChild(mid);
        if (t.hour12) px(time, Math.min(h * 0.36, w * 0.17));
        live.clocks.push({ time: time, date: date, zone: t.zone, hour12: !!t.hour12, name: t.label });
        return;
      }
      if (t.type === 'weather') {
        tile.className += ' weather';
        var wcity = el('span', 'head', t.city || T('날씨'));
        px(wcity, Math.max(12, h * 0.13));
        var temp = el('span', 'big', '–');
        px(temp, Math.min(h * 0.36, w * 0.22));
        temp.style.marginTop = '0.25em';
        sub = el('span', 'sub', '');
        px(sub, Math.max(11, h * 0.11));
        sub.style.marginTop = '0.6em';
        mid.appendChild(wcity); mid.appendChild(temp); mid.appendChild(sub);
        tile.appendChild(mid);
        live.weathers.push({ place: t.place, temp: temp, sub: sub });
        return;
      }
      if (t.type === 'photos') {
        tile.className += ' photos';
        var note = el('span', 'sub', T('사진을 불러오는 중'));
        px(note, Math.max(11, h * 0.1));
        mid.appendChild(note);
        tile.appendChild(mid);
        startPhotos(t, tile, note);
        return;
      }
      if (t.type === 'screen') {
        tile.className += ' photos screen tap';
        var wait = el('span', 'sub', T('PC 화면을 불러오는 중'));
        px(wait, Math.max(11, h * 0.1));
        mid.appendChild(wait);
        tile.appendChild(mid);
        var shots = watchScreen(t, tile, wait, false);
        photoJobs.push(shots);
        if (!preview) onTap(tile, function () { openViewer(t); });
        return;
      }
      if (t.type === 'network') {
        tile.className += ' stats';
        var nrow = function (caption) {
          var row = el('span', 'row');
          var cap = el('span', 'cap', caption);
          px(cap, Math.max(12, h * 0.14));
          var val = el('b', null, '–');
          cap.appendChild(val);
          row.appendChild(cap);
          mid.appendChild(row);
          return val;
        };
        var dn = nrow(T('↓ 받기')), upv = nrow(T('↑ 보내기'));
        tile.appendChild(mid);
        live.nets.push({ down: dn, up: upv });
        return;
      }
      if (t.type === 'label') {
        var licon = Kit.iconNode(document, t.icon, Math.round(h * 0.3));
        if (licon) mid.appendChild(licon);
        var ltext = el('span', 'label', t.label || '');
        px(ltext, Math.max(14, h * 0.17));
        ltext.className += ' free';
        if (!licon) ltext.style.marginTop = '0';
        mid.appendChild(ltext);
        tile.appendChild(mid);
        return;
      }
      if (t.type === 'volume') {
        live.sliders.push(buildSlider(t, tile, h));
        return;
      }
      if (t.type === 'stats') {
        tile.className += ' stats';
        var made = {};
        var addRow = function (key, caption) {
          var row = el('span', 'row');
          var cap = el('span', 'cap', caption);
          px(cap, Math.max(12, h * 0.125));
          var val = el('b', null, '–');
          cap.appendChild(val);
          var bar = el('span', 'bar');
          tall(bar, Math.max(6, h * 0.07));
          var fillBar = el('i');
          bar.appendChild(fillBar);
          row.appendChild(cap); row.appendChild(bar);
          mid.appendChild(row);
          made[key] = val; made[key + 'Bar'] = fillBar;
        };
        var addRowOld = addRow;
        addRow = function (key, caption) {
          addRowOld(key, caption);
          made[key + 'Row'] = mid.lastChild;
        };
        addRow('cpu', 'CPU');
        addRow('mem', T('메모리'));
        addRow('bat', T('배터리'));
        made.batRow.style.display = 'none';
        // Three rows have to share the height two rows had.
        made.fit = function (rowsShown) {
          if (made.rows === rowsShown) return;
          made.rows = rowsShown;
          tile._sig = null;
          var k = rowsShown === 3 ? 0.72 : 1;
          var caps = mid.querySelectorAll('.cap'), bars = mid.querySelectorAll('.bar'), rws = mid.querySelectorAll('.row');
          for (var q = 0; q < caps.length; q++) {
            px(caps[q], Math.max(11, h * 0.125 * k));
            tall(bars[q], Math.max(5, h * 0.07 * k));
            rws[q].style.marginTop = q === 0 ? '0' : (0.7 * k) + 'em';
          }
        };
        tile.appendChild(mid);
        live.stats.push(made);
        return;
      }
      if (t.type === 'nowPlaying') {
        tile.className += ' now tap';
        var nicon = Kit.iconNode(document, 'music', Math.round(h * 0.22));
        mid.appendChild(nicon);
        var title = el('span', 'title', '');
        title.style.marginTop = '0.4em';
        px(title, Math.max(13, h * 0.14));
        sub = el('span', 'sub', '');
        px(sub, Math.max(11, h * 0.105));
        mid.appendChild(title); mid.appendChild(sub);
        tile.appendChild(mid);
        live.nows.push({ tile: tile, title: title, sub: sub });
        if (!preview) onTap(tile, function () { pressTile(t, tile); });
        return;
      }
      if (t.type === 'timer') {
        tile.className += ' timer tap';
        var big = el('span', 'big', '');
        px(big, Math.min(h * 0.34, w * 0.3));
        var tl = el('span', 'label', t.label || T('타이머'));
        px(tl, Math.max(12, h * 0.12));
        sub = el('span', 'sub', '');
        px(sub, Math.max(10, h * 0.09));
        mid.appendChild(big); mid.appendChild(tl); mid.appendChild(sub);
        tile.appendChild(mid);
        var widget = { tile: tile, big: big, sub: sub, tm: timerOf(t) };
        live.timers.push(widget);
        if (!preview) {
          onTap(tile, function () {
            var tm = widget.tm, now = new Date().getTime();
            if (tm.endAt !== null && tm.endAt <= now) { tm.endAt = null; tm.left = tm.full; }   // finished: reset
            else if (tm.endAt !== null) { tm.left = tm.endAt - now; tm.endAt = null; }         // running: pause
            else { tm.endAt = now + tm.left; }                                                 // start / resume
            paintTimer(widget, now);
          }, function () {
            widget.tm.endAt = null; widget.tm.left = widget.tm.full;
            paintTimer(widget, new Date().getTime());
          });
        }
        return;
      }

      // plain action button
      tile.className += ' tap';
      var icon = Kit.iconNode(document, t.icon, Math.round(h * 0.34));
      if (icon) mid.appendChild(icon);
      if (t.label) {
        var label = el('span', 'label', t.label);
        px(label, Math.max(12, h * 0.125));
        if (!icon) { label.style.marginTop = '0'; px(label, Math.max(14, h * 0.16)); }
        mid.appendChild(label);
      }
      sub = el('span', 'sub', '');
      px(sub, Math.max(11, h * 0.1));
      mid.appendChild(sub);
      tile.appendChild(mid);

      if (t.action === 'mic.toggle') live.mics.push({ tile: tile, sub: sub });
      if (t.action === 'volume.mute') live.mutes.push({ tile: tile, sub: sub });
      if (t.action === 'system.keepAwake') live.awakes.push({ tile: tile, sub: sub });
      if (t.action === 'audio.nextOutput') live.outs.push({ tile: tile, sub: sub });
      if (preview) return;
      if (t.hold) {
        // Shutdown and the like: a plain tap only explains, a long press runs it.
        onTap(tile, function () {
          var before = sub.textContent;
          sub.textContent = T('길게 눌러 실행');
          setTimeout(function () { if (sub.textContent === T('길게 눌러 실행')) sub.textContent = before; }, 1500);
        }, function () { pressTile(t, tile); });
      } else {
        onTap(tile, function () { pressTile(t, tile); });
      }
    }
    for (i = 0; i < page.tiles.length; i++) addTile(page.tiles[i]);

    if (tabs) {
      // Swipe sideways to change page.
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
    tick();
  }

  function goPage(idx) {
    if (!layout || idx < 0 || idx >= layout.pages.length || idx === pageIndex) return;
    pageIndex = idx;
    render();
    if (preview) window.parent.postMessage({ pad: 'page', index: idx }, window.location.origin);
  }

  // ---------- boot ----------

  var resizeTimer = null;
  function onResize() {
    if (resizeTimer) clearTimeout(resizeTimer);
    resizeTimer = setTimeout(function () { if (layout) render(); }, 150);
  }
  window.addEventListener('resize', onResize, false);
  window.addEventListener('orientationchange', onResize, false);
  setInterval(tick, 250);

  // Stop the rubber-band page bounce; a page with too many tiles still scrolls.
  document.addEventListener('touchmove', function (ev) {
    var n = ev.target;
    while (n && n !== document.body) {
      if (n.classList && n.classList.contains('scroll')) return;
      n = n.parentNode;
    }
    ev.preventDefault();
  }, false);

  if (preview) {
    // Instructions from the editor (same origin only).
    window.addEventListener('message', function (ev) {
      if (ev.origin !== window.location.origin || !ev.data) return;
      var m = ev.data;
      if (m.pad === 'reload') {
        if (has(m.page)) pageIndex = m.page;
        if (m.hasOwnProperty('selected')) selectedId = m.selected;
        reloadLayout();
      } else if (m.pad === 'show') {
        selectedId = m.selected;
        if (layout && has(m.page) && m.page !== pageIndex && m.page < layout.pages.length) { pageIndex = m.page; render(); }
        else if (live) { for (var id in live.tiles) if (live.tiles.hasOwnProperty(id)) toggle(live.tiles[id], 'sel', id === selectedId); }
      }
    }, false);
    Kit.applyTheme(document, 'slate', true);
    start();
  } else {
    Kit.applyTheme(document, 'slate', true);
    if (token) start(); else showPairing();
  }
})();
