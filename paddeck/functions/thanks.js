// Cloudflare Pages Function for paddeck.darimoa.com/thanks
//
// Stripe sends the buyer here after paying (the Payment Link's "after payment" address is
//   https://paddeck.darimoa.com/thanks?session_id={CHECKOUT_SESSION_ID} ).
// This asks Stripe whether that checkout was really paid, and if so signs a PadDeck Pro key and shows it.
// Nothing is stored: opening the same address again shows a key for the same purchase again.
//
// Settings (Cloudflare Pages → paddeck → Settings → Variables and Secrets):
//   STRIPE_SECRET_KEY     secret  Stripe secret or restricted key that can read Checkout Sessions
//   STRIPE_PAYMENT_LINK   text    id of the PadDeck Pro Payment Link (plink_...). Checkouts of anything
//                                 else in the same Stripe account never get a key.
//   LICENSE_PRIVATE_KEY   secret  contents of ~/.paddeck-license/private.pem (see tools/license.mjs)
//
// A payment made in Stripe's test mode gets a "test" key, which PadDeck reads but which unlocks nothing.

const PREFIX = 'PADDECK-';

const TEXT = {
  ko: {
    title: 'PadDeck Pro 키',
    thanks: '구매해 주셔서 고맙습니다.',
    how: 'PC의 PadDeck 아이콘 → 버튼 편집 → 위쪽의 "무료 버전 · Pro 키 입력"을 누르고 아래 키를 붙여 넣으세요.',
    copy: '키 복사', copied: '복사했습니다',
    keep: '이 페이지 주소를 보관해 두면 키를 다시 볼 수 있습니다. 키는 인터넷 없이 PC 안에서 확인됩니다.',
    testMode: '시험 결제입니다. 이 키는 형식 확인용이고 Pro를 켜지 않습니다.',
    unpaid: '결제가 아직 끝나지 않았습니다. 결제를 마친 뒤 이 페이지를 새로 고치세요.',
    notFound: '결제 내역을 찾지 못했습니다. 결제 후 받은 주소가 맞는지 확인하세요.',
    wrong: '이 결제는 PadDeck Pro 구매가 아닙니다.',
    down: '지금 키를 만들 수 없습니다. 잠시 뒤 이 페이지를 새로 고치세요. 결제는 그대로 남아 있습니다.',
    home: 'PadDeck 사이트로',
  },
  en: {
    title: 'Your PadDeck Pro key',
    thanks: 'Thank you for buying PadDeck Pro.',
    how: 'On the PC: PadDeck icon → Edit buttons → "Free version · Enter Pro key" at the top, then paste the key below.',
    copy: 'Copy key', copied: 'Copied',
    keep: 'Keep the address of this page to see the key again. The key is checked on your PC, with no internet needed.',
    testMode: 'This was a test payment. The key shows the format only and does not turn Pro on.',
    unpaid: 'The payment has not finished yet. Reload this page once it has.',
    notFound: 'No such payment was found. Check that the address is the one you were sent to after paying.',
    wrong: 'This payment was not for PadDeck Pro.',
    down: 'The key cannot be made right now. Reload this page in a moment. Your payment is safe.',
    home: 'To the PadDeck site',
  },
};

