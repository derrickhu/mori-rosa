/**
 * 存档 pull / push 处理（集合：mori_playerData）
 *
 * 数据模型：
 *   {
 *     _id,
 *     userId: 'wx:...' | 'dy:...' | 'tap:...' | 'anon:...',
 *     platform: 'wx' | 'anon' | ...,
 *     schemaVersion: number,
 *     updatedAt: number (ms),
 *     baseRemoteUpdatedAt: number (ms),
 *     clientFingerprint: string,
 *     payload: { save: string },
 *     payloadKeys: string[],
 *     lastWriteAt: number (ms)
 *   }
 */

const { httpError } = require('./http');
const { requireUser } = require('./auth');
const { ensureCollection } = require('./db');
const { getMaxBytes } = require('./config');

async function handlePull(req) {
  const { userId, platform } = requireUser(req);
  const col = await ensureCollection('playerData');

  const res = await col.where({ userId }).limit(1).get();
  const doc = (res && Array.isArray(res.data) && res.data[0]) || null;

  if (!doc) {
    return {
      userId,
      platform,
      exists: false,
      schemaVersion: 0,
      updatedAt: 0,
      wipeEpoch: 0,
      payload: {},
      payloadKeys: [],
    };
  }

  return {
    userId,
    platform,
    exists: true,
    schemaVersion: doc.schemaVersion || 0,
    updatedAt: doc.updatedAt || 0,
    wipeEpoch: Number(doc.wipeEpoch) || 0,
    payload: doc.payload || {},
    payloadKeys: Array.isArray(doc.payloadKeys)
      ? doc.payloadKeys
      : Object.keys(doc.payload || {}),
    clientFingerprint: doc.clientFingerprint || '',
  };
}

async function handlePush(req) {
  const { userId, platform } = requireUser(req);
  const body = req.body || {};

  const schemaVersion = Number(body.schemaVersion);
  const updatedAt = Number(body.updatedAt);
  const baseRemoteUpdatedAt = Number(body.baseRemoteUpdatedAt || 0);
  const clientWipeEpoch = Number(body.wipeEpoch || 0);
  const payload = body.payload;
  const clientFingerprint = String(body.clientFingerprint || '').slice(0, 200);
  const force = body.force === true || body.forceOverwrite === true;

  if (!Number.isFinite(schemaVersion) || schemaVersion <= 0) {
    throw httpError(400, 'BAD_SCHEMA', 'schemaVersion 非法');
  }
  if (!Number.isFinite(updatedAt) || updatedAt <= 0) {
    throw httpError(400, 'BAD_UPDATED_AT', 'updatedAt 非法');
  }
  if (!Number.isFinite(baseRemoteUpdatedAt) || baseRemoteUpdatedAt < 0) {
    throw httpError(400, 'BAD_BASE_REMOTE_UPDATED_AT', 'baseRemoteUpdatedAt 非法');
  }
  if (!payload || typeof payload !== 'object' || Array.isArray(payload)) {
    throw httpError(400, 'BAD_PAYLOAD', 'payload 必须是 object');
  }

  const size = Buffer.byteLength(JSON.stringify(payload), 'utf8');
  const maxBytes = getMaxBytes();
  if (size > maxBytes) {
    throw httpError(413, 'PAYLOAD_TOO_LARGE', `payload 超限: ${size}B > ${maxBytes}B`);
  }

  const payloadKeys = [];
  for (const k of Object.keys(payload)) {
    const v = payload[k];
    if (typeof v !== 'string') {
      throw httpError(400, 'BAD_PAYLOAD_VALUE', `payload[${k}] 必须是字符串`);
    }
    payloadKeys.push(k);
  }

  const col = await ensureCollection('playerData');
  const existingRes = await col.where({ userId }).limit(1).get();
  const existing = (existingRes && Array.isArray(existingRes.data) && existingRes.data[0]) || null;
  const serverWipeEpoch = existing ? (Number(existing.wipeEpoch) || 0) : 0;

  if (existing && !force) {
    const prevUpdatedAt = Number(existing.updatedAt) || 0;
    // 防多端幽灵复活铁律：旧端 wipeEpoch 落后于云端墓碑代际号时直接拒收
    if (serverWipeEpoch > 0 && clientWipeEpoch < serverWipeEpoch) {
      throw Object.assign(
        httpError(
          409,
          'WIPED_BY_OTHER_CLIENT',
          `云端已被其他终端清档 serverWipeEpoch=${serverWipeEpoch} > clientWipeEpoch=${clientWipeEpoch}`,
        ),
        {
          data: {
            wipeEpoch: serverWipeEpoch,
            remote: {
              schemaVersion: existing.schemaVersion || 0,
              updatedAt: prevUpdatedAt,
              wipeEpoch: serverWipeEpoch,
              payload: existing.payload || {},
              payloadKeys: Array.isArray(existing.payloadKeys)
                ? existing.payloadKeys
                : Object.keys(existing.payload || {}),
            },
          },
        },
      );
    }
    if (updatedAt < prevUpdatedAt || baseRemoteUpdatedAt < prevUpdatedAt) {
      throw Object.assign(
        httpError(
          409,
          'STALE_UPDATE',
          `服务端已有更新版本 remote=${prevUpdatedAt} > local=${updatedAt}, base=${baseRemoteUpdatedAt}`,
        ),
        {
          data: {
            wipeEpoch: serverWipeEpoch,
            remote: {
              schemaVersion: existing.schemaVersion || 0,
              updatedAt: prevUpdatedAt,
              wipeEpoch: serverWipeEpoch,
              payload: existing.payload || {},
              payloadKeys: Array.isArray(existing.payloadKeys)
                ? existing.payloadKeys
                : Object.keys(existing.payload || {}),
            },
          },
        },
      );
    }
  }

  const effectiveWipeEpoch = force ? Math.max(serverWipeEpoch, clientWipeEpoch) : serverWipeEpoch;
  const mergedPayload = force ? {} : { ...(existing && existing.payload ? existing.payload : {}) };
  for (const k of Object.keys(payload)) {
    const v = payload[k];
    if (v === undefined || v === null) {
      delete mergedPayload[k];
    } else {
      mergedPayload[k] = v;
    }
  }
  const mergedPayloadKeys = Object.keys(mergedPayload);
  const mergedSize = Buffer.byteLength(JSON.stringify(mergedPayload), 'utf8');
  if (mergedSize > maxBytes) {
    throw httpError(413, 'PAYLOAD_TOO_LARGE', `payload 超限: ${mergedSize}B > ${maxBytes}B`);
  }

  const now = Date.now();
  const docData = {
    userId,
    platform,
    schemaVersion,
    updatedAt,
    baseRemoteUpdatedAt,
    wipeEpoch: effectiveWipeEpoch,
    clientFingerprint,
    payload: mergedPayload,
    payloadKeys: mergedPayloadKeys,
    lastWriteAt: now,
  };

  if (existing && existing._id) {
    await col.doc(existing._id).update(docData);
    return { userId, updatedAt, wipeEpoch: effectiveWipeEpoch, savedAt: now, mode: 'update', sizeBytes: mergedSize };
  }

  const addRes = await col.add(docData);
  return {
    userId,
    updatedAt,
    wipeEpoch: effectiveWipeEpoch,
    savedAt: now,
    mode: 'insert',
    sizeBytes: mergedSize,
    _id: addRes && (addRes.id || addRes._id),
  };
}

