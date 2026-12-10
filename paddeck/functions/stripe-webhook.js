// Cloudflare Pages Function for paddeck.darimoa.com/stripe-webhook
//
// Stripe calls this when a checkout is paid. It signs a PadDeck Pro key (the same way /thanks does)
// and emails it to the address the buyer typed at checkout, so the key is not lost if they close the page.
// Nothing is stored. If the email cannot be sent, this answers 500 and Stripe tries again later.
//
// Stripe side: Developers → Webhooks → add endpoint https://paddeck.darimoa.com/stripe-webhook
//   with the event "checkout.session.completed" (and "checkout.session.async_payment_succeeded").
//
// Settings (Cloudflare Pages → paddeck → Settings → Variables and Secrets), on top of the ones in thanks.js:
//   STRIPE_WEBHOOK_SECRET  secret  the endpoint's signing secret (whsec_...)
//   CF_ACCOUNT_ID          text    Cloudflare account id
//   CF_EMAIL_TOKEN         secret  Cloudflare API token with "Email Sending: Edit"
//   MAIL_FROM              text    optional, default keys@paddeck.darimoa.com (the domain must be onboarded
//                                  in Cloudflare Email Sending)

import { signKey } from './thanks.js';

const TOLERANCE_SECONDS = 300;
const DEFAULT_FROM = 'keys@paddeck.darimoa.com';
const EVENTS = ['checkout.session.completed', 'checkout.session.async_payment_succeeded'];