const escapeHtml = (s) => String(s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const base64url = (bytes) => btoa(String.fromCharCode(...new Uint8Array(bytes))).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');

/** Same format as tools/license.mjs: PADDECK-<payload>.<signature>, ECDSA P-256 / SHA-256, r||s. */
export async function signKey(privatePem, payload) {
  const der = Uint8Array.from(atob(privatePem.replace(/-----[^-]+-----/g, '').replace(/\s+/g, '')), (c) => c.charCodeAt(0));
  const key = await crypto.subtle.importKey('pkcs8', der, { name: 'ECDSA', namedCurve: 'P-256' }, false, ['sign']);
  const data = new TextEncoder().encode(JSON.stringify(payload));
  const signature = await crypto.subtle.sign({ name: 'ECDSA', hash: 'SHA-256' }, key, data);
  return PREFIX + base64url(data) + '.' + base64url(signature);
}

function page(lang, status, body) {
  const t = TEXT[lang];
  const html = `<!DOCTYPE html>
<html lang="${lang}">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="robots" content="noindex">
<meta name="referrer" content="no-referrer">
<title>${escapeHtml(t.title)}</title>
<style>
  body { margin: 0; background: #0b0e14; color: #e8ecf2; font: 16px/1.6 system-ui, "Segoe UI", "Malgun Gothic", sans-serif; }
  main { max-width: 640px; margin: 0 auto; padding: 64px 24px; }
  h1 { font-size: 26px; margin: 0 0 12px; }
  p { margin: 0 0 16px; color: #b6bfcc; }
  textarea { width: 100%; box-sizing: border-box; height: 132px; padding: 14px; border-radius: 10px; border: 1px solid #2b3445;
    background: #131823; color: #e8ecf2; font: 14px/1.5 ui-monospace, Consolas, monospace; resize: none; word-break: break-all; }
  button { margin: 12px 0 24px; padding: 10px 18px; border: 0; border-radius: 8px; background: #3b82f6; color: #fff; font: inherit; font-weight: 600; cursor: pointer; }
  .note { padding: 12px 14px; border-radius: 10px; background: #2a2212; color: #f1cf8a; }
  a { color: #8ab4ff; }
</style>
</head>
<body><main>
<h1>${escapeHtml(t.title)}</h1>
${body}
<p><a href="${lang === 'en' ? '/en/' : '/'}">${escapeHtml(t.home)}</a></p>
</main></body>
</html>`;
  return new Response(html, { status, headers: { 'content-type': 'text/html; charset=utf-8', 'cache-control': 'no-store' } });
}

export async function onRequestGet({ request, env }) {
  const url = new URL(request.url);
  const asked = url.searchParams.get('lang');
  const lang = asked === 'en' || asked === 'ko' ? asked : /^\s*ko\b/i.test(request.headers.get('accept-language') || '') ? 'ko' : 'en';
  const t = TEXT[lang];
  const message = (status, text) => page(lang, status, `<p>${escapeHtml(text)}</p>`);

  const sessionId = url.searchParams.get('session_id') || '';
  if (!/^cs_(test|live)_[A-Za-z0-9]{10,200}$/.test(sessionId)) return message(404, t.notFound);
  if (!env.STRIPE_SECRET_KEY || !env.STRIPE_PAYMENT_LINK || !env.LICENSE_PRIVATE_KEY) return message(503, t.down);

  let session;
  try {
    const res = await fetch('https://api.stripe.com/v1/checkout/sessions/' + sessionId, {
      headers: { authorization: 'Bearer ' + env.STRIPE_SECRET_KEY },
    });
    if (res.status === 404) return message(404, t.notFound);
    if (!res.ok) return message(503, t.down);
    session = await res.json();
  } catch {
    return message(503, t.down);
  }

  if (session.payment_link !== env.STRIPE_PAYMENT_LINK) return message(403, t.wrong);
  if (session.status !== 'complete' || session.payment_status !== 'paid') return message(402, t.unpaid);

  // The order id is readable by whoever has the key, so it is Stripe's own reference, never a name or an email.
  const id = typeof session.payment_intent === 'string' ? session.payment_intent : sessionId.slice(0, 40);
  const plan = session.livemode === true ? 'pro' : 'test';
  let key;
  try {
    key = await signKey(env.LICENSE_PRIVATE_KEY, { plan, id, iat: session.created });
  } catch {
    return message(503, t.down);
  }

  return page(lang, 200, `<p>${escapeHtml(t.thanks)}</p>
${plan === 'pro' ? '' : `<p class="note">${escapeHtml(t.testMode)}</p>`}
<p>${escapeHtml(t.how)}</p>
<textarea id="key" readonly>${escapeHtml(key)}</textarea>
<button id="copy" type="button">${escapeHtml(t.copy)}</button>
<p>${escapeHtml(t.keep)}</p>
<script>
document.getElementById('copy').onclick = function () {
  var k = document.getElementById('key'); k.select();
  var done = function () { document.getElementById('copy').textContent = ${JSON.stringify(t.copied)}; };
  if (navigator.clipboard) navigator.clipboard.writeText(k.value).then(done, function () { document.execCommand('copy'); done(); });
  else { document.execCommand('copy'); done(); }
};
</script>`);
}
