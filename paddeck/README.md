# PadDeck

서랍 속 구형 태블릿을 윈도우 PC용 단축키 패드로 쓰는 앱입니다.
PC에서 PadDeck을 실행하면 작은 웹서버가 뜨고, 같은 Wi-Fi의 태블릿이 브라우저로 접속해 버튼판이 됩니다.
태블릿에는 아무것도 설치하지 않습니다.

## 지금 되는 것

모든 항목은 버튼 편집 화면의 **버튼 추가**에서 넣고, 버튼을 골라 **삭제**로 뺍니다.

- **미디어:** 재생/정지, 이전·다음 곡, 볼륨 슬라이더, 음소거, 재생 중인 곡 표시, 소리 출력 장치 바꾸기
- **회의:** 마이크 켜기/끄기 (켜져 있으면 빨간색)
- **실행:** 프로그램·파일·폴더 열기(설치된 프로그램 목록에서 선택), 웹 주소 열기(유튜브·넷플릭스 같은 사이트는 버튼 추가 목록에서 바로 선택)
- **키보드:** 아무 단축키 누르기(예: `ctrl+c`, `win+shift+s`, `alt+tab`), 정해 둔 글자 입력
- **매크로:** 위 동작 여러 개를 쉬는 시간을 두고 차례로 실행
- **PC:** 화면 잠금, 모니터 끄기, 절전, 최대 절전, 종료, 다시 시작, 다크 모드 전환, 절전 방지
- **위젯:** 시계(세계 시계, 12시간제), 날씨, CPU·메모리·배터리, 네트워크 속도, 타이머, 사진 슬라이드쇼, 글자 타일
- **PC 화면 보기(보기 전용):** PC 주 모니터 화면을 타일로 보여 주고, 누르면 크게 봅니다. 태블릿에서 PC를 조종하지는 못합니다.
- **화면:** 페이지 여러 개와 페이지 이동 버튼, 테마 19종(복고풍·현대적·손글씨, 테마마다 다른 한글 글꼴), 버튼별 색·아이콘·너비
- **실수 방지:** 버튼마다 "길게 눌러야 실행"을 켤 수 있음 (종료·다시 시작은 기본으로 켜짐)
- 6자리 코드 페어링, Windows 시작 시 자동 실행

## 실행 파일 받기

GitHub 저장소의 **Actions → PadDeck (Windows build)** 에서 가장 최근 성공한 실행을 열고
`PadDeck-windows-x64` 를 내려받으면 `PadDeck.exe` 하나가 들어 있습니다. 설치 없이 실행합니다.

직접 빌드하려면 Windows에서 .NET 8 SDK를 설치한 뒤:

```
dotnet publish src/PadDeck.Windows -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

### 다운로드 파일 올리는 곳 (2026-12-09 Philip 결정: Cloudflare R2)

- 버킷 `paddeck-downloads`, 공개 주소 https://paddeck-dl.darimoa.com/PadDeck.exe (버킷에 연결한 사용자 도메인, 무료 구간). Cloudflare Pages는 파일당 25MB까지라 exe(약 89MB)를 못 올린다.
- 2026-12-09에 올린 파일: 커밋 `92c48a4`의 GitHub 빌드(run 48400821686), SHA-256 `5fdeee9691bbb3b78713fce6638bb2b430e894a46763e6684a2bd664fe23f4fc`. 서명되지 않은 파일이다.
- 새 버전 올리기(손으로): GitHub 빌드의 `PadDeck-windows-x64`를 받아서
  `npx wrangler r2 object put paddeck-downloads/PadDeck.exe --file PadDeck.exe --content-type application/vnd.microsoft.portable-executable --content-disposition "attachment; filename=\"PadDeck.exe\"" --remote`
- 사이트 버튼은 `site/index.html`, `site/en/index.html`의 `BUY_URL`이 이 주소를 가리킨다. 2026-12-10에 다운로드 버튼을 연 상태로 배포했다(Philip 승인). 서명이 없어서 버튼 아래에 "추가 정보 → 실행" 안내를 넣었다. 코드 서명은 Pro를 실제로 팔기 전에 붙인다(후보: Azure Artifact Signing 회사 명의, 안 되면 SSL.com OV + eSigner).

## 사용법

1. PC에서 `PadDeck.exe` 를 실행합니다. 서명되지 않은 파일이라 "Windows의 PC 보호" 창이 뜨면 **추가 정보 → 실행**을 누릅니다.
2. Windows 방화벽 창이 뜨면 **개인 네트워크**를 허용합니다.
3. 창에 보이는 주소(예: `http://192.168.0.12:7420`)를 태블릿 브라우저에 입력합니다.
4. 창에 보이는 6자리 코드를 태블릿에 입력합니다. 한 번만 하면 됩니다.
   - 주소는 숫자(IP) 대신 `http://PC이름.local:7420` 형태로도 열 수 있습니다(창에 같이 표시). 공유기가 IP를 바꿔도 그대로 쓸 수 있지만, 일부 공유기·안드로이드 기기에서는 안 될 수 있습니다.