/**
 * 全工作室标准 GM 远端清档：
 * 严禁裸 remove() 留空洞导致其他在线终端 3 秒后把旧档重新 insert 复活！
 * 原子递增 wipeEpoch = prev + 1，并以客户端全新初始档（或空墓碑）覆写文档。
 */
async function handleWipe(req) {
  const { userId, platform } = requireUser(req);
  const body = req.body || {};

  const schemaVersion = Number(body.schemaVersion) > 0 ? Number(body.schemaVersion) : 1;
  const now = Date.now();
  const rawUpdatedAt = Number(body.updatedAt);
  const updatedAt = Number.isFinite(rawUpdatedAt) && rawUpdatedAt > 0 ? Math.max(rawUpdatedAt, now) : now;
  const clientFingerprint = String(body.clientFingerprint || '').slice(0, 200);
  const rawPayload = body.payload && typeof body.payload === 'object' && !Array.isArray(body.payload)
    ? body.payload
    : {};

  const cleanPayload = {};
  for (const k of Object.keys(rawPayload)) {
    if (typeof rawPayload[k] === 'string') {
      cleanPayload[k] = rawPayload[k];
    }
  }
  const size = Buffer.byteLength(JSON.stringify(cleanPayload), 'utf8');
  const maxBytes = getMaxBytes();
  if (size > maxBytes) {
    throw httpError(413, 'PAYLOAD_TOO_LARGE', `wipe payload 超限: ${size}B > ${maxBytes}B`);
  }

  const col = await ensureCollection('playerData');
  const existingRes = await col.where({ userId }).limit(1).get();
  const existing = (existingRes && Array.isArray(existingRes.data) && existingRes.data[0]) || null;
  const nextWipeEpoch = (existing ? (Number(existing.wipeEpoch) || 0) : 0) + 1;
  const finalUpdatedAt = existing ? Math.max(updatedAt, (Number(existing.updatedAt) || 0) + 1) : updatedAt;

  const docData = {
    userId,
    platform,
    schemaVersion,
    updatedAt: finalUpdatedAt,
    baseRemoteUpdatedAt: finalUpdatedAt,
    wipeEpoch: nextWipeEpoch,
    clientFingerprint,
    payload: cleanPayload,
    payloadKeys: Object.keys(cleanPayload),
    lastWriteAt: now,
    lastWipedAt: now,
  };

  if (existing && existing._id) {
    await col.doc(existing._id).set(docData);
    return {
      userId,
      wiped: true,
      wipeEpoch: nextWipeEpoch,
      updatedAt: finalUpdatedAt,
      savedAt: now,
      mode: 'wipe-tombstone',
    };
  }

  const addRes = await col.add(docData);
  return {
    userId,
    wiped: true,
    wipeEpoch: nextWipeEpoch,
    updatedAt: finalUpdatedAt,
    savedAt: now,
    mode: 'wipe-insert',
    _id: addRes && (addRes.id || addRes._id),
  };
}

module.exports = {
  handlePull,
  handlePush,
  handleWipe,
};
