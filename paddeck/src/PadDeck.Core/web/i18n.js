/* Korean is the language the code is written in; this file holds the English for each text.
   Loaded after /lang.js (which sets window.PadLang) and before every other script. ES5 only. */
(function () {
  'use strict';

  var EN = {
    // ---- tablet ----
    'PC와 연결': 'Connect to your PC',
    'PC의 PadDeck 창에 표시된 6자리 코드를 입력하세요.': 'Enter the 6-digit code shown in the PadDeck window on your PC.',
    '시도가 너무 많습니다. {n}초 뒤에 새 코드로 다시 해 주세요.': 'Too many tries. Wait {n} seconds, then use the new code.',
    '코드가 맞지 않습니다.': 'That code is not right.',
    'PC에 연결할 수 없습니다.': 'Cannot reach the PC.',
    'PC와 연결이 끊겼습니다. 다시 연결하는 중…': 'Lost the connection to the PC. Reconnecting…',
    '마이크 없음': 'No microphone', '꺼짐': 'Off', '켜짐': 'On', '음소거 중': 'Muted',
    '재생 중인 곡 없음': 'Nothing playing', '재생 중': 'Playing', '일시정지': 'Paused',
    '날씨 정보를 기다리는 중': 'Waiting for the weather',
    '끝! 눌러서 초기화': 'Done! Tap to reset', '진행 중': 'Running', '멈춤 · 길게 눌러 초기화': 'Paused · hold to reset', '눌러서 시작': 'Tap to start',
    '폴더에 사진이 없습니다': 'No pictures in the folder',
    'PC 화면을 볼 수 없습니다 (잠금 화면)': 'The PC screen cannot be shown (lock screen)',
    'PC 화면을 불러올 수 없습니다': 'The PC screen could not be loaded',
    'PC 화면을 불러오는 중': 'Loading the PC screen',
    '볼륨': 'Volume', '버튼을 추가해 보세요': 'Add a button to get started', '버튼이 없습니다': 'No buttons here',
    '날씨': 'Weather', '사진을 불러오는 중': 'Loading pictures', '↓ 받기': '↓ Down', '↑ 보내기': '↑ Up',
    '메모리': 'Memory', '배터리': 'Battery', '타이머': 'Timer', '길게 눌러 실행': 'Hold to run',

    // ---- editor: kinds and actions ----
    '버튼': 'Button', '시계': 'Clock', '볼륨 슬라이더': 'Volume slider', '재생 중인 곡': 'Now playing',
    'CPU · 메모리 · 배터리': 'CPU · memory · battery', '네트워크 속도': 'Network speed', '사진 슬라이드쇼': 'Photo slideshow',
    'PC 화면 보기': 'PC screen', '글자 타일': 'Text tile',
    '재생 / 정지': 'Play / Pause', '다음 곡': 'Next track', '이전 곡': 'Previous track',
    '볼륨 올리기': 'Volume up', '볼륨 내리기': 'Volume down', '스피커 음소거': 'Mute speakers', '마이크 켜기 / 끄기': 'Microphone on / off',
    '프로그램 · 파일 · 폴더 열기': 'Open a program, file or folder', '웹 주소 열기': 'Open a web address',
    '키보드 단축키 누르기': 'Press a keyboard shortcut', '글자 입력하기': 'Type text',
    '화면 잠금': 'Lock screen', '모니터 끄기': 'Display off', 'PC 절전': 'Sleep', 'PC 최대 절전': 'Hibernate',
    'PC 종료': 'Shut down', 'PC 다시 시작': 'Restart', '다크 모드 전환': 'Toggle dark mode', '절전 방지 켜기 / 끄기': 'Keep awake on / off',
    '소리 출력 장치 바꾸기': 'Switch sound output', '다른 페이지로 이동': 'Go to another page', '매크로 (여러 동작 차례로)': 'Macro (several actions in a row)',

    // ---- editor: time zones ----
    'PC와 같은 시간': 'Same as the PC', '서울': 'Seoul', '도쿄': 'Tokyo', '베이징 · 상하이': 'Beijing · Shanghai', '홍콩': 'Hong Kong',
    '싱가포르': 'Singapore', '방콕': 'Bangkok', '호치민': 'Ho Chi Minh City', '인도': 'India', '두바이': 'Dubai', '이스탄불': 'Istanbul',
    '모스크바': 'Moscow', '베를린': 'Berlin', '파리': 'Paris', '런던': 'London', '상파울루': 'São Paulo', '뉴욕': 'New York',
    '시카고': 'Chicago', '덴버': 'Denver', '로스앤젤레스': 'Los Angeles', '밴쿠버': 'Vancouver', '호놀룰루': 'Honolulu',
    '오클랜드': 'Auckland', '시드니': 'Sydney',

    // ---- editor: ready-made buttons ----
    '버튼 (빈 버튼)': 'Button (blank)', '새 버튼': 'New button', '볼륨 +': 'Volume +', '볼륨 −': 'Volume −', '음소거': 'Mute', '마이크': 'Microphone',
    '프로그램 열기': 'Open a program', '메모장': 'Notepad', '웹사이트': 'Website',
    '웹: 유튜브': 'Web: YouTube', '유튜브': 'YouTube', '웹: 넷플릭스': 'Web: Netflix', '넷플릭스': 'Netflix',
    '웹: 티빙': 'Web: TVING', '티빙': 'TVING', '웹: 쿠팡플레이': 'Web: Coupang Play', '쿠팡플레이': 'Coupang Play',
    '웹: 디즈니+': 'Web: Disney+', '디즈니+': 'Disney+', '웹: 유튜브 뮤직': 'Web: YouTube Music', '유튜브 뮤직': 'YouTube Music',
    '웹: 네이버': 'Web: Naver', '네이버': 'Naver',
    '영상: 재생 / 멈춤 (스페이스)': 'Video: play / pause (Space)', '재생 / 멈춤': 'Play / Pause',
    '영상: 전체 화면 (F)': 'Video: full screen (F)', '영상 전체 화면': 'Full screen',
    '영상: 10초 뒤로 (←)': 'Video: back (←)', '뒤로': 'Back', '영상: 10초 앞으로 (→)': 'Video: forward (→)', '앞으로': 'Forward',
    '단축키: 화면 캡처': 'Shortcut: screenshot', '화면 캡처': 'Screenshot', '단축키: 복사': 'Shortcut: copy', '복사': 'Copy',
    '단축키: 붙여넣기': 'Shortcut: paste', '붙여넣기': 'Paste', '단축키: 실행 취소': 'Shortcut: undo', '실행 취소': 'Undo',
    '단축키: 바탕화면 보기': 'Shortcut: show desktop', '바탕화면': 'Desktop', '단축키: 창 전환': 'Shortcut: switch window', '창 전환': 'Switch window',
    '글자 입력': 'Type text', '인사말': 'Greeting', '안녕하세요': 'Hello',
    '절전': 'Sleep', 'PC 최대 절전 (길게 눌러 실행)': 'Hibernate (hold to run)', '최대 절전': 'Hibernate',
    'PC 종료 (길게 눌러 실행)': 'Shut down (hold to run)', 'PC 다시 시작 (길게 눌러 실행)': 'Restart (hold to run)', '다시 시작': 'Restart',
    '다크 모드': 'Dark mode', '절전 방지': 'Keep awake', '출력 장치': 'Output', '이동': 'Go', '매크로': 'Macro',
    '단축키: 작업 관리자': 'Shortcut: Task Manager', '작업 관리자': 'Task Manager', '단축키: 창 닫기': 'Shortcut: close window', '창 닫기': 'Close window',
    '단축키: 새로 고침': 'Shortcut: refresh', '새로 고침': 'Refresh', '단축키: 전체 화면': 'Shortcut: full screen', '전체 화면': 'Full screen',
    '단축키: 가상 데스크톱 →': 'Shortcut: next virtual desktop', '다음 데스크톱': 'Next desktop', '단축키: 이모지 창': 'Shortcut: emoji panel', '이모지': 'Emoji',
    '위젯: 시계': 'Widget: clock', '위젯: 볼륨 슬라이더': 'Widget: volume slider', '위젯: 재생 중인 곡': 'Widget: now playing',
    '위젯: CPU · 메모리': 'Widget: CPU · memory', '위젯: 타이머': 'Widget: timer', '집중': 'Focus', '위젯: 날씨': 'Widget: weather',
    '위젯: 세계 시계 (뉴욕)': 'Widget: world clock (New York)', '위젯: 네트워크 속도': 'Widget: network speed',
    '위젯: PC 화면 보기 (보기 전용)': 'Widget: PC screen (view only)', '위젯: 사진 슬라이드쇼': 'Widget: photo slideshow',
    '위젯: 글자 타일': 'Widget: text tile', '메모': 'Note',

    // ---- editor: page ----
    'PadDeck 버튼 편집': 'PadDeck button editor', '테마': 'Theme', '한 줄 칸 수': 'Columns', '둥근 모서리': 'Rounded corners',
    '태블릿에서 처음 화면을 누를 때 주소창을 숨기고 전체 화면으로 바꿉니다': 'Hides the address bar and goes full screen on the first touch',
    '태블릿 화면 켜 두기': 'Keep tablet screen on',
    'PadDeck을 보여 주는 동안 태블릿 화면이 꺼지지 않게 합니다. 태블릿을 한 번 누른 뒤부터 적용됩니다': 'Keeps the tablet screen from turning off while PadDeck is showing. Starts after the first touch',
    '태블릿 전체 화면': 'Full screen on tablet', '언어': 'Language', '자동 (Windows 언어)': 'Automatic (Windows language)',
    '+ 페이지': '+ Page', '이름 변경': 'Rename', '페이지를 앞으로': 'Move the page earlier', '페이지를 뒤로': 'Move the page later', '페이지 삭제': 'Delete page',
    '태블릿 미리보기': 'Tablet preview', '미리보기 모양': 'Preview shape', '태블릿 가로': 'Tablet, landscape', '태블릿 세로': 'Tablet, portrait', '휴대폰': 'Phone',
    '버튼 추가': 'Add a button',
    '미리보기에서 버튼을 누르면 오른쪽에서 고칠 수 있습니다. 바꾸면 바로 저장되고 태블릿에 반영됩니다.': 'Click a button in the preview to edit it on the right. Changes are saved at once and show up on the tablet.',
    '이 화면은 PC의 작업 표시줄 PadDeck 아이콘 →': 'Open this page from the PadDeck icon in the system tray →',
    '버튼 편집': 'Edit buttons', '으로 열어 주세요.': '',
    '무료 버전 · Pro 키 입력': 'Free version · Enter Pro key',
    '이 PC에서 PadDeck Pro를 쓰고 있습니다': 'PadDeck Pro is on for this PC',
    'PadDeck Pro 키를 입력하면 모든 기능이 열립니다': 'Enter a PadDeck Pro key to open every feature',
    '이 PC에서 PadDeck Pro를 끌까요? 같은 키로 다시 켤 수 있습니다.': 'Turn PadDeck Pro off on this PC? The same key turns it on again.',
    '받은 PadDeck Pro 키를 붙여 넣으세요': 'Paste the PadDeck Pro key you received',
    'PadDeck Pro가 켜졌습니다. 고맙습니다!': 'PadDeck Pro is on. Thank you!',
    '무료 버전으로 바꿨습니다': 'Back to the free version',
    '저장 중…': 'Saving…', '저장됨 · 태블릿에 반영되었습니다': 'Saved · the tablet is up to date', '저장되지 않음: ': 'Not saved: ', '알 수 없는 오류': 'unknown error',
    'PadDeck에 연결할 수 없습니다. 실행 중인지 확인하세요.': 'Cannot reach PadDeck. Check that it is running.',
    '칸': ' columns', '새 페이지 이름': 'Name of the new page', '새 페이지': 'New page', '페이지 이름': 'Page name',
    "'{name}' 페이지와 그 안의 버튼 {n}개를 삭제할까요?": "Delete page '{name}' and its {n} buttons?",
    '고르세요…': 'Choose…', '한 페이지에 버튼은 48개까지입니다': 'A page holds up to 48 buttons',

    // ---- editor: button settings ----
    '버튼 설정': 'Button settings',
    '왼쪽 미리보기에서 고칠 버튼을 누르세요. 새 버튼은 아래 "버튼 추가"에서 고릅니다.': 'Click the button you want to change in the preview on the left. Add new ones with "Add a button" below it.',
    '종류': 'Kind', '글자': 'Text', '이름': 'Name', '버튼에 보일 글자': 'Text shown on the button',
    '시간대': 'Time zone', '표시할 이름 (선택)': 'Name to show (optional)', '예: 서울': 'e.g. Seoul', ' 오전/오후 12시간제로 표시': ' 12-hour clock (AM/PM)',
    '도시 이름 (예: 부산, Tokyo)': 'City name (e.g. London, Tokyo)', '찾기': 'Search', '검색 결과에서 고르세요…': 'Pick from the results…',
    '찾지 못했습니다 (PC의 인터넷 연결 확인)': "Nothing found (check the PC's internet connection)",
    '도시': 'City', '지금: ': 'Now: ', '선택 안 됨': 'none chosen',
    '날씨는 PC가 인터넷(Open-Meteo)에서 가져옵니다. 도시 위치만 전송됩니다.': 'The PC fetches the weather from the internet (Open-Meteo). Only the city location is sent.',
    '사진 폴더 (PC의 경로)': 'Picture folder (path on the PC)', '예: C:\\Users\\이름\\Pictures': 'e.g. C:\\Users\\name\\Pictures',
    '이 폴더 바로 안에 있는 jpg, png, gif, webp, bmp 파일을 차례로 보여 줍니다.': 'Shows the jpg, png, gif, webp and bmp files directly inside this folder, one after another.',
    '사진 한 장당 시간 (초)': 'Seconds per picture', '새로 고침 간격 (초)': 'Refresh every (seconds)',
    'PC의 주 모니터 화면을 보여 줍니다. 타일을 누르면 크게 보고, 다시 누르면 닫힙니다. 보기 전용이라 태블릿에서 PC를 조종할 수는 없습니다. 연결된 태블릿에 PC 화면이 그대로 보이므로, 보이면 안 되는 내용이 있을 때는 이 타일을 빼 주세요.': "Shows the PC's main monitor. Tap the tile to see it large, tap again to close. It is view only: the tablet cannot control the PC. Every connected tablet sees the screen as it is, so remove this tile when something private is on it.",
    'PC의 인터넷 받기/보내기 속도를 보여 줍니다.': "Shows the PC's download and upload speed.",
    'CPU와 메모리 사용률을 보여 줍니다. 노트북이면 배터리도 함께 나옵니다.': 'Shows CPU and memory use, and the battery on a laptop.',
    '시간 (분)': 'Minutes', '태블릿에서 누르면 시작/멈춤, 길게 누르면 초기화됩니다.': 'On the tablet, tap to start or pause and hold to reset.',
    'PC에서 재생 중인 곡 제목을 보여 줍니다. 누르면 재생/정지됩니다.': 'Shows the track playing on the PC. Tap to play or pause.',
    '동작': 'Action', '설치된 프로그램에서 고르기…': 'Choose an installed program…', '목록을 불러올 수 없습니다': 'The list could not be loaded', '불러오는 중…': 'Loading…',
    '열 대상': 'What to open', '직접 입력': 'Type it in', '예: notepad.exe 또는 C:\\폴더\\파일.xlsx': 'e.g. notepad.exe or C:\\folder\\file.xlsx',
    '프로그램 이름, 파일, 폴더 경로를 넣을 수 있습니다.': 'A program name, a file or a folder path.',
    '추가 인수 (선택)': 'Arguments (optional)', '웹 주소': 'Web address', '예: ctrl+shift+s': 'e.g. ctrl+shift+s',
    '키 눌러서 입력': 'Record keys', '지금 단축키를 누르세요…': 'Press the shortcut now…', '단축키': 'Shortcut',
    'ctrl, shift, alt, win 과 키를 + 로 잇습니다. 예: win+d, alt+f4, ctrl+shift+esc. Windows 키가 들어간 조합은 직접 적어 주세요.': 'Join ctrl, shift, alt, win and a key with +. Examples: win+d, alt+f4, ctrl+shift+esc. Type combinations with the Windows key by hand.',
    '입력할 글자': 'Text to type',
    '버튼을 누르면 PC에서 커서가 있는 곳에 이 글자가 입력됩니다. 비밀번호는 넣지 마세요.': 'Pressing the button types this text where the cursor is on the PC. Do not put passwords here.',
    '이동할 페이지': 'Page to go to',
    '누를 때마다 스피커 → 헤드폰처럼 다음 출력 장치로 바뀌고, 버튼에 장치 이름이 표시됩니다.': 'Each press moves to the next output device (speakers → headphones) and the button shows its name.',
    '켜 두면 PC가 절전으로 들어가거나 화면이 꺼지지 않습니다. PadDeck을 끄면 풀립니다.': 'While on, the PC does not sleep or turn the display off. It ends when PadDeck quits.',
    ' 길게 눌러야 실행 (실수 방지)': ' Hold to run (prevents accidents)', '없음': 'None', '아이콘': 'Icon', '또는 이모지·글자 (예: 🎵, A)': 'or an emoji or letter (e.g. 🎵, A)',
    '기본색': 'Default colour', '직접 고르기': 'Pick a colour', '색': 'Colour', '너비 (칸)': 'Width (columns)',
    '◀ 앞으로': '◀ Earlier', '뒤로 ▶': 'Later ▶', '복제': 'Duplicate', '삭제': 'Delete', '다른 페이지로 옮기기…': 'Move to another page…',
    '차례로 실행할 동작': 'Actions to run in order', '위로': 'Up', '아래로': 'Down', '단계 삭제': 'Delete step',
    '프로그램 · 파일 · 폴더': 'Program, file or folder', '이 동작 뒤 쉬는 시간': 'Wait after this action', '밀리초': 'ms', '+ 단계 추가': '+ Add a step',
    '프로그램을 연 뒤 다음 동작까지는 쉬는 시간을 1000밀리초(1초) 이상 주는 것이 좋습니다.': 'After opening a program, wait at least 1000 ms (1 second) before the next action.',
    '설정 파일에 오류가 있어 이전 설정을 보여 줍니다: ': 'The settings file has an error, so the last good settings are shown: ',
    '바꾸면 바로 저장됩니다': 'Changes are saved at once',

    // ---- themes ----
    '슬레이트 (어두움)': 'Slate (dark)', '라이트 (밝음)': 'Light', '블랙 (테두리)': 'Black (outlined)', '샌드 (베이지)': 'Sand',
    '포레스트 (초록)': 'Forest', '그레이프 (보라)': 'Grape',
    '복고 · 초록 터미널': 'Retro · green terminal', '복고 · 호박색 모니터': 'Retro · amber monitor', '복고 · 90년대 컴퓨터': 'Retro · 90s desktop',
    '복고 · 올리브 액정': 'Retro · olive LCD', '복고 · 80년대 네온': 'Retro · 80s neon', '복고 · 타자기 종이': 'Retro · typewriter',
    '현대 · 글래스': 'Modern · glass', '현대 · 미니멀 화이트': 'Modern · minimal white', '현대 · 네오 브루탈': 'Modern · neo-brutal',
    '현대 · 미드나이트': 'Modern · midnight', '현대 · 선셋': 'Modern · sunset', '현대 · 파스텔': 'Modern · pastel', '손글씨 · 메모지': 'Handwriting · sticky notes'
  };

  var english = window.PadLang === 'en';

  window.PadT = function (ko) {
    return english && EN.hasOwnProperty(ko) ? EN[ko] : ko;
  };
  window.PadT.EN = EN;

  /* Texts written straight into a page's HTML. */
  window.PadTranslatePage = function () {
    if (!english) return;
    document.documentElement.lang = 'en';
    document.title = window.PadT(document.title);
    var all = document.body.getElementsByTagName('*'), i, j, e, n, text;
    for (i = 0; i < all.length; i++) {
      e = all[i];
      if (e.tagName === 'SCRIPT') continue;
      if (e.title) e.title = window.PadT(e.title);
      for (j = 0; j < e.childNodes.length; j++) {
        n = e.childNodes[j];
        if (n.nodeType !== 3) continue;
        text = n.nodeValue.replace(/^\s+|\s+$/g, '');
        if (text && EN.hasOwnProperty(text)) n.nodeValue = n.nodeValue.replace(text, EN[text]);
      }
    }
  };
})();
