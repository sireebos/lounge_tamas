import express from 'express';
import path from 'path';
import fs from 'fs';
import { fileURLToPath } from 'url';
import multer from 'multer';
import { query, withTransaction } from '../db/client.js';
import { requireAuth, requireAdmin } from '../middleware/auth.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const uploadsDir = path.resolve(__dirname, '../../uploads');
if (!fs.existsSync(uploadsDir)) {
  fs.mkdirSync(uploadsDir, { recursive: true });
}

const storage = multer.diskStorage({
  destination: (_req, _file, cb) => cb(null, uploadsDir),
  filename: (_req, file, cb) => {
    const ext = path.extname(file.originalname || '.png').toLowerCase();
    cb(null, `prod_${Date.now()}_${Math.random().toString(36).slice(2, 8)}${ext}`);
  },
});

const upload = multer({
  storage,
  limits: { fileSize: 5 * 1024 * 1024 },
  fileFilter: (_req, file, cb) => {
    const ok = /\.(png|jpe?g|webp|gif)$/i.test(file.originalname || '');
    cb(ok ? null : new Error('Only PNG, JPG, WEBP, or GIF images are allowed'), ok);
  },
});

const router = express.Router();

router.get('/', requireAuth, async (_req, res) => {
  try {
    const result = await query(
      `SELECT id, name, description, category, sub_category, unit, quantity,
              cost_price::float AS cost_price, min_level, reorder_quantity,
              sku, image_path, image_emoji, created_at, updated_at
       FROM inventory_items
       ORDER BY name ASC`
    );
    res.json(result.rows);
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

router.get('/categories', requireAuth, async (_req, res) => {
  try {
    const result = await query(
      `SELECT DISTINCT category FROM inventory_items WHERE category IS NOT NULL AND category <> '' ORDER BY category ASC`
    );
    res.json(result.rows.map((r) => r.category));
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

router.post('/upload', requireAuth, requireAdmin, upload.single('image'), (req, res) => {
  if (!req.file) return res.status(400).json({ error: 'No image file uploaded' });
  res.json({ image_path: `/uploads/${req.file.filename}` });
});

router.post('/', requireAuth, requireAdmin, async (req, res) => {
  try {
    const {
      name,
      description = '',
      category = "Tama's Lounge",
      sub_category = '',
      unit = 'Bottle',
      quantity = 0,
      cost_price = 0,
      min_level = 5,
      reorder_quantity = 10,
      sku = '',
      image_path = '',
      image_emoji = '🍹',
    } = req.body;

    if (!name?.trim()) {
      return res.status(400).json({ error: 'Item name is required' });
    }

    const qty = Math.max(0, Number(quantity) || 0);
    const price = Math.max(0, Number(cost_price) || 0);
    const minLvl = Math.max(0, Number(min_level) || 0);
    const reorderQty = Math.max(0, Number(reorder_quantity) || 0);

    const created = await withTransaction(async (tx) => {
      const insertRes = await tx.query(
        `INSERT INTO inventory_items
          (name, description, category, sub_category, unit, quantity, cost_price, min_level, reorder_quantity, sku, image_path, image_emoji)
         VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11,$12)
         RETURNING id, name, description, category, sub_category, unit, quantity,
                   cost_price::float AS cost_price, min_level, reorder_quantity,
                   sku, image_path, image_emoji, created_at, updated_at`,
        [
          name.trim(),
          description.trim(),
          (category || "Tama's Lounge").trim(),
          (sub_category || '').trim(),
          (unit || 'Bottle').trim(),
          qty,
          price,
          minLvl,
          reorderQty,
          sku.trim(),
          image_path || '',
          image_emoji || '🍹',
        ]
      );
      const item = insertRes.rows[0];
      if (qty > 0) {
        await tx.query(
          `INSERT INTO inventory_logs (item_id, quantity_change, reason, user_id) VALUES ($1, $2, $3, $4)`,
          [item.id, qty, 'Initial stock', req.user.id]
        );
      }
      return item;
    });

    res.status(201).json(created);
  } catch (err) {
    console.error('[Inventory Create]', err);
    res.status(500).json({ error: err.message });
  }
});

router.put('/:id', requireAuth, requireAdmin, async (req, res) => {
  try {
    const id = Number(req.params.id);
    const existingRes = await query('SELECT * FROM inventory_items WHERE id = $1', [id]);
    const existing = existingRes.rows[0];
    if (!existing) return res.status(404).json({ error: 'Item not found' });

    const {
      name = existing.name,
      description = existing.description,
      category = existing.category,
      sub_category = existing.sub_category,
      unit = existing.unit,
      quantity = existing.quantity,
      cost_price = existing.cost_price,
      min_level = existing.min_level,
      reorder_quantity = existing.reorder_quantity,
      sku = existing.sku,
      image_path = existing.image_path,
      image_emoji = existing.image_emoji,
    } = req.body;

    const newQty = Math.max(0, Number(quantity) || 0);
    const delta = newQty - Number(existing.quantity);

    const updated = await withTransaction(async (tx) => {
      const resUpdate = await tx.query(
        `UPDATE inventory_items
         SET name = $1, description = $2, category = $3, sub_category = $4,
             unit = $5, quantity = $6, cost_price = $7, min_level = $8,
             reorder_quantity = $9, sku = $10, image_path = $11, image_emoji = $12,
             updated_at = NOW()
         WHERE id = $13
         RETURNING id, name, description, category, sub_category, unit, quantity,
                   cost_price::float AS cost_price, min_level, reorder_quantity,
                   sku, image_path, image_emoji, created_at, updated_at`,
        [
          name.trim(),
          (description || '').trim(),
          (category || "Tama's Lounge").trim(),
          (sub_category || '').trim(),
          (unit || 'Bottle').trim(),
          newQty,
          Math.max(0, Number(cost_price) || 0),
          Math.max(0, Number(min_level) || 0),
          Math.max(0, Number(reorder_quantity) || 0),
          (sku || '').trim(),
          image_path ?? existing.image_path,
          image_emoji || '🍹',
          id,
        ]
      );
      if (delta !== 0) {
        await tx.query(
          `INSERT INTO inventory_logs (item_id, quantity_change, reason, user_id) VALUES ($1, $2, $3, $4)`,
          [id, delta, delta > 0 ? 'Restock via Edit' : 'Manual adjustment via Edit', req.user.id]
        );
      }
      return resUpdate.rows[0];
    });

    res.json(updated);
  } catch (err) {
    console.error('[Inventory Update]', err);
    res.status(500).json({ error: err.message });
  }
});

router.post('/:id/restock', requireAuth, requireAdmin, async (req, res) => {
  try {
    const id = Number(req.params.id);
    const delta = Number(req.body.delta);
    const reason = (req.body.reason || (delta >= 0 ? 'Restock intake' : 'Stock wastage / adjustment')).trim();

    if (!Number.isFinite(delta) || delta === 0) {
      return res.status(400).json({ error: 'Enter a valid non-zero quantity change' });
    }

    const updated = await withTransaction(async (tx) => {
      const existingRes = await tx.query('SELECT * FROM inventory_items WHERE id = $1', [id]);
      const existing = existingRes.rows[0];
      if (!existing) throw Object.assign(new Error('Item not found'), { statusCode: 404 });

      const nextQty = Math.max(0, Number(existing.quantity) + delta);
      const resUpdate = await tx.query(
        `UPDATE inventory_items SET quantity = $1, updated_at = NOW() WHERE id = $2
         RETURNING id, name, description, category, sub_category, unit, quantity,
                   cost_price::float AS cost_price, min_level, reorder_quantity,
                   sku, image_path, image_emoji, created_at, updated_at`,
        [nextQty, id]
      );

      await tx.query(
        `INSERT INTO inventory_logs (item_id, quantity_change, reason, user_id) VALUES ($1, $2, $3, $4)`,
        [id, delta, reason, req.user.id]
      );

      return resUpdate.rows[0];
    });

    res.json(updated);
  } catch (err) {
    console.error('[Inventory Restock]', err);
    res.status(err.statusCode || 500).json({ error: err.message });
  }
});

router.delete('/:id', requireAuth, requireAdmin, async (req, res) => {
  try {
    await query('DELETE FROM inventory_items WHERE id = $1', [Number(req.params.id)]);
    res.json({ ok: true });
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

export default router;
