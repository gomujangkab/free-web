/* PadDeck button editor. Runs in the PC's own browser, so modern JavaScript is fine here. */
(() => {
  'use strict';

  const Kit = window.PadKit;
  const $ = (id) => document.getElementById(id);
  const key = (/[#&]k=([0-9A-Fa-f]+)/.exec(location.hash) || [])[1];
  if (!key) { $('blocked').hidden = false; return; }

  const TYPES = [
    ['action', '버튼'], ['clock', '시계'], ['volume', '볼륨 슬라이더'],
    ['nowPlaying', '재생 중인 곡'], ['stats', 'CPU · 메모리 · 배터리'], ['timer', '타이머'],
    ['weather', '날씨'], ['network', '네트워크 속도'], ['photos', '사진 슬라이드쇼'], ['screen', 'PC 화면 보기'], ['label', '글자 타일'],
  ];
  const ACTIONS = [
    ['media.playPause', '재생 / 정지'], ['media.next', '다음 곡'], ['media.prev', '이전 곡'],
    ['volume.up', '볼륨 올리기'], ['volume.down', '볼륨 내리기'], ['volume.mute', '스피커 음소거'],
    ['mic.toggle', '마이크 켜기 / 끄기'],
    ['launch', '프로그램 · 파일 · 폴더 열기'], ['open', '웹 주소 열기'],
    ['hotkey', '키보드 단축키 누르기'], ['text', '글자 입력하기'],
    ['system.lock', '화면 잠금'], ['system.displayOff', '모니터 끄기'],
    ['system.sleep', 'PC 절전'], ['system.hibernate', 'PC 최대 절전'],
    ['system.shutdown', 'PC 종료'], ['system.restart', 'PC 다시 시작'],
    ['system.darkMode', '다크 모드 전환'], ['system.keepAwake', '절전 방지 켜기 / 끄기'],
    ['audio.nextOutput', '소리 출력 장치 바꾸기'],
    ['page', '다른 페이지로 이동'], ['macro', '매크로 (여러 동작 차례로)'],
  ];
  const STEP_ACTIONS = ACTIONS.filter(([a]) => a !== 'macro' && a !== 'page');
  const ZONES = [
    ['', 'PC와 같은 시간'], ['Asia/Seoul', '서울'], ['Asia/Tokyo', '도쿄'], ['Asia/Shanghai', '베이징 · 상하이'],
    ['Asia/Hong_Kong', '홍콩'], ['Asia/Singapore', '싱가포르'], ['Asia/Bangkok', '방콕'], ['Asia/Ho_Chi_Minh', '호치민'],
    ['Asia/Kolkata', '인도'], ['Asia/Dubai', '두바이'], ['Europe/Istanbul', '이스탄불'], ['Europe/Moscow', '모스크바'],
    ['Europe/Berlin', '베를린'], ['Europe/Paris', '파리'], ['Europe/London', '런던'],
    ['America/Sao_Paulo', '상파울루'], ['America/New_York', '뉴욕'], ['America/Chicago', '시카고'],
    ['America/Denver', '덴버'], ['America/Los_Angeles', '로스앤젤레스'], ['America/Vancouver', '밴쿠버'],
    ['Pacific/Honolulu', '호놀룰루'], ['Pacific/Auckland', '오클랜드'], ['Australia/Sydney', '시드니'], ['UTC', 'UTC'],
  ];
  const SEOUL = { city: '서울', lat: 37.57, lon: 126.98 };
  const PICTURES = '%USERPROFILE%\\Pictures';
  const PRESETS = [
    ['버튼 (빈 버튼)', { label: '새 버튼', icon: 'star', action: 'media.playPause' }],
    ['재생 / 정지', { label: '재생 / 정지', icon: 'play', action: 'media.playPause', color: 'blue' }],
    ['이전 곡', { label: '이전 곡', icon: 'prev', action: 'media.prev' }],
    ['다음 곡', { label: '다음 곡', icon: 'next', action: 'media.next' }],
    ['볼륨 올리기', { label: '볼륨 +', icon: 'volUp', action: 'volume.up' }],
    ['볼륨 내리기', { label: '볼륨 −', icon: 'volDown', action: 'volume.down' }],
    ['음소거', { label: '음소거', icon: 'mute', action: 'volume.mute' }],
    ['마이크', { label: '마이크', icon: 'mic', action: 'mic.toggle' }],
    ['프로그램 열기', { label: '메모장', icon: 'app', action: 'launch', target: 'notepad.exe' }],
    ['웹 주소 열기', { label: '웹사이트', icon: 'link', action: 'open', target: 'https://www.google.com' }],
    ['웹: 유튜브', { label: '유튜브', icon: 'video', action: 'open', target: 'https://www.youtube.com', color: 'red' }],
    ['웹: 넷플릭스', { label: '넷플릭스', icon: 'video', action: 'open', target: 'https://www.netflix.com', color: 'red' }],
    ['웹: 티빙', { label: '티빙', icon: 'video', action: 'open', target: 'https://www.tving.com', color: 'pink' }],
    ['웹: 쿠팡플레이', { label: '쿠팡플레이', icon: 'video', action: 'open', target: 'https://www.coupangplay.com', color: 'blue' }],
    ['웹: 디즈니+', { label: '디즈니+', icon: 'video', action: 'open', target: 'https://www.disneyplus.com', color: 'purple' }],
    ['웹: 유튜브 뮤직', { label: '유튜브 뮤직', icon: 'play', action: 'open', target: 'https://music.youtube.com', color: 'red' }],
    ['웹: 네이버', { label: '네이버', icon: 'link', action: 'open', target: 'https://www.naver.com', color: 'green' }],
    ['영상: 재생 / 멈춤 (스페이스)', { label: '재생 / 멈춤', icon: 'play', action: 'hotkey', keys: 'space' }],
    ['영상: 전체 화면 (F)', { label: '영상 전체 화면', icon: 'monitor', action: 'hotkey', keys: 'f' }],
    ['영상: 10초 뒤로 (←)', { label: '뒤로', icon: 'prev', action: 'hotkey', keys: 'left' }],
    ['영상: 10초 앞으로 (→)', { label: '앞으로', icon: 'next', action: 'hotkey', keys: 'right' }],
    ['단축키: 화면 캡처', { label: '화면 캡처', icon: 'camera', action: 'hotkey', keys: 'win+shift+s' }],
    ['단축키: 복사', { label: '복사', icon: 'copy', action: 'hotkey', keys: 'ctrl+c' }],
    ['단축키: 붙여넣기', { label: '붙여넣기', icon: 'paste', action: 'hotkey', keys: 'ctrl+v' }],
    ['단축키: 실행 취소', { label: '실행 취소', icon: 'keyboard', action: 'hotkey', keys: 'ctrl+z' }],
    ['단축키: 바탕화면 보기', { label: '바탕화면', icon: 'monitor', action: 'hotkey', keys: 'win+d' }],
    ['단축키: 창 전환', { label: '창 전환', icon: 'app', action: 'hotkey', keys: 'alt+tab' }],
    ['글자 입력', { label: '인사말', icon: 'keyboard', action: 'text', text: '안녕하세요' }],
    ['화면 잠금', { label: '화면 잠금', icon: 'lock', action: 'system.lock' }],
    ['모니터 끄기', { label: '모니터 끄기', icon: 'moon', action: 'system.displayOff' }],
    ['PC 절전', { label: '절전', icon: 'power', action: 'system.sleep' }],
    ['PC 최대 절전 (길게 눌러 실행)', { label: '최대 절전', icon: 'power', action: 'system.hibernate', hold: true }],
    ['PC 종료 (길게 눌러 실행)', { label: 'PC 종료', icon: 'power', action: 'system.shutdown', color: 'red', hold: true }],
    ['PC 다시 시작 (길게 눌러 실행)', { label: '다시 시작', icon: 'power', action: 'system.restart', color: 'amber', hold: true }],
    ['다크 모드 전환', { label: '다크 모드', icon: 'moon', action: 'system.darkMode' }],
    ['절전 방지', { label: '절전 방지', icon: 'monitor', action: 'system.keepAwake' }],
    ['소리 출력 장치 바꾸기', { label: '출력 장치', icon: 'volUp', action: 'audio.nextOutput' }],
    ['다른 페이지로 이동', { label: '이동', icon: 'folder', action: 'page', target: '' }],
    ['매크로 (여러 동작 차례로)', { label: '매크로', icon: 'star', action: 'macro', steps: [{ action: 'hotkey', keys: 'ctrl+c', delayMs: 150 }, { action: 'hotkey', keys: 'ctrl+v', delayMs: 150 }] }],
    ['단축키: 작업 관리자', { label: '작업 관리자', icon: 'chip', action: 'hotkey', keys: 'ctrl+shift+esc' }],
    ['단축키: 창 닫기', { label: '창 닫기', icon: 'keyboard', action: 'hotkey', keys: 'alt+f4', hold: true }],
    ['단축키: 새로 고침', { label: '새로 고침', icon: 'keyboard', action: 'hotkey', keys: 'f5' }],
    ['단축키: 전체 화면', { label: '전체 화면', icon: 'monitor', action: 'hotkey', keys: 'f11' }],
    ['단축키: 가상 데스크톱 →', { label: '다음 데스크톱', icon: 'monitor', action: 'hotkey', keys: 'ctrl+win+right' }],
    ['단축키: 이모지 창', { label: '이모지', icon: 'star', action: 'hotkey', keys: 'win+period' }],
    ['위젯: 시계', { type: 'clock', span: 2 }],
    ['위젯: 볼륨 슬라이더', { type: 'volume', span: 2, label: '볼륨' }],
    ['위젯: 재생 중인 곡', { type: 'nowPlaying', span: 2 }],
    ['위젯: CPU · 메모리', { type: 'stats', span: 2 }],
    ['위젯: 타이머', { type: 'timer', label: '집중', minutes: 25 }],
    ['위젯: 날씨', Object.assign({ type: 'weather', span: 2 }, SEOUL)],
    ['위젯: 세계 시계 (뉴욕)', { type: 'clock', span: 2, label: '뉴욕', timeZone: 'America/New_York' }],
    ['위젯: 네트워크 속도', { type: 'network', span: 2 }],
    ['위젯: PC 화면 보기 (보기 전용)', { type: 'screen', span: 2, seconds: 2 }],
    ['위젯: 사진 슬라이드쇼', { type: 'photos', span: 2, folder: PICTURES, seconds: 15 }],
    ['위젯: 글자 타일', { type: 'label', label: '메모', span: 2 }],
  ];

  let cfg = null;        // the config being edited
  let page = 0;          // page shown
  let sel = null;        // index of the selected tile on that page, or null
  let apps = null;       // installed programs, loaded on first use
  let saveTimer = null;
  let saving = false, again = false;

  const frame = $('preview');
  const status = $('status');

  const api = (method, path, body) => fetch(path, {
    method,
    headers: Object.assign({ 'X-Pad-Admin': key }, body ? { 'Content-Type': 'application/json' } : {}),
    body: body ? JSON.stringify(body) : undefined,
  });

  const setStatus = (text, kind) => { status.textContent = text; status.className = kind || ''; };
  const selId = () => (sel === null ? null : `p${page}t${sel}`);
  const tell = (msg) => frame.contentWindow && frame.contentWindow.postMessage(msg, location.origin);

  // ----- saving -----

  function changed() {
    setStatus('저장 중…', 'busy');
    clearTimeout(saveTimer);
    saveTimer = setTimeout(save, 350);
  }

  async function save() {
    if (saving) { again = true; return; }
    saving = true;
    try {
      const res = await api('PUT', '/api/admin/config', cfg);
      if (res.ok) {
        setStatus('저장됨 · 태블릿에 반영되었습니다');
        tell({ pad: 'reload', page, selected: selId() });
      } else {
        const data = await res.json().catch(() => ({}));
        setStatus('저장되지 않음: ' + (data.error || '알 수 없는 오류'), 'bad');
      }
    } catch (e) {
      setStatus('PadDeck에 연결할 수 없습니다. 실행 중인지 확인하세요.', 'bad');
    }
    saving = false;
    if (again) { again = false; save(); }
  }

  // ----- small DOM helpers -----

  function h(tag, props, ...kids) {
    const e = document.createElement(tag);
    Object.assign(e, props || {});
    for (const k of kids) if (k !== null && k !== undefined) e.append(k);
    return e;
  }
  const field = (title, ...kids) => h('label', { className: 'field' }, h('span', { textContent: title }), ...kids);
  const group = (title, ...kids) => h('div', { className: 'field' }, h('span', { textContent: title }), ...kids);
  const options = (select, pairs, value) => {
    select.replaceChildren(...pairs.map(([v, t]) => h('option', { value: v, textContent: t })));
    select.value = value;
    return select;
  };

  // ----- top bar and pages -----

  function renderTop() {
    options($('theme'), Object.keys(Kit.THEMES).filter((k) => k !== 'dark').map((k) => [k, Kit.THEMES[k].name]),
      cfg.theme === 'dark' || !Kit.THEMES[cfg.theme] ? 'slate' : cfg.theme);
    options($('columns'), [2, 3, 4, 5, 6, 7, 8].map((n) => [String(n), n + '칸']), String(cfg.columns));
    $('rounded').checked = cfg.rounded !== false;
    $('fullscreen').checked = cfg.fullscreen !== false;
  }

  function renderTabs() {
    $('tabs').replaceChildren(...cfg.pages.map((p, i) => h('button', {
      type: 'button', className: i === page ? 'on' : '', textContent: p.name || String(i + 1),
      onclick: () => { page = i; sel = null; renderTabs(); renderPanel(); tell({ pad: 'show', page, selected: null }); },
    })));
    $('page-left').disabled = page === 0;
    $('page-right').disabled = page === cfg.pages.length - 1;
    $('page-del').disabled = cfg.pages.length === 1;
    $('page-add').disabled = cfg.pages.length >= 12;
  }

  $('theme').onchange = (e) => { cfg.theme = e.target.value; changed(); };
  $('columns').onchange = (e) => {
    cfg.columns = Number(e.target.value);
    for (const p of cfg.pages) for (const t of p.tiles) t.span = Math.min(t.span || 1, cfg.columns);
    renderPanel(); changed();
  };
  $('rounded').onchange = (e) => { cfg.rounded = e.target.checked; changed(); };
  $('fullscreen').onchange = (e) => { cfg.fullscreen = e.target.checked; changed(); };
  $('shape').onchange = (e) => { $('frame-wrap').className = 'shape-' + e.target.value; };

  $('page-add').onclick = () => {
    const name = prompt('새 페이지 이름', '새 페이지');
    if (name === null) return;
    cfg.pages.push({ name: name.trim().slice(0, 20) || '새 페이지', tiles: [] });
    page = cfg.pages.length - 1; sel = null;
    renderTabs(); renderPanel(); changed();
  };
  $('page-rename').onclick = () => {
    const name = prompt('페이지 이름', cfg.pages[page].name);
    if (name === null) return;
    cfg.pages[page].name = name.trim().slice(0, 20);
    renderTabs(); changed();
  };
  $('page-del').onclick = () => {
    const p = cfg.pages[page];
    if (!confirm(`'${p.name}' 페이지와 그 안의 버튼 ${p.tiles.length}개를 삭제할까요?`)) return;
    cfg.pages.splice(page, 1);
    page = Math.min(page, cfg.pages.length - 1); sel = null;
    renderTabs(); renderPanel(); changed();
  };
  const movePage = (d) => {
    const to = page + d;
    if (to < 0 || to >= cfg.pages.length) return;
    [cfg.pages[page], cfg.pages[to]] = [cfg.pages[to], cfg.pages[page]];
    page = to;
    renderTabs(); changed();
  };
  $('page-left').onclick = () => movePage(-1);
  $('page-right').onclick = () => movePage(1);

  options($('preset'), [['', '고르세요…'], ...PRESETS.map(([name], i) => [String(i), name])], '');
  $('preset').onchange = (e) => {
    if (e.target.value === '') return;
    const tile = Object.assign({ type: 'action', span: 1 }, JSON.parse(JSON.stringify(PRESETS[Number(e.target.value)][1])));
    tile.span = Math.min(tile.span, cfg.columns);
    if (tile.action === 'page') { const other = cfg.pages.find((p, i) => i !== page) || cfg.pages[0]; tile.target = other.name; tile.label = other.name || '이동'; }
    e.target.value = '';
    if (cfg.pages[page].tiles.length >= 48) { setStatus('한 페이지에 버튼은 48개까지입니다', 'bad'); return; }
    cfg.pages[page].tiles.push(tile);
    sel = cfg.pages[page].tiles.length - 1;
    renderPanel(); changed();
  };

  // ----- the selected tile -----

  function renderPanel() {
    const panel = $('panel');
    const t = sel === null ? null : cfg.pages[page].tiles[sel];
    if (!t) {
      sel = null;
      panel.replaceChildren(
        h('h2', { textContent: '버튼 설정' }),
        h('p', { className: 'none', textContent: '왼쪽 미리보기에서 고칠 버튼을 누르세요. 새 버튼은 아래 "버튼 추가"에서 고릅니다.' }));
      return;
    }
    const set = (prop, value, redraw) => {
      if (value === '' || value === null || value === undefined) delete t[prop]; else t[prop] = value;
      if (redraw) renderPanel();
      changed();
    };
    const text = (prop, placeholder, max) => h('input', {
      type: 'text', value: t[prop] || '', placeholder: placeholder || '', maxLength: max || 200,
      oninput: (e) => set(prop, e.target.value),
    });
    const kids = [h('h2', { textContent: '버튼 설정' })];

    kids.push(field('종류', options(h('select', {
      onchange: (e) => {
        t.type = e.target.value;
        if (t.type === 'action' && !t.action) t.action = 'media.playPause';
        if (t.type === 'timer' && !t.minutes) t.minutes = 25;
        if (t.type === 'weather' && (t.lat === undefined || t.lat === null)) Object.assign(t, SEOUL);
        if (t.type === 'photos' && !t.folder) { t.folder = PICTURES; t.seconds = 15; }
        if (t.type === 'screen') t.seconds = 2;
        if (t.type !== 'action' && t.type !== 'timer' && t.type !== 'label' && (t.span || 1) < 2) t.span = Math.min(2, cfg.columns);
        renderPanel(); changed();
      },
    }), TYPES, t.type || 'action')));

    if (['action', 'volume', 'timer', 'label'].includes(t.type))
      kids.push(field(t.type === 'label' ? '글자' : '이름', text('label', '버튼에 보일 글자', 40)));

    if (t.type === 'clock') {
      kids.push(field('시간대', options(h('select', {
        onchange: (e) => {
          const zone = ZONES.find(([z]) => z === e.target.value);
          if (zone[0]) { t.timeZone = zone[0]; t.label = zone[1]; } else { delete t.timeZone; delete t.label; }
          renderPanel(); changed();
        },
      }), ZONES, t.timeZone || '')));
      kids.push(field('표시할 이름 (선택)', text('label', '예: 서울', 40)));
      kids.push(h('label', { className: 'field check' }, h('input', {
        type: 'checkbox', checked: t.hour12 === true, onchange: (e) => set('hour12', e.target.checked ? true : null),
      }), ' 오전/오후 12시간제로 표시'));
    }

    if (t.type === 'weather') {
      const q = h('input', { type: 'text', placeholder: '도시 이름 (예: 부산, Tokyo)', maxLength: 60 });
      const results = h('select', { hidden: true });
      const find = h('button', { type: 'button', textContent: '찾기' });
      const search = async () => {
        if (!q.value.trim()) return;
        find.disabled = true;
        let list = [];
        try {
          const res = await api('GET', '/api/admin/places?q=' + encodeURIComponent(q.value.trim()));
          list = res.ok ? await res.json() : [];
        } catch (e) { /* shown as no result */ }
        find.disabled = false;
        results.hidden = false;
        options(results, [['', list.length ? '검색 결과에서 고르세요…' : '찾지 못했습니다 (PC의 인터넷 연결 확인)'],
          ...list.map((pl, i) => [String(i), pl.region ? `${pl.name} (${pl.region})` : pl.name])], '');
        results.onchange = () => {
          const pl = list[Number(results.value)];
          if (!pl) return;
          t.city = pl.name.slice(0, 40); t.lat = pl.lat; t.lon = pl.lon;
          renderPanel(); changed();
        };
      };
      find.onclick = search;
      q.onkeydown = (e) => { if (e.key === 'Enter') { e.preventDefault(); search(); } };
      kids.push(group('도시', h('p', { className: 'none', style: 'margin:0 0 6px', textContent: '지금: ' + (t.city || '선택 안 됨') }),
        h('div', { className: 'row' }, q, find), results,
        h('small', { textContent: '날씨는 PC가 인터넷(Open-Meteo)에서 가져옵니다. 도시 위치만 전송됩니다.' })));
    }

    if (t.type === 'photos') {
      kids.push(field('사진 폴더 (PC의 경로)', text('folder', '예: C:\\Users\\이름\\Pictures', 400),
        h('small', { textContent: '이 폴더 바로 안에 있는 jpg, png, gif, webp, bmp 파일을 차례로 보여 줍니다.' })));
      kids.push(field('사진 한 장당 시간 (초)', h('input', {
        type: 'number', min: 5, max: 3600, value: t.seconds || 15,
        oninput: (e) => set('seconds', Math.max(5, Math.min(3600, Number(e.target.value) || 15))),
      })));
    }
    if (t.type === 'screen') {
      kids.push(field('새로 고침 간격 (초)', h('input', {
        type: 'number', min: 1, max: 60, value: t.seconds || 2,
        oninput: (e) => set('seconds', Math.max(1, Math.min(60, Number(e.target.value) || 2))),
      })));
      kids.push(h('p', { className: 'none', textContent: 'PC의 주 모니터 화면을 보여 줍니다. 타일을 누르면 크게 보고, 다시 누르면 닫힙니다. 보기 전용이라 태블릿에서 PC를 조종할 수는 없습니다. 연결된 태블릿에 PC 화면이 그대로 보이므로, 보이면 안 되는 내용이 있을 때는 이 타일을 빼 주세요.' }));
    }
    if (t.type === 'network')
      kids.push(h('p', { className: 'none', textContent: 'PC의 인터넷 받기/보내기 속도를 보여 줍니다.' }));
    if (t.type === 'stats')
      kids.push(h('p', { className: 'none', textContent: 'CPU와 메모리 사용률을 보여 줍니다. 노트북이면 배터리도 함께 나옵니다.' }));

    if (t.type === 'timer')
      kids.push(field('시간 (분)', h('input', {
        type: 'number', min: 1, max: 600, value: t.minutes || 25,
        oninput: (e) => set('minutes', Math.max(1, Math.min(600, Number(e.target.value) || 25))),
      }), h('small', { textContent: '태블릿에서 누르면 시작/멈춤, 길게 누르면 초기화됩니다.' })));
    if (t.type === 'nowPlaying')
      kids.push(h('p', { className: 'none', textContent: 'PC에서 재생 중인 곡 제목을 보여 줍니다. 누르면 재생/정지됩니다.' }));

    if (t.type === 'action') {
      kids.push(field('동작', options(h('select', { onchange: (e) => set('action', e.target.value, true) }), ACTIONS, t.action)));

      if (t.action === 'launch') {
        const pick = h('select', {
          onchange: (e) => {
            const app = apps[Number(e.target.value)];
            if (!app) return;
            t.target = app.target;
            t.label = app.name.slice(0, 40);
            delete t.args;
            renderPanel(); changed();
          },
        });
        const fill = () => options(pick, [['', apps.length ? '설치된 프로그램에서 고르기…' : '목록을 불러올 수 없습니다'],
          ...apps.map((a, i) => [String(i), a.name])], '');
        if (apps) fill();
        else {
          options(pick, [['', '불러오는 중…']], '');
          api('GET', '/api/admin/apps').then((r) => (r.ok ? r.json() : [])).catch(() => [])
            .then((list) => { apps = list; fill(); });
        }
        kids.push(field('열 대상', pick));
        kids.push(field('직접 입력', text('target', '예: notepad.exe 또는 C:\\폴더\\파일.xlsx', 400),
          h('small', { textContent: '프로그램 이름, 파일, 폴더 경로를 넣을 수 있습니다.' })));
        kids.push(field('추가 인수 (선택)', text('args', '', 400)));
      }
      if (t.action === 'open')
        kids.push(field('웹 주소', text('target', 'https://', 400)));
      if (t.action === 'hotkey') {
        const input = text('keys', '예: ctrl+shift+s', 60);
        const rec = h('button', { type: 'button', textContent: '키 눌러서 입력' });
        rec.onclick = () => {
          rec.textContent = '지금 단축키를 누르세요…';
          const onKey = (e) => {
            e.preventDefault(); e.stopPropagation();
            const name = keyName(e);
            if (!name) return; // only modifiers so far
            const combo = [e.ctrlKey && 'ctrl', e.shiftKey && 'shift', e.altKey && 'alt', e.metaKey && 'win', name].filter(Boolean).join('+');
            window.removeEventListener('keydown', onKey, true);
            rec.textContent = '키 눌러서 입력';
            input.value = combo;
            set('keys', combo);
          };
          window.addEventListener('keydown', onKey, true);
        };
        kids.push(group('단축키', h('div', { className: 'row' }, input, rec),
          h('small', { textContent: 'ctrl, shift, alt, win 과 키를 + 로 잇습니다. 예: win+d, alt+f4, ctrl+shift+esc. Windows 키가 들어간 조합은 직접 적어 주세요.' })));
      }
      if (t.action === 'text')
        kids.push(field('입력할 글자', h('textarea', {
          value: t.text || '', maxLength: 500, oninput: (e) => set('text', e.target.value),
        }), h('small', { textContent: '버튼을 누르면 PC에서 커서가 있는 곳에 이 글자가 입력됩니다. 비밀번호는 넣지 마세요.' })));

      if (t.action === 'page') {
        const names = cfg.pages.map((p) => p.name).filter((n, i) => n && i !== page);
        kids.push(field('이동할 페이지', options(h('select', { onchange: (e) => set('target', e.target.value) }),
          [['', '고르세요…'], ...names.map((n) => [n, n])], names.includes(t.target) ? t.target : '')));
      }
      if (t.action === 'audio.nextOutput')
        kids.push(h('p', { className: 'none', textContent: '누를 때마다 스피커 → 헤드폰처럼 다음 출력 장치로 바뀌고, 버튼에 장치 이름이 표시됩니다.' }));
      if (t.action === 'system.keepAwake')
        kids.push(h('p', { className: 'none', textContent: '켜 두면 PC가 절전으로 들어가거나 화면이 꺼지지 않습니다. PadDeck을 끄면 풀립니다.' }));
      if (t.action === 'macro') kids.push(macroEditor(t));
      kids.push(h('label', { className: 'field check' }, h('input', {
        type: 'checkbox', checked: t.hold === true, onchange: (e) => set('hold', e.target.checked ? true : null),
      }), ' 길게 눌러야 실행 (실수 방지)'));
    }

    if (t.type === 'action' || t.type === 'label') {
      // icon
      const icons = h('div', { className: 'icons' });
      const none = h('button', { type: 'button', textContent: '없음', className: t.icon ? '' : 'on', onclick: () => set('icon', null, true) });
      none.style.gridColumn = 'span 2';
      icons.append(none);
      for (const name of Object.keys(Kit.ICONS)) {
        const b = h('button', { type: 'button', title: name, className: t.icon === name ? 'on' : '', onclick: () => set('icon', name, true) });
        b.append(Kit.iconNode(document, name, 18));
        icons.append(b);
      }
      const custom = Kit.ICONS.hasOwnProperty(t.icon || '') ? '' : (t.icon || '');
      kids.push(group('아이콘', icons, h('div', { className: 'row', style: 'margin-top:6px' }, h('input', {
        type: 'text', value: custom, placeholder: '또는 이모지·글자 (예: 🎵, A)', maxLength: 16,
        onchange: (e) => set('icon', e.target.value.trim() || null, true),
      }))));
    }

    // colour
    const sw = h('div', { className: 'swatches' });
    sw.append(h('button', { type: 'button', title: '기본색', className: 'plain' + (t.color ? '' : ' on'), onclick: () => set('color', null, true) }));
    for (const [name, hex] of Object.entries(Kit.COLORS)) {
      const b = h('button', { type: 'button', title: name, className: t.color === name ? 'on' : '', onclick: () => set('color', name, true) });
      b.style.background = hex;
      sw.append(b);
    }
    const isHex = /^#[0-9a-fA-F]{6}$/.test(t.color || '');
    sw.append(h('input', { type: 'color', title: '직접 고르기', value: isHex ? t.color : '#2563c9', className: isHex ? 'on' : '', onchange: (e) => set('color', e.target.value, true) }));
    kids.push(group('색', sw));

    // width
    const spans = h('div', { className: 'spans' });
    for (let n = 1; n <= cfg.columns; n++)
      spans.append(h('button', { type: 'button', textContent: String(n), className: (t.span || 1) === n ? 'on' : '', onclick: () => set('span', n, true) }));
    kids.push(group('너비 (칸)', spans));

    // order / move / delete
    const tiles = cfg.pages[page].tiles;
    const move = (d) => {
      const to = sel + d;
      if (to < 0 || to >= tiles.length) return;
      [tiles[sel], tiles[to]] = [tiles[to], tiles[sel]];
      sel = to;
      renderPanel(); changed();
    };
    const tools = h('div', { className: 'tools' },
      h('button', { type: 'button', textContent: '◀ 앞으로', disabled: sel === 0, onclick: () => move(-1) }),
      h('button', { type: 'button', textContent: '뒤로 ▶', disabled: sel === tiles.length - 1, onclick: () => move(1) }),
      h('button', {
        type: 'button', textContent: '복제', onclick: () => {
          if (tiles.length >= 48) return;
          tiles.splice(sel + 1, 0, JSON.parse(JSON.stringify(t)));
          sel += 1; renderPanel(); changed();
        },
      }),
      h('button', {
        type: 'button', className: 'danger', textContent: '삭제', onclick: () => {
          tiles.splice(sel, 1); sel = null; renderPanel(); changed();
        },
      }));
    if (cfg.pages.length > 1) {
      const dest = options(h('select', {
        onchange: (e) => {
          if (e.target.value === '') return;
          const to = Number(e.target.value);
          if (cfg.pages[to].tiles.length >= 48) return;
          cfg.pages[to].tiles.push(tiles.splice(sel, 1)[0]);
          page = to; sel = cfg.pages[to].tiles.length - 1;
          renderTabs(); renderPanel(); changed();
        },
      }), [['', '다른 페이지로 옮기기…'], ...cfg.pages.map((p, i) => [String(i), p.name || String(i + 1)]).filter(([i]) => Number(i) !== page)], '');
      tools.append(dest);
    }
    kids.push(tools);
    panel.replaceChildren(...kids);
  }

  // The list of steps of a macro button.
  function macroEditor(t) {
    t.steps = t.steps || [];
    const box = h('div', { className: 'field' }, h('span', { textContent: '차례로 실행할 동작' }));
    t.steps.forEach((step, i) => {
      const setStep = (prop, value) => {
        if (value === '' || value === null || value === undefined) delete step[prop]; else step[prop] = value;
        changed();
      };
      const input = (prop, placeholder) => h('input', {
        type: 'text', value: step[prop] || '', placeholder, maxLength: 400, oninput: (e) => setStep(prop, e.target.value),
      });
      const row = h('div', { className: 'step' });
      row.append(h('div', { className: 'row' },
        h('b', { textContent: String(i + 1) }),
        options(h('select', {
          onchange: (e) => { step.action = e.target.value; renderPanel(); changed(); },
        }), STEP_ACTIONS, step.action),
        h('button', { type: 'button', textContent: '▲', title: '위로', disabled: i === 0, onclick: () => { [t.steps[i - 1], t.steps[i]] = [t.steps[i], t.steps[i - 1]]; renderPanel(); changed(); } }),
        h('button', { type: 'button', textContent: '▼', title: '아래로', disabled: i === t.steps.length - 1, onclick: () => { [t.steps[i + 1], t.steps[i]] = [t.steps[i], t.steps[i + 1]]; renderPanel(); changed(); } }),
        h('button', { type: 'button', textContent: '✕', title: '단계 삭제', className: 'danger', onclick: () => { t.steps.splice(i, 1); renderPanel(); changed(); } })));
      if (step.action === 'launch') row.append(input('target', '프로그램 · 파일 · 폴더'), input('args', '추가 인수 (선택)'));
      if (step.action === 'open') row.append(input('target', 'https://'));
      if (step.action === 'hotkey') row.append(input('keys', '예: ctrl+shift+s'));
      if (step.action === 'text') row.append(input('text', '입력할 글자'));
      row.append(h('label', { className: 'row delay' }, '이 동작 뒤 쉬는 시간', h('input', {
        type: 'number', min: 0, max: 10000, step: 50, value: step.delayMs === undefined || step.delayMs === null ? 150 : step.delayMs,
        oninput: (e) => setStep('delayMs', Math.max(0, Math.min(10000, Number(e.target.value) || 0))),
      }), '밀리초'));
      box.append(row);
    });
    box.append(h('button', {
      type: 'button', textContent: '+ 단계 추가', disabled: t.steps.length >= 12,
      onclick: () => { t.steps.push({ action: 'hotkey', keys: 'ctrl+c', delayMs: 150 }); renderPanel(); changed(); },
    }));
    box.append(h('small', { textContent: '프로그램을 연 뒤 다음 동작까지는 쉬는 시간을 1000밀리초(1초) 이상 주는 것이 좋습니다.' }));
    return box;
  }

  // Name of a pressed key in the form the PC understands; null for a lone modifier.
  function keyName(e) {
    const c = e.code;
    if (/^Key[A-Z]$/.test(c)) return c.slice(3).toLowerCase();
    if (/^Digit[0-9]$/.test(c)) return c.slice(5);
    if (/^F([1-9]|1[0-9]|2[0-4])$/.test(c)) return c.toLowerCase();
    const map = {
      Enter: 'enter', Tab: 'tab', Escape: 'esc', Space: 'space', Backspace: 'backspace', Delete: 'delete', Insert: 'insert',
      Home: 'home', End: 'end', PageUp: 'pageup', PageDown: 'pagedown',
      ArrowLeft: 'left', ArrowUp: 'up', ArrowRight: 'right', ArrowDown: 'down', PrintScreen: 'printscreen',
      Equal: 'plus', Minus: 'minus', Comma: 'comma', Period: 'period', Slash: '/', Semicolon: ';',
      BracketLeft: '[', BracketRight: ']', Backquote: '`', Quote: "'", Backslash: '\\',
    };
    return map[c] || null;
  }

  // ----- messages from the preview -----

  window.addEventListener('message', (e) => {
    if (e.origin !== location.origin || e.source !== frame.contentWindow || !e.data) return;
    if (e.data.pad === 'select') {
      const m = /^p(\d+)t(\d+)$/.exec(e.data.id || '');
      if (!m || Number(m[1]) !== page) return;
      sel = Number(m[2]);
      renderPanel();
      tell({ pad: 'show', page, selected: selId() });
    } else if (e.data.pad === 'page' && e.data.index !== page && e.data.index < cfg.pages.length) {
      page = e.data.index; sel = null;
      renderTabs(); renderPanel();
    }
  });

  // ----- start -----

  api('GET', '/api/admin/config').then(async (res) => {
    if (!res.ok) { $('blocked').hidden = false; return; }
    const data = await res.json();
    cfg = data.config;
    renderTop(); renderTabs(); renderPanel();
    frame.src = '/?preview=1#k=' + key;
    if (data.error) setStatus('설정 파일에 오류가 있어 이전 설정을 보여 줍니다: ' + data.error, 'bad');
    else setStatus('바꾸면 바로 저장됩니다', 'busy');
  }).catch(() => { $('blocked').hidden = false; });
})();
