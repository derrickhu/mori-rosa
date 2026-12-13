#!/usr/bin/env node
/**
 * 零外部依赖部署《末日囤货狂》CloudBase 云函数 mori-api：
 * 1) 创建/校验数据库集合 mori_playerData 与 mori_wxSessions（ADMINONLY）
 * 2) 临时目录执行 npm install --omit=dev 并打包 zip
 * 3) 首次创建或更新 SCF 云函数 mori-api（Namespace=rosa-env-d7grf78r5dbd37323）
 *    - 环境变量仅从当前进程 env 注入（MORI_WX_SECRET 等严禁写死在代码里），后续更新自动保留云端现有密钥
 * 4) 创建/校验 CloudBase HTTP 访问服务路由 /mori-api -> mori-api
 * 5) 全链路线上冒烟验收：/health、401 鉴权、/login、/save/pull、/save/push、409 STALE_UPDATE、wx 配置探针
 */
import fs from 'fs';
import os from 'os';
import path from 'path';
import https from 'https';
import crypto from 'crypto';
import { execFileSync } from 'child_process';
import { fileURLToPath } from 'url';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const FN_NAME = 'mori-api';
const FN_DIR = path.join(ROOT, 'cloudfunctions', FN_NAME);
const ENV_ID = 'rosa-env-d7grf78r5dbd37323';
const GATEWAY_HOST = `${ENV_ID}.service.tcloudbase.com`;
const GAME_KEY = 'mori';
const WX_APPID = process.env.MORI_WX_APPID || 'wx06d4ac75bc87dec2';
const CLS_LOGSET_ID = '1fe168b5-5f8b-4aae-8d2f-6a83a411916f';
const CLS_TOPIC_ID = 'a10ed840-762b-45cb-8e37-2a64edf15905';

