/**
 * 《末日囤货狂》云存档后端（CloudBase 云函数 + HTTP 访问服务）
 *
 * 路由（POST/GET JSON）：
 *   GET/POST /health     健康检查
 *   POST     /login      wx code2session / anon，签发 JWT
 *   POST     /save/pull  拉取当前用户云端存档
 *   POST     /save/push  写入云端存档（updatedAt + baseRemoteUpdatedAt 乐观锁防旧档回写）
 *
 * 环境变量（仅配置在 CloudBase 云函数端，严禁入库或写入客户端）：
 *   GAME_KEY=mori
 *   MORI_JWT_SECRET            必填（强随机密钥）
 *   MORI_WX_APPID              微信小游戏 AppID
 *   MORI_WX_SECRET             微信小游戏 AppSecret（仅服务端 jscode2session）
 *   MORI_SAVE_MAX_BYTES        可选，默认 262144 (256KB)
 *   MORI_TOKEN_TTL_SEC         可选，默认 604800 (7天)
 *
 * 集合（共用环境 rosa-env-d7grf78r5dbd37323）：
 *   mori_playerData（userId 唯一索引）
 *   mori_wxSessions（userId 唯一索引）
 */

const { getGameKey } = require('./lib/config');
const { handleLogin } = require('./lib/auth');
const { handlePull, handlePush, handleWipe } = require('./lib/save');
const { respond, parseEvent, preflight } = require('./lib/http');

const ROUTES = {
  'GET /health': async () => ({ ok: true, gameKey: getGameKey(), ts: Date.now() }),
  'POST /health': async () => ({ ok: true, gameKey: getGameKey(), ts: Date.now() }),
  'POST /login': handleLogin,
  'POST /save/pull': handlePull,
  'POST /save/push': handlePush,
  'POST /save/wipe': handleWipe,
};

exports.main = async (event, context) => {
  try {
    if (event && event.httpMethod === 'OPTIONS') {
      return preflight();
    }

    const req = parseEvent(event);
    const key = `${req.method} ${req.path}`;
    const handler = ROUTES[key];
    if (!handler) {
      return respond(404, { ok: false, code: 'NOT_FOUND', error: `no route: ${key}` });
    }

    const result = await handler(req, context);
    if (result && typeof result === 'object' && 'statusCode' in result) {
      return result;
    }
    return respond(200, { ok: true, data: result });
  } catch (error) {
    const code = error && error.code ? error.code : 'INTERNAL';
    const status = error && error.status ? error.status : 500;
    const message = (error && error.message) || String(error);
    console.error('[mori-api] error:', code, message, error && error.stack);
    const out = { ok: false, code, error: message };
    if (error && error.data !== undefined) {
      out.data = error.data;
    }
    return respond(status, out);
  }
};
