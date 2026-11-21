import express from 'express';
import { query, getDbMode } from '../db/client.js';
import { requireAuth, requireAdmin } from '../middleware/auth.js';

const router = express.Router();

router.get('/public', async (_req, res) => {
  try {
    const result = await query('SELECT * FROM branding_settings ORDER BY id ASC LIMIT 1');
    const row = result.rows[0] || {};
    res.json({
      business_name: row.business_name || 'Tamas Lounge',
      business_subtitle: row.business_subtitle || 'Lounge & Bar',
      address: row.address || '153 Benin Auchi Road, Eyaen Quarters',
      phone: row.phone || '+234 803 369 7365',
      currency_symbol: row.currency_symbol || '₦',
      receipt_header: row.receipt_header || 'Tamas Lounge — Premium Hospitality',
      receipt_footer: row.receipt_footer || 'Thank you for your patronage!',
      trademark_text: row.trademark_text || 'Built by imax Digital Fusion - 2348033697365',
      accent_color: row.accent_color || '#FF5722',
      show_demo_login: Boolean(row.show_demo_login),
      enabled_payment_methods: row.enabled_payment_methods || 'cash,transfer,pos,cash_transfer,cash_pos',
      db_mode: getDbMode(),
    });
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

router.put('/', requireAuth, requireAdmin, async (req, res) => {
  try {
    const existingRes = await query('SELECT * FROM branding_settings ORDER BY id ASC LIMIT 1');
    const cur = existingRes.rows[0];
    if (!cur) return res.status(404).json({ error: 'Settings record missing' });

    const {
      business_name = cur.business_name,
      business_subtitle = cur.business_subtitle,
      address = cur.address,
      phone = cur.phone,
      currency_symbol = cur.currency_symbol,
      receipt_header = cur.receipt_header,
      receipt_footer = cur.receipt_footer,
      trademark_text = cur.trademark_text,
      accent_color = cur.accent_color,
      show_demo_login = cur.show_demo_login,
      enabled_payment_methods = cur.enabled_payment_methods,
    } = req.body;

    const updated = await query(
      `UPDATE branding_settings
       SET business_name = $1, business_subtitle = $2, address = $3, phone = $4,
           currency_symbol = $5, receipt_header = $6, receipt_footer = $7,
           trademark_text = $8, accent_color = $9, show_demo_login = $10,
           enabled_payment_methods = $11, updated_at = NOW()
       WHERE id = $12
       RETURNING *`,
      [
        business_name,
        business_subtitle,
        address,
        phone,
        currency_symbol,
        receipt_header,
        receipt_footer,
        trademark_text,
        accent_color,
        Boolean(show_demo_login),
        enabled_payment_methods,
        cur.id,
      ]
    );

    res.json({ ...updated.rows[0], db_mode: getDbMode() });
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

export default router;
