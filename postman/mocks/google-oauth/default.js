// Synthetic Google v3 userinfo/token contract for local tests only. Never accepts real credentials.
const http = require('node:http');
const crypto = require('node:crypto');
const server = http.createServer(async (req, res) => {
  const path = new URL(req.url, 'http://localhost').pathname;
  const json = (status, value) => { res.writeHead(status, { 'Content-Type': 'application/json' }); res.end(JSON.stringify(value)); };
  if (path === '/health') return json(200, { ready: true });
  if (path === '/token' && req.method === 'POST') {
    let body = '';
    for await (const part of req) body += part;
    const form = new URLSearchParams(body);
    let fixture;
    try { fixture = JSON.parse(Buffer.from(form.get('code') || '', 'base64url').toString()); }
    catch { return json(400, { error: 'invalid_grant' }); }
    if (form.get('client_id') !== 'kotoba-test-client' || form.get('client_secret') !== 'kotoba-test-secret')
      return json(401, { error: 'invalid_client' });
    const challenge = crypto.createHash('sha256').update(form.get('code_verifier') || '').digest('base64url');
    if (form.get('grant_type') !== 'authorization_code' || challenge !== fixture.challenge || form.get('redirect_uri') !== fixture.redirectUri)
      return json(400, { error: 'invalid_grant' });
    if (fixture.scenario === 'token500') return json(503, { error: 'temporarily_unavailable' });
    if (fixture.scenario === 'token-malformed') { res.writeHead(200); return res.end('{'); }
    if (fixture.scenario === 'timeout') await new Promise(resolve => setTimeout(resolve, 1800));
    return json(200, { access_token: form.get('code'), token_type: 'Bearer', expires_in: 300 });
  }
  if (path === '/userinfo' && req.method === 'GET') {
    let fixture;
    try { fixture = JSON.parse(Buffer.from((req.headers.authorization || '').replace(/^Bearer /, ''), 'base64url').toString()); }
    catch { return json(401, { error: 'invalid_token' }); }
    if (fixture.scenario === 'userinfo500') return json(503, { error: 'unavailable' });
    if (fixture.scenario === 'userinfo-malformed') { res.writeHead(200); return res.end('{'); }
    const identity = { sub: fixture.subject, email: fixture.email, name: fixture.name, email_verified: fixture.verified };
    if (fixture.scenario === 'v2') {
      delete identity.sub;
      delete identity.email_verified;
      identity.id = fixture.subject;
      identity.verified_email = fixture.verified;
    }
    if (fixture.scenario === 'missing-verification') delete identity.email_verified;
    if (fixture.scenario === 'string-verification') identity.email_verified = 'true';
    if (fixture.scenario === 'conflicting-verification') {
      identity.email_verified = false;
      identity.verified_email = true;
    }
    return json(200, identity);
  }
  json(501, { error: 'Endpoint not modeled by this test provider' });
});
server.listen(Number(process.env.PORT || 4516), '127.0.0.1', () => {
  console.log(`Provider listening: ${server.address().port}`);
});
