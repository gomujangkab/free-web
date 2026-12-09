// Issues PadDeck Pro licence keys. Needs Node 18 or newer, nothing else.
//
//   node tools/license.mjs keygen                 make the signing key pair (once)
//   node tools/license.mjs issue <id>             print a Pro key for one buyer
//   node tools/license.mjs issue <id> --plan test a key that verifies but unlocks nothing
//   node tools/license.mjs check <key>            say what a key holds and whether it is ours
//
// <id> is whatever identifies the sale to you (an order number). It is readable by anyone who has
// the key, so do not put an email address or a name in it.
//
// The private key is kept outside the repository, in ~/.paddeck-license/private.pem (or the file
// named by PADDECK_LICENSE_KEY). Whoever has it can make Pro keys: keep it off shared drives and
// back it up. If it is lost, no new keys can be made for the PadDeck builds already out there.
// The public half goes into src/PadDeck.Core/License.cs (LicenseKey.PublicKey).
//
// A key is  PADDECK-<payload>.<signature>  where payload is base64url JSON {"plan","id","iat"}
// and signature is ECDSA P-256 / SHA-256 over the payload bytes, r||s, base64url.

import crypto from 'node:crypto';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const KEY_FILE = process.env.PADDECK_LICENSE_KEY || path.join(os.homedir(), '.paddeck-license', 'private.pem');
const PREFIX = 'PADDECK-';

const privateKey = () => {
  if (!fs.existsSync(KEY_FILE)) throw new Error(`no private key at ${KEY_FILE}; run "keygen" first`);
  return crypto.createPrivateKey(fs.readFileSync(KEY_FILE, 'utf8'));
};
const publicKeyText = (key) => crypto.createPublicKey(key).export({ type: 'spki', format: 'der' }).toString('base64');

const [command, ...rest] = process.argv.slice(2);
try {
  if (command === 'keygen') {
    if (fs.existsSync(KEY_FILE)) throw new Error(`${KEY_FILE} already exists; refusing to replace it`);
    const pair = crypto.generateKeyPairSync('ec', { namedCurve: 'prime256v1' });
    fs.mkdirSync(path.dirname(KEY_FILE), { recursive: true });
    fs.writeFileSync(KEY_FILE, pair.privateKey.export({ type: 'pkcs8', format: 'pem' }), { mode: 0o600 });
    console.log(`private key written to ${KEY_FILE}`);
    console.log('public key (goes into LicenseKey.PublicKey):');
    console.log(publicKeyText(pair.privateKey));
  } else if (command === 'public') {
    console.log(publicKeyText(privateKey()));
  } else if (command === 'issue') {
    const id = rest[0];
    const planAt = rest.indexOf('--plan');
    const plan = planAt >= 0 ? rest[planAt + 1] : 'pro';
    if (!id || id.startsWith('--') || id.length > 64 || !plan) throw new Error('usage: issue <id> [--plan pro|test]');
    const payload = Buffer.from(JSON.stringify({ plan, id, iat: Math.floor(Date.now() / 1000) }), 'utf8');
    const signature = crypto.sign('sha256', payload, { key: privateKey(), dsaEncoding: 'ieee-p1363' });
    console.log(PREFIX + payload.toString('base64url') + '.' + signature.toString('base64url'));
  } else if (command === 'check') {
    const text = (rest[0] || '').replace(/\s+/g, '');
    if (!text.toUpperCase().startsWith(PREFIX)) throw new Error('not a PadDeck key');
    const [payloadText, signatureText] = text.slice(PREFIX.length).split('.');
    const payload = Buffer.from(payloadText || '', 'base64url');
    const ours = crypto.verify('sha256', payload, { key: crypto.createPublicKey(privateKey()), dsaEncoding: 'ieee-p1363' },
      Buffer.from(signatureText || '', 'base64url'));
    console.log(payload.toString('utf8'));
    console.log(ours ? 'signature: ours' : 'signature: NOT ours');
  } else {
    throw new Error('usage: node tools/license.mjs keygen | public | issue <id> [--plan pro|test] | check <key>');
  }
} catch (error) {
  console.error(error.message);
  process.exit(1);
}