function readEnvFile(file) {
  const out = {};
  if (!fs.existsSync(file)) return out;
  for (const line of fs.readFileSync(file, 'utf-8').split('\n')) {
    const m = line.match(/^\s*([A-Z0-9_]+)\s*=\s*(.+?)\s*$/);
    if (m) out[m[1]] = m[2].replace(/^['"]|['"]$/g, '').trim();
  }
  return out;
}

function loadSecret() {
  const candidates = [
    path.join(ROOT, 'tools', '.cdn_secret'),
    path.join(ROOT, '..', 'code_1', 'tools', '.cdn_secret'),
    path.join(ROOT, '..', 'srpg-rosa', 'scripts', '.cdn_secret'),
  ];
  for (const f of candidates) {
    if (fs.existsSync(f)) {
      const env = { ...readEnvFile(f), ...process.env };
      if (env.TENCENTCLOUD_SECRET_ID && env.TENCENTCLOUD_SECRET_KEY) {
        return {
          id: env.TENCENTCLOUD_SECRET_ID,
          key: env.TENCENTCLOUD_SECRET_KEY,
          region: env.TENCENTCLOUD_REGION || 'ap-shanghai',
        };
      }
    }
  }
  throw new Error('找不到包含 TENCENTCLOUD_SECRET_ID / KEY 的 .cdn_secret');
}

const secret = loadSecret();
const sha256Hex = (buf) => crypto.createHash('sha256').update(buf).digest('hex');
const hmacSha256 = (key, msg) => crypto.createHmac('sha256', key).update(msg).digest();

function httpsOnce({ hostname, path: reqPath = '/', method = 'POST', headers = {}, body = null, timeoutMs = 90000 }) {
  return new Promise((resolve, reject) => {
    const data = body == null ? null : Buffer.isBuffer(body) ? body : Buffer.from(String(body));
    const req = https.request(
      {
        hostname,
        path: reqPath,
        method,
        headers: { ...headers, ...(data ? { 'Content-Length': data.length } : {}) },
      },
      (res) => {
        const chunks = [];
        res.on('data', (c) => chunks.push(c));
        res.on('end', () => resolve({ statusCode: res.statusCode || 0, body: Buffer.concat(chunks).toString('utf-8') }));
      },
    );
    req.on('error', reject);
    req.setTimeout(timeoutMs, () => req.destroy(new Error(`timeout ${hostname}${reqPath}`)));
    if (data) req.write(data);
    req.end();
  });
}

async function httpsReq(opts) {
  let lastErr;
  for (let i = 0; i < 4; i++) {
    try {
      return await httpsOnce(opts);
    } catch (e) {
      lastErr = e;
      await new Promise((r) => setTimeout(r, 900 * (i + 1)));
    }
  }
  throw lastErr;
}

async function tc3Call(service, version, action, payloadObj, region = secret.region) {
  const host = `${service}.tencentcloudapi.com`;
  const payload = JSON.stringify(payloadObj || {});
  const timestamp = Math.floor(Date.now() / 1000);
  const date = new Date(timestamp * 1000).toISOString().slice(0, 10);

  const canonicalHeaders = `content-type:application/json; charset=utf-8\nhost:${host}\nx-tc-action:${action.toLowerCase()}\n`;
  const signedHeaders = 'content-type;host;x-tc-action';
  const canonicalRequest = ['POST', '/', '', canonicalHeaders, signedHeaders, sha256Hex(payload)].join('\n');

  const credentialScope = `${date}/${service}/tc3_request`;
  const stringToSign = ['TC3-HMAC-SHA256', String(timestamp), credentialScope, sha256Hex(canonicalRequest)].join('\n');

  const kDate = hmacSha256(`TC3${secret.key}`, date);
  const kService = hmacSha256(kDate, service);
  const kSigning = hmacSha256(kService, 'tc3_request');
  const signature = crypto.createHmac('sha256', kSigning).update(stringToSign).digest('hex');

  const authorization = `TC3-HMAC-SHA256 Credential=${secret.id}/${credentialScope}, SignedHeaders=${signedHeaders}, Signature=${signature}`;
  const headers = {
    Authorization: authorization,
    'Content-Type': 'application/json; charset=utf-8',
    Host: host,
    'X-TC-Action': action,
    'X-TC-Timestamp': String(timestamp),
    'X-TC-Version': version,
    ...(region ? { 'X-TC-Region': region } : {}),
  };

  const res = await httpsReq({ hostname: host, path: '/', method: 'POST', headers, body: payload });
  const parsed = JSON.parse(res.body);
  if (parsed.Response && parsed.Response.Error) {
    const err = parsed.Response.Error;
    const e = new Error(`[${service}:${action}] ${err.Code}: ${err.Message}`);
    e.code = err.Code;
    throw e;
  }
  return parsed.Response;
}

function buildZipBase64() {
  const tmpRoot = fs.mkdtempSync(path.join(os.tmpdir(), 'mori-scf-'));
  const workDir = path.join(tmpRoot, FN_NAME);
  fs.cpSync(FN_DIR, workDir, {
    recursive: true,
    filter: (src) => {
      const base = path.basename(src);
      return base !== 'node_modules' && base !== '.env' && base !== 'config.env';
    },
  });
  console.log('[2/6] 安装云函数生产依赖...');
  execFileSync('npm', ['install', '--omit=dev', '--no-audit', '--no-fund'], {
    cwd: workDir,
    stdio: 'inherit',
  });
  const zipPath = path.join(tmpRoot, `${FN_NAME}.zip`);
  execFileSync('zip', ['-rq', zipPath, '.'], { cwd: workDir, stdio: 'inherit' });
  const buf = fs.readFileSync(zipPath);
  console.log(`      打包完成: ${(buf.length / 1024 / 1024).toFixed(2)} MB`);
  fs.rmSync(tmpRoot, { recursive: true, force: true });
  return buf.toString('base64');
}

async function ensureCollections() {
  console.log('[1/6] 检查并创建 CloudBase 数据库集合...');
  let tag = '';
  try {
    const envs = await tc3Call('tcb', '2018-06-08', 'DescribeEnvs', { EnvId: ENV_ID });
    tag = envs.EnvList?.[0]?.Databases?.[0]?.InstanceId || '';
  } catch (e) {
    console.log(`      DescribeEnvs 跳过: ${e.code || e.message}`);
  }
  for (const table of [`${GAME_KEY}_playerData`, `${GAME_KEY}_wxSessions`]) {
    try {
      await tc3Call('tcb', '2018-06-08', 'CreateTable', {
        EnvId: ENV_ID,
        ...(tag ? { Tag: tag } : {}),
        TableName: table,
        PermissionInfo: { AclTag: 'ADMINONLY' },
      });
      console.log(`      已创建集合 ${table}`);
    } catch (e) {
      const msg = `${e.code || ''} ${e.message || ''}`;
      if (msg.includes('ResourceInUse') || msg.includes('exist') || msg.includes('Exist')) {
        console.log(`      集合已存在 ${table}`);
      } else {
        console.log(`      CreateTable(${table}) 交由云函数运行时 db.createCollection 自动创建: ${e.code || e.message}`);
      }
    }
  }
}

async function waitActive() {
  console.log('[4/6] 等待云函数状态恢复 Active...');
  for (let i = 0; i < 40; i++) {
    await new Promise((r) => setTimeout(r, 2000));
    const cur = await tc3Call('scf', '2018-04-16', 'GetFunction', {
      FunctionName: FN_NAME,
      Namespace: ENV_ID,
      ShowCode: 'FALSE',
    });
    console.log(`      poll #${i + 1}: Status=${cur.Status} LastUpdateStatus=${cur.LastUpdateStatus || '-'}`);
    if (cur.Status === 'Active' && (!cur.LastUpdateStatus || cur.LastUpdateStatus === 'Successful')) return cur;
    if (cur.Status === 'CreateFailed' || cur.Status === 'UpdateFailed' || cur.LastUpdateStatus === 'Failed') {
      throw new Error(`云函数部署失败: ${JSON.stringify(cur.StatusReasons || cur.StatusDesc)}`);
    }
  }
  throw new Error('等待云函数 Active 超时');
}

function mergeEnvVars(existingVars) {
  const map = new Map();
  for (const item of existingVars || []) {
    if (item && item.Key) map.set(item.Key, item.Value ?? '');
  }
  map.set('GAME_KEY', GAME_KEY);
  map.set('MORI_WX_APPID', WX_APPID);
  if (!map.get('MORI_JWT_SECRET')) {
    map.set('MORI_JWT_SECRET', process.env.MORI_JWT_SECRET || crypto.randomBytes(32).toString('hex'));
  }
  if (process.env.MORI_WX_SECRET) {
    map.set('MORI_WX_SECRET', process.env.MORI_WX_SECRET.trim());
  }
  if (!map.get('MORI_WX_SECRET')) {
    throw new Error('缺少 MORI_WX_SECRET：请通过进程环境变量传入（严禁写入代码仓库）');
  }
  return Array.from(map.entries()).map(([Key, Value]) => ({ Key, Value }));
}

async function ensureGatewayRoute() {
  console.log('[5/6] 检查并绑定 CloudBase HTTP 访问服务路由 /mori-api...');
  const gw = await tc3Call('tcb', '2018-06-08', 'DescribeCloudBaseGWAPI', {
    ServiceId: ENV_ID,
    Path: `/${FN_NAME}`,
  });
  const exists = (gw.APISet || []).some((a) => a.Path === `/${FN_NAME}` && a.Name === FN_NAME);
  if (exists) {
    console.log(`      网关路由 /${FN_NAME} -> ${FN_NAME} 已绑定`);
    return;
  }
  await tc3Call('tcb', '2018-06-08', 'CreateCloudBaseGWAPI', {
    ServiceId: ENV_ID,
    Path: `/${FN_NAME}`,
    Type: 1,
    Name: FN_NAME,
    Domain: GATEWAY_HOST,
    AuthSwitch: 2,
    PathTransmission: 1,
  });
  console.log(`      已绑定网关路由 https://${GATEWAY_HOST}/${FN_NAME}`);
}

async function smokeTest() {
  console.log('[6/6] 全链路线上冒烟验收...');

  // 等待网关路由生效（最多重试 10 次）
  let healthRes;
  for (let i = 0; i < 10; i++) {
    healthRes = await httpsReq({
      hostname: GATEWAY_HOST,
      path: `/${FN_NAME}/health`,
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: '{}',
    });
    if (healthRes.statusCode === 200) break;
    await new Promise((r) => setTimeout(r, 2000));
  }
  if (!healthRes || healthRes.statusCode !== 200) {
    throw new Error(`/health 失败: status=${healthRes?.statusCode} body=${healthRes?.body}`);
  }
  const healthJson = JSON.parse(healthRes.body);
  if (!healthJson.ok || healthJson.data?.gameKey !== GAME_KEY) {
    throw new Error(`/health 响应异常: ${healthRes.body}`);
  }
  console.log(`      [OK] /health -> 200 gameKey=${healthJson.data.gameKey}`);

  // 未携带 Token 应返回 401
  const noTokRes = await httpsReq({
    hostname: GATEWAY_HOST,
    path: `/${FN_NAME}/save/pull`,
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: '{}',
  });
  if (noTokRes.statusCode !== 401) {
    throw new Error(`未鉴权 /save/pull 期望 401，实际 ${noTokRes.statusCode}: ${noTokRes.body}`);
  }
  console.log('      [OK] 无 Token /save/pull -> 401 NO_TOKEN');

  // 匿名登录
  const smokeAnonId = `mori_smoke_${Date.now()}`;
  const loginRes = await httpsReq({
    hostname: GATEWAY_HOST,
    path: `/${FN_NAME}/login`,
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ platform: 'anon', anonId: smokeAnonId }),
  });
  const loginJson = JSON.parse(loginRes.body);
  if (loginRes.statusCode !== 200 || !loginJson.ok || !loginJson.data?.token) {
    throw new Error(`/login(anon) 失败: ${loginRes.body}`);
  }
  const token = loginJson.data.token;
  console.log(`      [OK] /login(anon) -> userId=${loginJson.data.userId}`);

  // 首次 pull 应为 exists=false
  const pull0 = await httpsReq({
    hostname: GATEWAY_HOST,
    path: `/${FN_NAME}/save/pull`,
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: '{}',
  });
  const pull0Json = JSON.parse(pull0.body);
  if (pull0.statusCode !== 200 || !pull0Json.ok || pull0Json.data?.exists !== false) {
    throw new Error(`首次 /save/pull 异常: ${pull0.body}`);
  }
  console.log('      [OK] 首次 /save/pull -> exists=false');

  // 首次 push
  const t1 = Date.now();
  const saveV1 = JSON.stringify({ schemaVersion: 1, campLevel: 3, coins: 350 });
  const push1 = await httpsReq({
    hostname: GATEWAY_HOST,
    path: `/${FN_NAME}/save/push`,
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: JSON.stringify({
      schemaVersion: 1,
      updatedAt: t1,
      baseRemoteUpdatedAt: 0,
      clientFingerprint: 'smoke-test',
      payload: { save: saveV1 },
    }),
  });
  const push1Json = JSON.parse(push1.body);
  if (push1.statusCode !== 200 || !push1Json.ok) {
    throw new Error(`首次 /save/push 失败: ${push1.body}`);
  }
  console.log(`      [OK] 首次 /save/push -> mode=${push1Json.data.mode} size=${push1Json.data.sizeBytes}B`);

  // 二次 pull 验证读回一致
  const pull1 = await httpsReq({
    hostname: GATEWAY_HOST,
    path: `/${FN_NAME}/save/pull`,
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: '{}',
  });
  const pull1Json = JSON.parse(pull1.body);
  if (pull1.statusCode !== 200 || !pull1Json.data?.exists || pull1Json.data?.payload?.save !== saveV1) {
    throw new Error(`二次 /save/pull 回环不一致: ${pull1.body}`);
  }
  console.log('      [OK] 二次 /save/pull 回环一致');

  // 构造过期版本验证 409 STALE_UPDATE
  const stalePush = await httpsReq({
    hostname: GATEWAY_HOST,
    path: `/${FN_NAME}/save/push`,
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: JSON.stringify({
      schemaVersion: 1,
      updatedAt: t1 + 100,
      baseRemoteUpdatedAt: t1 - 5000,
      clientFingerprint: 'smoke-stale',
      payload: { save: '{"schemaVersion":1,"campLevel":1}' },
    }),
  });
  const staleJson = JSON.parse(stalePush.body);
  if (stalePush.statusCode !== 409 || staleJson.code !== 'STALE_UPDATE' || staleJson.data?.remote?.payload?.save !== saveV1) {
    throw new Error(`乐观锁 409 验证失败: status=${stalePush.statusCode} body=${stalePush.body}`);
  }
  console.log('      [OK] 过期 baseRemoteUpdatedAt -> 409 STALE_UPDATE 且正确回传 remote');

  // GM 远端清档墓碑验证：POST /save/wipe 原子递增 wipeEpoch，随后旧端 wipeEpoch=0 推送必须被 409 WIPED_BY_OTHER_CLIENT 拦截
  const freshSave = JSON.stringify({ schemaVersion: 1, campLevel: 1, coins: 120, questIndex: 0 });
  const wipeRes = await httpsReq({
    hostname: GATEWAY_HOST,
    path: `/${FN_NAME}/save/wipe`,
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: JSON.stringify({
      schemaVersion: 1,
      updatedAt: t1 + 500,
      clientFingerprint: 'smoke-wipe',
      payload: { save: freshSave },
    }),
  });
  const wipeJson = JSON.parse(wipeRes.body);
  if (wipeRes.statusCode !== 200 || !wipeJson.ok || !wipeJson.data?.wiped || Number(wipeJson.data?.wipeEpoch) < 1) {
    throw new Error(`/save/wipe 失败: status=${wipeRes.statusCode} body=${wipeRes.body}`);
  }
  const newEpoch = Number(wipeJson.data.wipeEpoch);
  console.log(`      [OK] /save/wipe -> mode=${wipeJson.data.mode} wipeEpoch=${newEpoch}`);

  const ghostPush = await httpsReq({
    hostname: GATEWAY_HOST,
    path: `/${FN_NAME}/save/push`,
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: JSON.stringify({
      schemaVersion: 1,
      updatedAt: t1 + 99999,
      baseRemoteUpdatedAt: t1 + 500,
      wipeEpoch: 0,
      clientFingerprint: 'smoke-ghost-old-client',
      payload: { save: saveV1 },
    }),
  });
  const ghostJson = JSON.parse(ghostPush.body);
  if (ghostPush.statusCode !== 409 || ghostJson.code !== 'WIPED_BY_OTHER_CLIENT' || Number(ghostJson.data?.wipeEpoch) !== newEpoch) {
    throw new Error(`wipeEpoch 防复活拦截失败: status=${ghostPush.statusCode} body=${ghostPush.body}`);
  }
  console.log(`      [OK] 旧端 wipeEpoch=0 推档 -> 409 WIPED_BY_OTHER_CLIENT (server wipeEpoch=${newEpoch})，彻底封死多端复活`);

  // 微信登录配置探针（用假 code 验证 MORI_WX_APPID/MORI_WX_SECRET 已生效且请求可达 api.weixin.qq.com）
  const wxProbe = await httpsReq({
    hostname: GATEWAY_HOST,
    path: `/${FN_NAME}/login`,
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ platform: 'wx', code: 'invalid_smoke_code_probe' }),
  });
  const wxJson = JSON.parse(wxProbe.body);
  if (wxProbe.statusCode !== 401 || wxJson.code !== 'WX_LOGIN_FAIL' || !String(wxJson.error || '').includes('40029')) {
    throw new Error(`微信配置探针异常（期望 401 WX_LOGIN_FAIL errcode=40029）: status=${wxProbe.statusCode} body=${wxProbe.body}`);
  }
  console.log('      [OK] 微信 jscode2session 探针 -> 401 (errcode=40029 invalid code，证实 APPID/SECRET 已配置且外网连通)');

  console.log('\n🎉 mori-api 部署与全链路验收全部通过！');
}

