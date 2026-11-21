import path from 'path';
import fs from 'fs';
import { fileURLToPath } from 'url';
import pg from 'pg';
import { PGlite } from '@electric-sql/pglite';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const pgDataDir = path.resolve(__dirname, '../../pgdata');

let pool = null;
let pglite = null;
let mode = 'embedded-pglite';

export async function initDbClient() {
  const databaseUrl = (process.env.DATABASE_URL || '').trim();

  if (databaseUrl) {
    try {
      pool = new pg.Pool({
        connectionString: databaseUrl,
        ssl: databaseUrl.includes('sslmode=require') ? { rejectUnauthorized: false } : undefined,
      });
      await pool.query('SELECT 1');
      mode = 'postgresql-server';
      console.log('[DB] Connected to external PostgreSQL server.');
      return;
    } catch (err) {
      console.error('[DB] External PostgreSQL connection failed, falling back to embedded PGlite:', err.message);
      if (pool) {
        await pool.end().catch(() => {});
        pool = null;
      }
    }
  }

  if (!fs.existsSync(pgDataDir)) {
    fs.mkdirSync(pgDataDir, { recursive: true });
  }
  pglite = new PGlite(pgDataDir);
  await pglite.waitReady;
  mode = 'embedded-pglite';
  console.log(`[DB] Running embedded PostgreSQL (PGlite) at ${pgDataDir}`);
}

export function getDbMode() {
  return mode;
}

export async function query(text, params = []) {
  if (pool) {
    return pool.query(text, params);
  }
  if (!pglite) throw new Error('Database not initialized');
  return pglite.query(text, params);
}

export async function exec(sql) {
  if (pool) {
    return pool.query(sql);
  }
  if (!pglite) throw new Error('Database not initialized');
  return pglite.exec(sql);
}

export async function withTransaction(fn) {
  if (pool) {
    const client = await pool.connect();
    try {
      await client.query('BEGIN');
      const result = await fn({
        query: (text, params = []) => client.query(text, params),
      });
      await client.query('COMMIT');
      return result;
    } catch (err) {
      await client.query('ROLLBACK');
      throw err;
    } finally {
      client.release();
    }
  }

  if (!pglite) throw new Error('Database not initialized');
  return pglite.transaction(async (tx) => {
    return fn({
      query: (text, params = []) => tx.query(text, params),
    });
  });
}