5. 전체 화면: 화면을 처음 누르면 주소창이 사라지고 전체 화면이 됩니다(안드로이드 크롬, 최신 iPad). 오래된 iPad는 Safari 공유 버튼 → "홈 화면에 추가"로 만든 아이콘으로 열면 전체 화면입니다. 버튼 편집 화면의 "태블릿 전체 화면"에서 끌 수 있습니다.

창을 닫아도 작업 표시줄 오른쪽 아이콘으로 계속 실행됩니다. 아이콘을 오른쪽 클릭하면 메뉴가 나옵니다.

태블릿 화면이 꺼지지 않게 하려면 태블릿 설정에서 자동 잠금을 "안 함"으로 바꾸세요.

접속이 안 되면: PC와 태블릿이 같은 공유기에 연결됐는지, PC의 네트워크 프로필이 "개인"인지,
공유기의 "기기 간 격리(AP isolation)"가 꺼져 있는지 확인하세요.

## 버튼 바꾸기

트레이 아이콘을 오른쪽 클릭 → **버튼 편집**을 누르면 PC 브라우저에 편집 화면이 열립니다.

- 왼쪽 미리보기에서 버튼을 누르면 오른쪽에서 이름·동작·아이콘·색·너비를 바꿀 수 있습니다.
- **버튼 추가**에서 자주 쓰는 버튼과 위젯을 고릅니다.
- 위쪽에서 테마, 한 줄 칸 수, 모서리 모양을 바꿉니다.
- 바꾸는 즉시 저장되고 태블릿 화면도 1초 안에 바뀝니다. 잘못된 값(예: 없는 키 이름)은 저장되지 않고 오른쪽 위에 이유가 표시됩니다.

단축키는 `ctrl`, `shift`, `alt`, `win` 과 키 이름을 `+` 로 잇습니다. 쓸 수 있는 키 이름:
글자·숫자, `f1`~`f24`, `enter` `tab` `esc` `space` `backspace` `delete` `insert` `home` `end` `pageup` `pagedown`
`left` `up` `right` `down` `printscreen` `plus` `minus` `comma` `period`.

알아 둘 점:

- 관리자 권한으로 실행된 프로그램 창에는 Windows가 키 입력 전달을 막습니다.
- `win+l`(잠금)은 Windows가 막으므로 "화면 잠금" 동작을 쓰세요.
- "글자 입력"에 비밀번호를 넣지 마세요. 설정 파일에 그대로 저장됩니다.
- "재생 중인 곡"은 Windows 10(1809) 이상에서, 음악 앱이 Windows 미디어 표시를 지원할 때 나옵니다.
- 날씨는 PC가 인터넷의 Open-Meteo에서 가져옵니다(계정 없음). 날씨 위젯이 있을 때만, 고른 도시의 위치만 전송됩니다.
- 사진 슬라이드쇼는 지정한 폴더 바로 안의 사진만 보여 주고, 구형 태블릿을 위해 긴 변 1600픽셀로 줄여 보냅니다.
- 종료·다시 시작은 5초 뒤에 실행됩니다. 그 사이 PC에서 `shutdown /a` 로 취소할 수 있습니다.

설정은 `%AppData%\PadDeck\config.json` 에 저장되며, 트레이 메뉴 **설정 파일 직접 열기**로 손으로 고칠 수도 있습니다.
`port` 는 이 파일에서만 바꿀 수 있고, 바꾼 뒤 PadDeck을 다시 실행해야 적용됩니다.

## 태블릿 화면 켜 두기 (2026-12-09)

편집 화면의 **태블릿 화면 켜 두기**(기본 켜짐)를 켜면 PadDeck을 보여 주는 동안 태블릿 화면이 꺼지지 않게 한다. 태블릿을 한 번 누른 뒤부터 적용된다.

