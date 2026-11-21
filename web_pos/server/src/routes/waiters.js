import express from 'express';
import { query } from '../db/client.js';
import { requireAuth, requireAdmin } from '../middleware/auth.js';

const router = express.Router();

router.get('/', requireAuth, async (req, res) => {
  try {
    const activeOnly = req.query.active === 'true';
    const sql = activeOnly
      ? 'SELECT * FROM waiters WHERE is_active = TRUE ORDER BY name ASC'
      : 'SELECT * FROM waiters ORDER BY name ASC';
    const result = await query(sql);
    res.json(result.rows);
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

router.post('/', requireAuth, requireAdmin, async (req, res) => {
  try {
    const { name, code, phone = '' } = req.body;
    if (!name?.trim()) return res.status(400).json({ error: 'Waiter name is required' });
    const countRes = await query('SELECT COUNT(*)::int AS cnt FROM waiters');
    const finalCode = (code || '').trim() || `W${String(countRes.rows[0].cnt + 1).padStart(2, '0')}`;
    const result = await query(
      `INSERT INTO waiters (name, code, phone, is_active) VALUES ($1, $2, $3, TRUE) RETURNING *`,
      [name.trim(), finalCode, phone.trim()]
    );
    res.status(201).json(result.rows[0]);
  } catch (err) {
    if (err.message?.includes('unique') || err.code === '23505') {
      return res.status(409).json({ error: 'Waiter code already exists' });
    }
    res.status(500).json({ error: err.message });
  }
});

router.patch('/:id', requireAuth, requireAdmin, async (req, res) => {
  try {
    const id = Number(req.params.id);
    const { name, phone, is_active } = req.body;
    const existing = await query('SELECT * FROM waiters WHERE id = $1', [id]);
    if (!existing.rows[0]) return res.status(404).json({ error: 'Waiter not found' });
    const w = existing.rows[0];
    const result = await query(
      `UPDATE waiters SET name = $1, phone = $2, is_active = $3 WHERE id = $4 RETURNING *`,
      [name ?? w.name, phone ?? w.phone, is_active ?? w.is_active, id]
    );
    res.json(result.rows[0]);
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

router.delete('/:id', requireAuth, requireAdmin, async (req, res) => {
  try {
    await query('DELETE FROM waiters WHERE id = $1', [Number(req.params.id)]);
    res.json({ ok: true });
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

export default router;