const hex = (bytes) => [...new Uint8Array(bytes)].map((b) => b.toString(16).padStart(2, '0')).join('');
const escapeHtml = (s) => String(s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

function sameText(a, b) {
  if (a.length !== b.length) return false;
  let diff = 0;
  for (let i = 0; i < a.length; i++) diff |= a.charCodeAt(i) ^ b.charCodeAt(i);
  return diff === 0;
}

/** Stripe-Signature: t=<unix seconds>,v1=<hex HMAC-SHA256 of "t.body">[,v1=...] */
export async function verifyStripeSignature(body, header, secret, now = Date.now() / 1000) {
  const parts = String(header || '').split(',').map((p) => p.trim().split('='));
  const t = parts.find((p) => p[0] === 't')?.[1];
  const given = parts.filter((p) => p[0] === 'v1').map((p) => p[1] || '');
  if (!t || !/^\d+$/.test(t) || given.length === 0) return false;
  if (Math.abs(now - Number(t)) > TOLERANCE_SECONDS) return false;
  const key = await crypto.subtle.importKey('raw', new TextEncoder().encode(secret), { name: 'HMAC', hash: 'SHA-256' }, false, ['sign']);
  const expected = hex(await crypto.subtle.sign('HMAC', key, new TextEncoder().encode(t + '.' + body)));
  return given.some((g) => sameText(g, expected));
}

export function keyEmail({ key, plan, sessionId }) {
  const again = 'https://paddeck.darimoa.com/thanks?session_id=' + encodeURIComponent(sessionId);
  const test = plan === 'pro' ? null : {
    ko: '시험 결제입니다. 이 키는 형식 확인용이고 Pro를 켜지 않습니다.',
    en: 'This was a test payment. The key shows the format only and does not turn Pro on.',
  };
  const ko = [
    'PadDeck Pro를 구매해 주셔서 고맙습니다.',
    test?.ko,
    'PC의 PadDeck 아이콘 → 버튼 편집 → 위쪽의 "무료 버전 · Pro 키 입력"을 누르고 아래 키를 붙여 넣으세요.',
    '키는 인터넷 없이 PC 안에서 확인됩니다. 이 메일을 보관해 두세요.',
  ].filter(Boolean);
  const en = [
    'Thank you for buying PadDeck Pro.',
    test?.en,
    'On the PC: PadDeck icon → Edit buttons → "Free version · Enter Pro key" at the top, then paste the key below.',
    'The key is checked on your PC, with no internet needed. Keep this email.',
  ].filter(Boolean);
  const text = [...ko, '', ...en, '', key, '', '키 다시 보기 / See the key again: ' + again, '', 'PadDeck — https://paddeck.darimoa.com'].join('\n');
  const para = (lines) => lines.map((l) => `<p>${escapeHtml(l)}</p>`).join('\n');
  const html = `<div style="font:15px/1.6 system-ui,'Segoe UI','Malgun Gothic',sans-serif;color:#1a1f29;max-width:600px">
${para(ko)}
<hr style="border:0;border-top:1px solid #d9dee7;margin:18px 0">
${para(en)}
<pre style="white-space:pre-wrap;word-break:break-all;background:#f3f5f9;border:1px solid #d9dee7;border-radius:8px;padding:14px;font:13px/1.5 ui-monospace,Consolas,monospace">${escapeHtml(key)}</pre>
<p><a href="${escapeHtml(again)}">키 다시 보기 / See the key again</a></p>
<p style="color:#5b6577">PadDeck — <a href="https://paddeck.darimoa.com">paddeck.darimoa.com</a></p>
</div>`;
  return { subject: plan === 'pro' ? 'PadDeck Pro 키 / Your PadDeck Pro key' : 'PadDeck Pro 키 (시험 결제) / PadDeck Pro key (test payment)', text, html };
}

const reply = (status, text) => new Response(text, { status, headers: { 'content-type': 'text/plain; charset=utf-8', 'cache-control': 'no-store' } });

export async function onRequestPost({ request, env }) {
  const needed = ['STRIPE_WEBHOOK_SECRET', 'STRIPE_PAYMENT_LINK', 'LICENSE_PRIVATE_KEY', 'CF_ACCOUNT_ID', 'CF_EMAIL_TOKEN'];
  if (needed.some((n) => !env[n])) return reply(503, 'not configured');

  const body = await request.text();
  if (!(await verifyStripeSignature(body, request.headers.get('stripe-signature'), env.STRIPE_WEBHOOK_SECRET))) return reply(400, 'bad signature');

  let event;
  try { event = JSON.parse(body); } catch { return reply(400, 'bad body'); }
  const session = event?.data?.object;
  // Everything below that is not ours is answered with 200, so Stripe does not keep retrying it.
  if (!EVENTS.includes(event?.type) || !session || typeof session.id !== 'string') return reply(200, 'ignored: event');
  if (session.payment_link !== env.STRIPE_PAYMENT_LINK) return reply(200, 'ignored: other product');
  if (session.status !== 'complete' || session.payment_status !== 'paid') return reply(200, 'ignored: not paid');
  const to = session.customer_details?.email;
  if (typeof to !== 'string' || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(to)) return reply(200, 'ignored: no email');

  const id = typeof session.payment_intent === 'string' ? session.payment_intent : session.id.slice(0, 40);
  const plan = session.livemode === true ? 'pro' : 'test';
  let key;
  try { key = await signKey(env.LICENSE_PRIVATE_KEY, { plan, id, iat: session.created }); } catch { return reply(500, 'cannot sign'); }

  const mail = keyEmail({ key, plan, sessionId: session.id });
  let res;
  try {
    res = await fetch(`https://api.cloudflare.com/client/v4/accounts/${env.CF_ACCOUNT_ID}/email/sending/send`, {
      method: 'POST',
      headers: { authorization: 'Bearer ' + env.CF_EMAIL_TOKEN, 'content-type': 'application/json' },
      body: JSON.stringify({ to, from: env.MAIL_FROM || DEFAULT_FROM, subject: mail.subject, text: mail.text, html: mail.html }),
    });
  } catch {
    return reply(500, 'mail service unreachable');
  }
  if (res.ok) return reply(200, 'sent');
  let code = '';
  try { code = String((await res.json())?.errors?.[0]?.code ?? ''); } catch { /* not JSON */ }
  // 10205 = the address is on the suppression list (it bounced before): retrying will never work.
  if (code === '10205') return reply(200, 'ignored: suppressed address');
  return reply(500, 'mail not sent: ' + res.status + ' ' + code);
}