- 태블릿은 `http://` 주소로 접속하므로 브라우저의 Wake Lock을 쓸 수 없다. 그래서 소리 없는 작은 영상(`web/awake.mp4`, 9KB)을 반복 재생해 화면을 켜 둔다.
- 브라우저와 기기에 따라 안 될 수 있다(실제 태블릿 확인 전). 안 되면 태블릿 설정의 화면 자동 꺼짐 시간을 늘린다.
- 태블릿에서 음악을 틀고 있으면 이 영상 때문에 멈출 수 있다. 그럴 때는 이 설정을 끈다.

## 언어 (한국어 / English)

기본은 영어입니다. PC의 PadDeck 창 아래쪽 "Language / 언어" 또는 버튼 편집 화면 위쪽의 "언어"에서 English / 한국어 / 자동을 고릅니다. 자동은 Windows 표시 언어를 따릅니다(한국어 Windows면 한국어, 그 외는 영어).
PadDeck 창에서 바꾸면 창과 트레이 메뉴, 태블릿 화면이 바로 바뀝니다. 편집 화면에서 바꾼 경우 트레이 메뉴와 창은 PadDeck을 다시 켜면 바뀝니다. 내가 직접 지은 버튼 이름은 번역되지 않습니다.

## 무료 버전과 PadDeck Pro (2026-12-09)

키가 없으면 무료 버전이다. 편집 화면 위쪽의 **무료 버전 · Pro 키 입력** 버튼에 키를 붙여 넣으면 Pro가 켜진다. 키는 이 PC 안에서만 확인하고(`%APPDATA%PadDecklicense.txt`), 인터넷이나 서버를 쓰지 않는다.

