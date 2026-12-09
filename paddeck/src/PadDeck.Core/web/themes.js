/* Shared by the pad and the editor: themes, colours and icons. ES5 only (old tablet browsers). */
(function () {
  'use strict';

  var T = window.PadT || function (s) { return s; };

  var THEMES = {
    slate:  { name: T('슬레이트 (어두움)'), bg: '#12161c', fg: '#eef2f6', tile: '#222a35', track: '#364252', accent: '#3b82f6', tabOn: '#2c3644' },
    light:  { name: T('라이트 (밝음)'),     bg: '#e9edf2', fg: '#1b2430', tile: '#ffffff', track: '#d5dce5', accent: '#2563c9', tabOn: '#ffffff', shadow: true },
    black:  { name: T('블랙 (테두리)'),     bg: '#000000', fg: '#f2f2f2', tile: '#000000', track: '#2c2c2c', accent: '#f2f2f2', tabOn: '#1e1e1e', border: '#444444' },
    sand:   { name: T('샌드 (베이지)'),     bg: '#efe6d8', fg: '#3b2f22', tile: '#fbf6ec', track: '#e0d3bd', accent: '#c2622d', tabOn: '#fbf6ec', shadow: true },
    forest: { name: T('포레스트 (초록)'),   bg: '#0f1f1a', fg: '#e6f2ec', tile: '#1b332b', track: '#2b4a3f', accent: '#4fbf8b', tabOn: '#24443a' },
    grape:  { name: T('그레이프 (보라)'),   bg: '#1a1426', fg: '#efeaf9', tile: '#2a2140', track: '#3d3160', accent: '#a78bfa', tabOn: '#352a52' },

    // retro
    terminal: { name: T('복고 · 초록 터미널'), web: 'pixel', bg: '#020a04', fg: '#46ff7c', tile: '#051409', track: '#0f3a1c', accent: '#46ff7c', tabOn: '#0a2412',
                edge: '1px solid #1c8a41', glow: '0 0 6px rgba(70,255,124,0.55)', radius: 6 },
    amber:    { name: T('복고 · 호박색 모니터'), web: 'pixel', bg: '#0c0600', fg: '#ffb54a', tile: '#170c00', track: '#40260a', accent: '#ffb54a', tabOn: '#2a1803',
                edge: '1px solid #8a5a17', glow: '0 0 6px rgba(255,181,74,0.5)', radius: 6 },
    desk95:   { name: T('복고 · 90년대 컴퓨터'), web: 'pixel', bg: '#0c7f7f', fg: '#101010', tile: '#c3c3c3', track: '#ffffff', accent: '#10107e', tabOn: '#c3c3c3',
                edge: '2px solid #000', edgeColors: '#ffffff #4a4a4a #4a4a4a #ffffff', radius: 0, firm: true },
    lcd:      { name: T('복고 · 올리브 액정'), web: 'pixel', bg: '#8a9a3c', fg: '#1b2a12', tile: '#a3b34a', track: '#75863a', accent: '#1b2a12', tabOn: '#a3b34a',
                edge: '2px solid #33451c', radius: 4 },
    neon:     { name: T('복고 · 80년대 네온'), web: 'heavy', bg: '#14002e', bgCss: 'linear-gradient(160deg,#14002e 0%,#2b0a52 60%,#4a0d57 100%)', fg: '#fbeaff',
                tile: 'rgba(20,0,46,0.72)', track: '#3b1466', accent: '#19e6ff', tabOn: 'rgba(255,61,242,0.25)',
                edge: '2px solid #ff3df2', shadowCss: '0 0 12px rgba(255,61,242,0.55)', glow: '0 0 8px rgba(255,61,242,0.6)' },
    typer:    { name: T('복고 · 타자기 종이'), web: 'serif', bg: '#ddd2b6', fg: '#2c241b', tile: '#f1e8d0', track: '#cdbf9c', accent: '#a5301d', tabOn: '#f1e8d0',
                edge: '2px solid #2c241b', radius: 3 },

    // modern
    glass:    { name: T('현대 · 글래스'), web: 'plex', bg: '#243b8f', bgCss: 'linear-gradient(140deg,#1d2f7a 0%,#5a3fb0 55%,#b0458f 100%)', fg: '#ffffff',
                tile: 'rgba(255,255,255,0.15)', track: 'rgba(255,255,255,0.22)', accent: '#ffffff', tabOn: 'rgba(255,255,255,0.22)',
                edge: '1px solid rgba(255,255,255,0.32)', radius: 22 },
    minimal:  { name: T('현대 · 미니멀 화이트'), web: 'plex', bg: '#ffffff', fg: '#111111', tile: '#f1f1f1', track: '#dcdcdc', accent: '#111111', tabOn: '#ececec' },
    brutal:   { name: T('현대 · 네오 브루탈'), web: 'display', bg: '#ffe45c', fg: '#111111', tile: '#ffffff', track: '#e2e2e2', accent: '#ff5252', tabOn: '#ffffff',
                edge: '3px solid #111111', shadowCss: '5px 5px 0 #111111', radius: 10, firm: true },
    midnight: { name: T('현대 · 미드나이트'), web: 'plex', bg: '#0a0f24', bgCss: 'linear-gradient(170deg,#0a0f24 0%,#16204d 100%)', fg: '#e8edff',
                tile: '#1a2350', track: '#2b3670', accent: '#5eead4', tabOn: '#26306a' },
    sunset:   { name: T('현대 · 선셋'), web: 'display', bg: '#d9534f', bgCss: 'linear-gradient(150deg,#ff9a3c 0%,#f2547d 50%,#7b3fbf 100%)', fg: '#ffffff',
                tile: 'rgba(30,10,40,0.28)', track: 'rgba(255,255,255,0.25)', accent: '#ffe38f', tabOn: 'rgba(30,10,40,0.35)', radius: 22 },
    pastel:   { name: T('현대 · 파스텔'), web: 'round', bg: '#f5eef8', fg: '#4a3f58', tile: '#ffffff', track: '#eadff0', accent: '#e57fb0', tabOn: '#ffffff', shadow: true, radius: 24 },
    memo:     { name: T('손글씨 · 메모지'), web: 'hand', grow: 1.3, spacing: '-0.05em', bg: '#c9a877', fg: '#3a3020', tile: '#fff3a8', track: '#e6d67a', accent: '#e0533d', tabOn: '#fff3a8',
                shadowCss: '2px 3px 0 rgba(60,40,10,0.28)', radius: 4 }
  };
  THEMES.dark = THEMES.slate; // older config files

  var COLORS = {
    blue: '#2563c9', green: '#1f8a55', red: '#c23a3a', amber: '#c98a12',
    purple: '#7450c4', teal: '#0f8b8d', pink: '#c2417f'
  };

  var ICONS = {
    play: 'M3 4l9 8-9 8zM14 4h3v16h-3zM19 4h3v16h-3z',
    next: 'M4 4l10 8-10 8zM16 4h3v16h-3z',
    prev: 'M20 4L10 12l10 8zM5 4h3v16H5z',
    volUp: 'M3 9h4l6-5v16l-6-5H3zM16 8h2v8h-2zM20 5h2v14h-2z',
    volDown: 'M3 9h4l6-5v16l-6-5H3zM16 8h2v8h-2z',
    mute: 'M3 9h4l6-5v16l-6-5H3zM15.3 9.7l1.4-1.4L19 10.6l2.3-2.3 1.4 1.4-2.3 2.3 2.3 2.3-1.4 1.4-2.3-2.3-2.3 2.3-1.4-1.4 2.3-2.3z',
    mic: 'M12 2a3 3 0 0 1 3 3v7a3 3 0 0 1-6 0V5a3 3 0 0 1 3-3zM5 11h2a5 5 0 0 0 10 0h2a7 7 0 0 1-6 6.9V21h3v2H8v-2h3v-3.1A7 7 0 0 1 5 11z',
    music: 'M9 4l11-2v13.5a3 3 0 1 1-2-2.83V6.4l-7 1.3v9.8a3 3 0 1 1-2-2.83z',
    lock: 'M7 10V7a5 5 0 0 1 10 0v3h1.5a1.5 1.5 0 0 1 1.5 1.5v9a1.5 1.5 0 0 1-1.5 1.5h-13A1.5 1.5 0 0 1 4 20.5v-9A1.5 1.5 0 0 1 5.5 10zm2 0h6V7a3 3 0 0 0-6 0z',
    power: 'M11 2h2v10h-2zM7.1 5.3l1.4 1.4a6 6 0 1 0 7 0l1.4-1.4a8 8 0 1 1-9.8 0z',
    moon: 'M20 14.5A8.5 8.5 0 1 1 9.5 4a7 7 0 0 0 10.500 10.500z',
    monitor: 'M3 4h18v12H3zM5 6v8h14V6zM9 18h6v2H9z',
    camera: 'M4 7h3l2-3h6l2 3h3v13H4zM12 9.5a4 4 0 1 0 0 8 4 4 0 0 0 0-8z',
    keyboard: 'M2 6h20v12H2zM5 9h2v2H5zM9 9h2v2H9zM13 9h2v2h-2zM17 9h2v2h-2zM7 14h10v2H7z',
    copy: 'M8 3h12v14H8zM4 7h2v12h10v2H4z',
    paste: 'M5 4h4V2h6v2h4v18H5zM8 9h8v2H8zM8 13h8v2H8zM8 17h5v2H8z',
    app: 'M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z',
    folder: 'M3 5h7l2 2h9v12H3z',
    link: 'M12 2a10 10 0 1 0 0 20 10 10 0 0 0 0-20zm0 2c1.2 0 2.6 2.2 3 6H9c.4-3.8 1.8-6 3-6zM4.3 10a8 8 0 0 1 4-5.2C7.6 6.2 7.2 8 7 10zm0 4H7c.2 2 .6 3.8 1.3 5.2a8 8 0 0 1-4-5.2zM9 14h6c-.4 3.8-1.8 6-3 6s-2.600-2.200-3-6zm8 0h2.7a8 8 0 0 1-4 5.2c.7-1.4 1.1-3.2 1.3-5.200zm0-4c-.2-2-.6-3.8-1.3-5.2a8 8 0 0 1 4 5.2z',
    search: 'M10 3a7 7 0 1 0 4.3 12.5l5 5 1.4-1.4-5-5A7 7 0 0 0 10 3zm0 2a5 5 0 1 1 0 10 5 5 0 0 1 0-10z',
    home: 'M12 3l9 8h-3v9h-4v-6h-4v6H6v-9H3z',
    mail: 'M3 5h18v14H3zM5 8.2V17h14V8.2l-7 5z',
    chat: 'M3 4h18v12H9l-5 4v-4H3z',
    video: 'M3 6h12v12H3zM16 10l5-3v10l-5-3z',
    timer: 'M9 1h6v2H9zM12 5a8.5 8.5 0 1 0 0 17 8.5 8.5 0 0 0 0-17zM11 8h2v6h-2z',
    chip: 'M6 6h12v12H6zM9 9v6h6V9zM9 2h2v3H9zM13 2h2v3h-2zM9 19h2v3H9zM13 19h2v3h-2zM2 9h3v2H2zM2 13h3v2H2zM19 9h3v2h-3zM19 13h3v2h-3z',
    star: 'M12 2l3 6.5 7 .9-5.1 4.9 1.3 7-6.2-3.4-6.2 3.4 1.3-7L2 9.4l7-.9z',
    gear: 'M10.5 2h3l.5 2.6 1.7.7 2.2-1.5 2.1 2.1-1.5 2.2.7 1.7 2.600.500v3l-2.6.5-.7 1.700 1.500 2.200-2.100 2.100-2.200-1.500-1.700.700-.500 2.600h-3l-.500-2.600-1.700-.700-2.200 1.500-2.100-2.100 1.500-2.200-.700-1.700L2 13.500v-3l2.600-.500.700-1.700-1.500-2.200 2.100-2.100 2.200 1.500 1.700-.700zM12 8.500a3.500 3.500 0 1 0 0 7 3.500 3.500 0 0 0 0-7z'
  };

  // Korean web fonts served by the PC, so every tablet shows the same lettering.
  var SYSTEM = '-apple-system, "Segoe UI", "Apple SD Gothic Neo", "Malgun Gothic", Roboto, "Helvetica Neue", sans-serif';
  var FONTS = { pixel: 1, serif: 1, display: 1, heavy: 1, round: 1, hand: 1, plex: 1 };

  function fontCss(t) {
    if (!t.web || !FONTS[t.web]) return '';
    var fam = 'PadFont-' + t.web, src = "src:url(/fonts/pd-" + t.web + ".woff) format('woff');";
    // One file answers for both weights, otherwise the browser fakes a bold on top of it.
    return '@font-face{font-family:"' + fam + '";font-weight:normal;' + src + '}\n'
      + '@font-face{font-family:"' + fam + '";font-weight:bold;' + src + '}\n'
      + 'body{font-family:"' + fam + '",' + SYSTEM + '}\n';
  }

  function theme(name) { return THEMES[name] || THEMES.slate; }
  function has(v) { return v !== undefined && v !== null; }

  function themeCss(name, rounded) {
    var t = theme(name);
    // A theme may set its own corner size; "square corners" still wins.
    var big = has(t.radius) ? t.radius : 18;
    var r = (rounded === false ? Math.min(4, big) : big) + 'px';
    var rs = (rounded === false ? Math.min(3, big) : Math.min(12, big)) + 'px';
    var edge = t.edge ? 'border:' + t.edge + ';' : (t.border ? 'border:1px solid ' + t.border + ';' : '');
    if (t.edgeColors) edge += 'border-color:' + t.edgeColors + (t.firm ? ' !important' : '') + ';';
    else if (t.firm) edge += 'border-color:' + t.fg + ' !important;';
    var shadow = t.shadowCss ? 'box-shadow:' + t.shadowCss + ';' : (t.shadow ? 'box-shadow:0 1px 3px rgba(20,30,50,0.16);' : '');
    return fontCss(t) + [
      'body{background:' + t.bg + ';' + (t.bgCss ? 'background:' + t.bgCss + ';' : '') + 'color:' + t.fg + ';'
        + (t.spacing ? 'letter-spacing:' + t.spacing + ';' : '') + (t.glow ? 'text-shadow:' + t.glow + ';' : '') + '}',
      '.tile{background:' + t.tile + ';border-radius:' + r + ';' + edge + shadow + '}',
      '.track,.bar{background:' + t.track + '}',
      '.fill,.bar i{background:' + t.accent + '}',
      '.timer.running .big,.tile.on svg,.tile.on .sub{color:' + t.accent + ';fill:' + t.accent + '}',
      '.tab.on{background:' + t.tabOn + ';' + edge + '}',
      '.pair .digit,.pair .key{background:' + t.tile + ';border-radius:' + rs + ';' + edge + '}',
      '.tile.sel{box-shadow:0 0 0 3px ' + t.bg + ',0 0 0 6px ' + t.accent + '}'
    ].join('\n');
  }

  function applyTheme(doc, name, rounded) {
    var style = doc.getElementById('pad-theme');
    if (!style) {
      style = doc.createElement('style');
      style.id = 'pad-theme';
      doc.getElementsByTagName('head')[0].appendChild(style);
    }
    while (style.firstChild) style.removeChild(style.firstChild);
    style.appendChild(doc.createTextNode(themeCss(name, rounded)));
  }

  // Readable text colour for a custom background.
  function textOn(hex) {
    var r = parseInt(hex.substr(1, 2), 16), g = parseInt(hex.substr(3, 2), 16), b = parseInt(hex.substr(5, 2), 16);
    return (r * 299 + g * 587 + b * 114) / 1000 > 150 ? '#16181c' : '#ffffff';
  }

  function paintTile(elm, color) {
    var hex = color ? (COLORS[color] || (color.charAt(0) === '#' ? color : null)) : null;
    elm.style.background = hex || '';
    elm.style.color = hex ? textOn(hex) : '';
    elm.style.borderColor = hex || '';
  }

  function iconNode(doc, name, size) {
    if (name && ICONS.hasOwnProperty(name)) {
      var ns = 'http://www.w3.org/2000/svg';
      var svg = doc.createElementNS(ns, 'svg');
      svg.setAttribute('viewBox', '0 0 24 24');
      svg.setAttribute('width', size);
      svg.setAttribute('height', size);
      svg._sz = size;
      var p = doc.createElementNS(ns, 'path');
      p.setAttribute('d', ICONS[name]);
      p.setAttribute('fill-rule', 'evenodd');
      svg.appendChild(p);
      return svg;
    }
    if (name) { // any short text or emoji
      var g = doc.createElement('span');
      g.className = 'glyph';
      g._fs = size * 0.9;
      g.style.fontSize = Math.round(size * 0.9) + 'px';
      g.appendChild(doc.createTextNode(name));
      return g;
    }
    return null;
  }

  window.PadKit = {
    THEMES: THEMES, COLORS: COLORS, ICONS: ICONS,
    applyTheme: applyTheme, paintTile: paintTile, iconNode: iconNode
  };
})();
