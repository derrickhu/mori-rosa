const tcb = require('@cloudbase/node-sdk');
const { getCollectionName } = require('./config');

let app = null;
const ensured = new Set();

function getApp() {
  if (app) return app;
  app = tcb.init({
    env: process.env.TCB_ENV || tcb.SYMBOL_CURRENT_ENV,
  });
  return app;
}

function getDb() {
  return getApp().database();
}

async function ensureCollectionByName(name) {
  if (ensured.has(name)) return getDb().collection(name);
  const db = getDb();
  try {
    await db.createCollection(name);
  } catch (err) {
    const msg = String((err && (err.code || err.message)) || err || '');
    if (
      !msg.includes('Exist') &&
      !msg.includes('exist') &&
      !msg.includes('already') &&
      !msg.includes('ResourceInUse')
    ) {
      console.warn(`[db] createCollection(${name}) notice:`, msg);
    }
  }
  ensured.add(name);
  return db.collection(name);
}

async function ensureCollection(suffix = 'playerData') {
  return ensureCollectionByName(getCollectionName(suffix));
}

function getCollection() {
  return getDb().collection(getCollectionName('playerData'));
}

function collection(suffix) {
  return getDb().collection(getCollectionName(suffix));
}

module.exports = {
  getApp,
  getDb,
  getCollection,
  collection,
  ensureCollection,
};