| | 무료 | Pro |
|---|---|---|
| 페이지 | 2장 | 12장 |
| 연결하는 태블릿 | 1대 (새로 연결하면 앞의 것이 끊긴다) | 여러 대 |
| 테마 | 슬레이트, 라이트, 블랙, 샌드 | 전부 |
| 위젯 | 시계, 볼륨, 재생 중인 곡, 타이머, 글자 타일 | + 날씨, CPU · 메모리, 네트워크 속도, 사진 슬라이드쇼, PC 화면 보기 |
| 매크로 | 없음 | 있음 |
| 버튼 색 | 정해진 7색 | + 직접 고른 색(#rrggbb) |

- 기본 동작(미디어, 볼륨, 마이크, 앱·웹 열기, 단축키, 글자 입력, PC 잠금·종료 등), 연결, 언어, 편집 화면은 무료다.
- 무료 한도를 이미 넘은 설정은 그대로 동작한다. 더 추가하는 것만 막는다 (`ConfigStore.FreeLimit`). 한도는 서버가 지키고, 편집 화면은 목록에 "· Pro"를 붙여 보여 줄 뿐이다.
- 가격은 7.99(한 번 결제, 2026-12-09 Philip 결정. 같은 날 3.99 → 9.99 → 7.99로 정함). 통화는 미국 달러(USD)로 Stripe 시험 상품을 만들었다. 판매는 Stripe 직접 결제(아래). 무료 테마 목록은 `ConfigStore.FreeThemes`에서 바꾼다.

### 키 발급 (판매자만)

```
node tools/license.mjs issue <주문번호>     # Pro 키 하나를 출력
node tools/license.mjs check <키>           # 키 내용과 서명 확인
```

- 서명 개인 키는 저장소 밖 `~/.paddeck-license/private.pem`에 있다. **커밋하지 않는다.** 이 파일을 가진 사람은 Pro 키를 만들 수 있고, 잃어버리면 이미 배포한 빌드에 맞는 키를 더 만들 수 없다. 백업해 둔다.
- 공개 키는 `src/PadDeck.Core/License.cs`의 `LicenseKey.PublicKey`에 들어 있다.
- 주문번호는 키를 가진 사람이 읽을 수 있다. 이메일이나 이름을 넣지 않는다.
- 한계: 오프라인 확인이라 키를 여러 사람이 나눠 써도 막을 수 없고, 발급한 키를 나중에 취소할 수 없다.

### 판매: Stripe 직접 결제 (2026-12-09 Philip 결정, 시험 모드로 배포됨)

흐름: 사이트의 구매 버튼 → Stripe Payment Link에서 결제 → `paddeck.darimoa.com/thanks?session_id=...` 로 돌아옴 → `functions/thanks.js`가 Stripe에 결제 완료를 확인하고 Pro 키를 서명해 화면에 보여 준다. 저장하는 것이 없고, 같은 주소를 다시 열면 키를 다시 볼 수 있다.

- 다른 상품의 결제(같은 Stripe 계정의 다른 Payment Link)에는 키를 주지 않는다. Stripe 시험 모드 결제에는 Pro를 켜지 않는 `test` 키를 준다.
- 검증: 가짜 Stripe 응답으로 11가지 경우를 로컬에서 확인했고(키는 `tools/license.mjs check`로 대조), `wrangler pages functions build`가 통과했다. 실제 Stripe 결제로는 아직 확인하지 않았다.
- 환불해도 이미 받은 키는 계속 동작한다(오프라인 확인의 한계).

켜는 순서 (전부 Philip 확인 뒤):

1. ~~가격을 정한다.~~ ✅ 2026-12-09: 7.99, 한 번 결제 (통화 확인 전).
2. Stripe에서 PadDeck Pro 상품과 Payment Link를 만든다. ✅ 2026-12-09 **시험 모드(sandbox)만**: darimoa 계정, 7.99 USD 일회성, `plink_1Ukqz5QdPAOXUKfI01iSVyVX`, https://buy.stripe.com/test_9B63cxb8W29y2XB9wKc7u00 . 실제 모드: 2026-12-10에 상품 PadDeck Pro(`prod_Vmcg0Ou0ip9bR0`, 7.99 USD 일회성)를 만들었다. 같은 날 결제 링크도 만들었다(Philip 결정: Managed Payments 켬 — Stripe가 세금 신고·분쟁·고객 지원을 맡고 거래마다 3.5% 추가, 결제 화면에 "Sold through Link" 표시): `plink_1Ul5tYQdPAOXUKfI3nyLzPkl`, https://buy.stripe.com/3cI4gB3Gu8xW8hV6kyc7u01 , 상품 분류 "Downloadable Software - personal use"(`txcd_10202000`), 세금 자동 징수, 가격에 세금 미포함. 실제 결제는 아직 한 번도 하지 않았고, Managed Payments 아래에서 `/thanks`와 웹훅이 그대로 동작하는지 확인 전이다. 사이트에는 아직 이 링크를 걸지 않았다. 결제 후 이동 주소: `https://paddeck.darimoa.com/thanks?session_id={CHECKOUT_SESSION_ID}`
3. ✅ 2026-12-09 (시험 모드 값, Philip이 입력) Cloudflare Pages `paddeck` 프로젝트에 값 세 개를 넣는다: `STRIPE_SECRET_KEY`(비밀, Checkout Sessions 읽기 전용 제한 키 권장), `STRIPE_PAYMENT_LINK`(`plink_...`), `LICENSE_PRIVATE_KEY`(비밀, `~/.paddeck-license/private.pem` 내용).
4. ✅ 2026-12-09 배포함. `/thanks`가 응답하고, 없는 결제 번호에 404(Stripe가 키를 받아들임)를 돌려주는 것까지 확인. 시험 결제는 아직. 배포는 `functions/`가 보이도록 **`paddeck` 폴더에서** 한다: `npx wrangler pages deploy site --project-name paddeck --branch main`
5. ✅ 2026-12-09 시험 결제 확인(Philip이 결제): 결제 후 `/thanks`가 200과 `test` 키를 냈고, 그 키는 `tools/license.mjs check`에서 우리 서명으로 확인됐다. **실제 모드로 바꿈 ✅ 2026-12-10**: `STRIPE_PAYMENT_LINK`를 실제 링크 `plink_1Ul5tYQdPAOXUKfI3nyLzPkl`로(이제 텍스트 변수가 아니라 Pages 비밀값으로 들어 있다), `STRIPE_SECRET_KEY`를 실제 모드 제한 키 `paddeck-thanks`(Checkout Sessions 읽기만, Philip이 입력)로 바꾸고 배포(`cbb4a778.paddeck.pages.dev`). 확인: 없는 `cs_live_…` 번호에 `/thanks`가 404(Stripe가 실제 키를 받아들임), `/`·`/en/` 200, `/stripe-webhook`은 값이 없어 503 "not configured". 이제 시험 결제 링크로는 키가 나오지 않는다. **남은 것**: 실제 결제 한 번으로 `pro` 키가 나오는지 확인(Managed Payments 아래에서도 `payment_link`·`payment_status`가 같게 오는지 포함), 사이트 Pro 카드의 구매 버튼은 2026-12-10에 달았다(Philip 결정: 실제 결제 확인 전에 먼저 공개. `site/index.html`·`site/en/index.html`의 "Pro 구매"/"Buy Pro", 배포 `474116c3.paddeck.pages.dev`). 옛 메모: 실제 모드 상품·Payment Link를 만들고 값을 바꾼 뒤 다시 배포. 원래 항목: Stripe 시험 모드로 한 번 결제해 `test` 키가 나오는지 본 뒤, 실제 키로 바꾼다.
6. (2026-12-09: 사이트에 가격 구역 `#pricing`과 무료·Pro 질문을 넣고 배포했다. Pro 카드에는 아직 구매 버튼이 없고 "판매를 준비하고 있습니다"라고 적혀 있다. 실제 모드로 바꿀 때 그 문구를 구매 버튼으로 바꾼다. 무료 한도를 바꾸면 이 구역도 같이 고친다.) `site/index.html`과 `site/en/index.html`의 `BUY_URL`에 Payment Link 주소를 넣고, darimoa.com 제품 목록의 PadDeck 상태를 `soon` → `live`로 바꾼다.

#### 키를 이메일로도 보내기 (2026-12-10, 코드만 있음 — 아직 배포·연결 안 됨)

결제 페이지를 닫으면 키를 잃어버리므로, Stripe 웹훅이 결제 완료를 알리면 같은 키를 구매자 이메일로 보낸다. 코드는 `functions/stripe-webhook.js`(주소 `/stripe-webhook`): Stripe 서명 확인(5분 허용) → PadDeck Pro 결제 링크인지·결제됐는지 확인 → 키 서명(`thanks.js`의 `signKey`) → Cloudflare Email Sending REST API로 발송(한국어·영어 한 통, `/thanks` 다시 보기 링크 포함). 저장하는 것은 없다. 발송 실패는 500으로 답해 Stripe가 다시 시도한다. Pages Functions에는 `send_email` 바인딩이 없어서 REST API를 쓴다. 로컬 시험(가짜 알림, 서명 틀림·오래됨·다른 상품·미결제·메일 실패)은 통과했다.

켜려면 남은 일:
1. ~~Cloudflare Email Sending에 발송 도메인 `paddeck.darimoa.com` 등록~~ ✅ 2026-12-10 (Philip 승인, `npx wrangler email sending enable paddeck.darimoa.com`, 레코드 조회 확인) (darimoa.com 영역에 `cf-bounce.paddeck`·`cf-bounce._domainkey.paddeck`·`_dmarc.paddeck` 레코드가 생긴다. 사이트의 CNAME과 겹치지 않는다).
2. Cloudflare API 토큰(권한 "Email Sending: Edit")을 만들어 Pages 설정에 `CF_EMAIL_TOKEN`(secret), 계정 ID를 `CF_ACCOUNT_ID`(text)로 넣는다. 보내는 주소를 바꾸려면 `MAIL_FROM`(기본 `keys@paddeck.darimoa.com`).
3. 사이트 배포(함수 올리기) 후 Stripe → Developers → Webhooks에 `https://paddeck.darimoa.com/stripe-webhook`를 `checkout.session.completed`·`checkout.session.async_payment_succeeded` 이벤트로 등록하고, 서명 비밀값(`whsec_...`)을 `STRIPE_WEBHOOK_SECRET`(secret)에 넣고 다시 배포. 시험 모드와 실제 모드는 웹훅과 비밀값이 따로다.
4. 확인할 것: Cloudflare 문서상 Workers 무료 요금제는 계정에 확인된 주소로만 보낼 수 있고, 아무 구매자에게나 보내려면 Workers Paid(월 3,000통 포함)가 필요하다. 이 계정의 요금제는 확인하지 않았다.

팔기 전에 따로 필요한 것: 실행 파일 코드 서명(없으면 Windows 경고가 뜬다), ~~실행 파일을 올릴 곳~~(✅ 2026-12-09, R2 `paddeck-downloads` — "다운로드 파일 올리는 곳" 참고), ~~환불 정책·이용약관·개인정보 안내 페이지~~(✅ 2026-12-10 배포, 배포본 `47e5a611.paddeck.pages.dev`, Philip이 환불 14일·문의 주소 그대로 배포를 승인. `/refund`·`/terms`·`/privacy`와 `/en/`의 같은 세 주소가 200, 페이지 안 링크 확인. 법률 검토는 아직 받지 않았다: `site/refund.html`·`terms.html`·`privacy.html`과 `site/en/`의 같은 세 파일, 공통 스타일 `site/legal.css`, 두 첫 화면 하단과 Pro 카드에 링크. 초안에 넣은 값 — 환불 14일(제안값), 문의 `Dari@darimoa.com`, 판매자 표기 DariMoa LLC, 준거법 조항 없음. 법률 검토는 받지 않았다. Managed Payments 사실은 2026-12-10 Stripe 문서 기준: 고객에게는 Link가 판매자로 보이고, Link가 60일 안에 환불할 수 있으며, 자격 있는 환불 요청은 기본으로 자동 승인된다), 판매 명의와 세금 신고 방식(Finance, Legal & Administration 검토).

## 보안

- 코드를 입력해 페어링한 기기만 버튼을 누를 수 있습니다. 코드는 5분마다, 그리고 한 번 쓰면 바뀌며, 5번 틀리면 30초간 잠깁니다.
- 태블릿은 "몇 번째 버튼"인지만 보냅니다. 무엇을 실행할지는 PC의 설정 파일에만 있어서, 태블릿 쪽에서 임의의 프로그램을 실행시킬 수 없습니다.
- 서버는 PadDeck이 실행 중일 때만 열려 있고, 계정·클라우드·원격 서버를 쓰지 않습니다.
- 통신은 암호화되지 않은 HTTP입니다. 집·사무실처럼 믿을 수 있는 Wi-Fi에서만 쓰세요.
- 버튼 편집 화면은 PadDeck이 실행 중인 그 PC에서만, 트레이 메뉴로 열었을 때만 동작합니다. 태블릿이나 같은 Wi-Fi의 다른 기기에서는 열 수 없습니다.
- 트레이 메뉴 **페어링된 기기 모두 해제**로 모든 기기의 접근을 끊을 수 있습니다.

## 개발

```
dotnet test tests/PadDeck.Tests          # 서버·페어링·설정 테스트 (모든 OS)
dotnet run --project src/PadDeck.DevHost # 가짜 동작으로 서버만 실행 (화면 개발용, 편집 화면 주소도 출력)
```

- `src/PadDeck.Core` — 서버, 페어링, 설정, 태블릿 화면(`web/`). OS에 의존하지 않습니다.
- `src/PadDeck.Windows` — 트레이 앱과 실제 윈도우 동작(오디오, 미디어 키, 실행).
- 태블릿 화면은 iOS 9 사파리에서도 돌도록 ES5 문법만 씁니다.

## 글꼴

테마에 쓰는 한글 글꼴(Galmuri11, 나눔명조, 도현, 검은고딕, 주아, 개구, IBM Plex Sans KR)은 모두 SIL Open Font License 1.1이며, 저작권 표시와 라이선스 전문은 `src/PadDeck.Core/web/fonts/FONT-LICENSES.md`에 있습니다.

## 소개 페이지와 홍보 영상

- `site/index.html` — 소개 페이지(정적 파일, 그대로 어느 호스팅에나 올릴 수 있음). 구매·다운로드 주소는 파일 아래쪽 `BUY_URL`에 넣습니다.
- `site/paddeck-promo-vertical.mp4`(릴스·쇼츠용 1080×1920), `site/paddeck-promo-wide.mp4`(1920×1080) — 23초, 소리 없음.
- 영상은 `promo/storyboard.html`을 고친 뒤 `node promo/render.js <출력.mp4> <가로> <세로>`로 다시 만듭니다(Playwright, ffmpeg 필요).
- 영문판: `site/en/index.html`(영문 화면 캡처는 `site/en/img/`), `site/paddeck-promo-vertical-en.mp4`, `site/paddeck-promo-wide-en.mp4`. 영문 영상은 명령 끝에 `en`을 붙여 만듭니다: `node promo/render.js <출력.mp4> <가로> <세로> en`. 영문 페이지의 `BUY_URL`은 따로 넣습니다.

- 배포(2026-12-09): Cloudflare Pages 프로젝트 `paddeck`(운영 브랜치 `main`), 주소 https://paddeck.darimoa.com (기본 주소 paddeck.pages.dev). 다시 올릴 때는 저장소 루트에서 `npx wrangler pages deploy paddeck/site --project-name paddeck --branch main`. darimoa.com 제품 목록(Windows 프로그램)에도 실려 있습니다 — 2026-12-10에 다운로드를 열면서 `Projects/DariMoa_Site_Draft/src/content.mjs`의 PadDeck 항목을 `live`('운영 중')로 바꾸고 배포했습니다(워커 버전 `3338cb19`).
