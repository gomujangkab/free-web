# PadDeck

서랍 속 구형 태블릿을 윈도우 PC용 단축키 패드로 쓰는 앱입니다.
PC에서 PadDeck을 실행하면 작은 웹서버가 뜨고, 같은 Wi-Fi의 태블릿이 브라우저로 접속해 버튼판이 됩니다.
태블릿에는 아무것도 설치하지 않습니다.

## 지금 되는 것

- 재생/정지, 이전 곡, 다음 곡
- 볼륨 슬라이더, 음소거
- 마이크 켜기/끄기 (켜져 있으면 빨간색)
- 프로그램 실행, 웹 주소 열기, 화면 잠금
- 시계 위젯 (PC 시각 기준이라 태블릿 시계가 틀려도 맞게 나옵니다)
- 여러 페이지 (아래 탭을 누르거나 옆으로 밀기)
- 6자리 코드 페어링, Windows 시작 시 자동 실행

## 실행 파일 받기

GitHub 저장소의 **Actions → PadDeck (Windows build)** 에서 가장 최근 성공한 실행을 열고
`PadDeck-windows-x64` 를 내려받으면 `PadDeck.exe` 하나가 들어 있습니다. 설치 없이 실행합니다.

직접 빌드하려면 Windows에서 .NET 8 SDK를 설치한 뒤:

```
dotnet publish src/PadDeck.Windows -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

## 사용법

1. PC에서 `PadDeck.exe` 를 실행합니다. 서명되지 않은 파일이라 "Windows의 PC 보호" 창이 뜨면 **추가 정보 → 실행**을 누릅니다.
2. Windows 방화벽 창이 뜨면 **개인 네트워크**를 허용합니다.
3. 창에 보이는 주소(예: `http://192.168.0.12:7420`)를 태블릿 브라우저에 입력합니다.
4. 창에 보이는 6자리 코드를 태블릿에 입력합니다. 한 번만 하면 됩니다.
5. 태블릿에서 "홈 화면에 추가"를 하면 주소창 없이 전체 화면으로 쓸 수 있습니다.

창을 닫아도 작업 표시줄 오른쪽 아이콘으로 계속 실행됩니다. 아이콘을 오른쪽 클릭하면 메뉴가 나옵니다.

태블릿 화면이 꺼지지 않게 하려면 태블릿 설정에서 자동 잠금을 "안 함"으로 바꾸세요.

접속이 안 되면: PC와 태블릿이 같은 공유기에 연결됐는지, PC의 네트워크 프로필이 "개인"인지,
공유기의 "기기 간 격리(AP isolation)"가 꺼져 있는지 확인하세요.

## 버튼 바꾸기

트레이 메뉴의 **버튼 설정 파일 열기**로 `%AppData%\PadDeck\config.json` 을 고칩니다.
저장하면 태블릿 화면이 1초 안에 바뀝니다. 잘못 고치면 이전 설정으로 계속 동작하고, PadDeck 창에 오류가 표시됩니다.

```json
{
  "port": 7420,
  "theme": "dark",
  "columns": 4,
  "pages": [
    {
      "name": "홈",
      "tiles": [
        { "type": "clock", "span": 2 },
        { "type": "volume", "span": 2, "label": "볼륨" },
        { "label": "재생 / 정지", "icon": "play", "action": "media.playPause", "color": "blue" },
        { "label": "크롬", "icon": "link", "action": "launch", "target": "chrome.exe" },
        { "label": "메일", "icon": "✉", "action": "open", "target": "https://mail.google.com" }
      ]
    }
  ]
}
```

| 항목 | 값 |
|---|---|
| `theme` | `dark`, `light` |
| `columns` | 한 줄의 칸 수, 2~8 |
| `type` | `action`(기본), `clock`, `volume` |
| `span` | 타일이 차지하는 칸 수 |
| `color` | `blue`, `green`, `red`, `amber`, `purple` (생략하면 기본색) |
| `icon` | `play` `next` `prev` `volUp` `volDown` `mute` `mic` `lock` `app` `folder` `link` `gear`, 또는 아무 글자·이모지 |
| `action` | 아래 표 |

| action | 동작 |
|---|---|
| `media.playPause` `media.next` `media.prev` | 미디어 키 |
| `volume.up` `volume.down` | 볼륨 5씩 |
| `volume.mute` | 스피커 음소거 켜기/끄기 |
| `mic.toggle` | 마이크 켜기/끄기 |
| `launch` | `target` 의 프로그램·파일·폴더 실행 (`args` 로 인수 지정) |
| `open` | `target` 의 http(s) 주소 열기 |
| `system.lock` | 화면 잠금 |

`port` 를 바꾸면 PadDeck을 다시 실행해야 적용됩니다.

## 보안

- 코드를 입력해 페어링한 기기만 버튼을 누를 수 있습니다. 코드는 5분마다, 그리고 한 번 쓰면 바뀌며, 5번 틀리면 30초간 잠깁니다.
- 태블릿은 "몇 번째 버튼"인지만 보냅니다. 무엇을 실행할지는 PC의 설정 파일에만 있어서, 태블릿 쪽에서 임의의 프로그램을 실행시킬 수 없습니다.
- 서버는 PadDeck이 실행 중일 때만 열려 있고, 계정·클라우드·원격 서버를 쓰지 않습니다.
- 통신은 암호화되지 않은 HTTP입니다. 집·사무실처럼 믿을 수 있는 Wi-Fi에서만 쓰세요.
- 트레이 메뉴 **페어링된 기기 모두 해제**로 모든 기기의 접근을 끊을 수 있습니다.

## 개발

```
dotnet test tests/PadDeck.Tests          # 서버·페어링·설정 테스트 (모든 OS)
dotnet run --project src/PadDeck.DevHost # 가짜 동작으로 서버만 실행 (태블릿 화면 개발용)
```

- `src/PadDeck.Core` — 서버, 페어링, 설정, 태블릿 화면(`web/`). OS에 의존하지 않습니다.
- `src/PadDeck.Windows` — 트레이 앱과 실제 윈도우 동작(오디오, 미디어 키, 실행).
- 태블릿 화면은 iOS 9 사파리에서도 돌도록 ES5 문법만 씁니다.
