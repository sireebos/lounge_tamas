import dotenv from 'dotenv';
import path from 'path';
import fs from 'fs';
import { fileURLToPath } from 'url';
import express from 'express';
import cors from 'cors';

import { initDbClient, getDbMode } from './db/client.js';
import { runSchema } from './db/schema.js';
import { runSeed } from './db/seed.js';

import authRoutes from './routes/auth.js';
import waitersRoutes from './routes/waiters.js';
import inventoryRoutes from './routes/inventory.js';
import ordersRoutes from './routes/orders.js';
import reportsRoutes from './routes/reports.js';
import settingsRoutes from './routes/settings.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
dotenv.config({ path: path.resolve(__dirname, '../../.env') });

const app = express();
const PORT = Number(process.env.PORT) || 4000;

app.use(cors());
app.use(express.json({ limit: '10mb' }));

// Static assets: reuse existing desktop product images & branding
const resourcesDir = path.resolve(__dirname, '../../../Resources');
const productsDir = path.join(resourcesDir, 'Products');
const uploadsDir = path.resolve(__dirname, '../uploads');
if (!fs.existsSync(uploadsDir)) fs.mkdirSync(uploadsDir, { recursive: true });

app.use('/products', express.static(productsDir));
app.use('/assets', express.static(resourcesDir));
app.use('/uploads', express.static(uploadsDir));

// Health check
app.get('/api/health', (_req, res) => {
  res.json({ status: 'ok', database: getDbMode(), timestamp: new Date().toISOString() });
});

// API Routes
app.use('/api/auth', authRoutes);
app.use('/api/waiters', waitersRoutes);
app.use('/api/inventory', inventoryRoutes);
app.use('/api/orders', ordersRoutes);
app.use('/api/reports', reportsRoutes);
app.use('/api/settings', settingsRoutes);

// Serve built React frontend in production
const clientDist = path.resolve(__dirname, '../../client/dist');
if (fs.existsSync(clientDist)) {
  app.use(express.static(clientDist));
  app.get('*', (_req, res) => {
    res.sendFile(path.join(clientDist, 'index.html'));
  });
}

async function start() {
  await initDbClient();
  await runSchema();
  await runSeed();

  app.listen(PORT, '0.0.0.0', () => {
    console.log(`[Tamas Web POS API] Running on http://localhost:${PORT} (DB: ${getDbMode()})`);
  });
}

start().catch((err) => {
  console.error('[Fatal Startup Error]', err);
  process.exit(1);
});