async function main() {
  await ensureCollections();
  const zipB64 = buildZipBase64();

  let existing = null;
  try {
    existing = await tc3Call('scf', '2018-04-16', 'GetFunction', {
      FunctionName: FN_NAME,
      Namespace: ENV_ID,
      ShowCode: 'FALSE',
    });
  } catch (e) {
    if (!String(e.code || '').includes('ResourceNotFound')) throw e;
  }

  if (existing && existing.Status === 'CreateFailed') {
    console.log(`[3/6] 清理上次 CreateFailed 的残留函数 ${FN_NAME}...`);
    await tc3Call('scf', '2018-04-16', 'DeleteFunction', {
      FunctionName: FN_NAME,
      Namespace: ENV_ID,
    });
    await new Promise((r) => setTimeout(r, 3000));
    existing = null;
  }

  const envVars = mergeEnvVars(existing?.Environment?.Variables);
  console.log(`[3/6] ${existing ? '更新' : '创建'}云函数 ${FN_NAME} (EnvKeys=${envVars.map((v) => v.Key).join(',')})...`);

  if (!existing) {
    await tc3Call('scf', '2018-04-16', 'CreateFunction', {
      FunctionName: FN_NAME,
      Namespace: ENV_ID,
      Handler: 'index.main',
      Runtime: 'Nodejs18.15',
      MemorySize: 256,
      Timeout: 60,
      Role: 'TCB_QcsRole',
      Stamp: 'MINI_QCBASE',
      InstallDependency: 'TRUE',
      Description: '末日囤货狂云存档与微信登录后端',
      Environment: { Variables: envVars },
      Code: { ZipFile: zipB64 },
    });
    await waitActive();
  } else {
    await tc3Call('scf', '2018-04-16', 'UpdateFunctionCode', {
      FunctionName: FN_NAME,
      Namespace: ENV_ID,
      Handler: existing.Handler || 'index.main',
      ZipFile: zipB64,
    });
    await waitActive();
    await tc3Call('scf', '2018-04-16', 'UpdateFunctionConfiguration', {
      FunctionName: FN_NAME,
      Namespace: ENV_ID,
      MemorySize: existing.MemorySize || 256,
      Timeout: existing.Timeout || 60,
      Environment: { Variables: envVars },
    });
    await waitActive();
  }

  await ensureGatewayRoute();
  await smokeTest();
}

main().catch((err) => {
  console.error('\n❌ 部署失败:', err.message || err);
  process.exit(1);
});
