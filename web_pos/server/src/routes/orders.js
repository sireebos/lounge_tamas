import express from 'express';
import { query, withTransaction } from '../db/client.js';
import { requireAuth, requireAdmin } from '../middleware/auth.js';

const router = express.Router();

router.get('/', requireAuth, async (req, res) => {
  try {
    const { date, waiter_id, status, limit = 100 } = req.query;
    const conditions = [];
    const params = [];

    if (date) {
      params.push(date);
      conditions.push(`DATE(o.created_at) = $${params.length}`);
    }
    if (waiter_id) {
      params.push(Number(waiter_id));
      conditions.push(`o.waiter_id = $${params.length}`);
    }
    if (status) {
      params.push(status);
      conditions.push(`o.status = $${params.length}`);
    }

    const where = conditions.length ? `WHERE ${conditions.join(' AND ')}` : '';
    params.push(Math.min(500, Number(limit) || 100));

    const ordersRes = await query(
      `SELECT o.id, o.order_number, o.table_number, o.user_id, o.operator_name,
              o.waiter_id, o.waiter_name, o.status, o.payment_method, o.payment_details,
              o.subtotal::float AS subtotal, o.discount::float AS discount, o.total::float AS total,
              o.notes, o.created_at
       FROM orders o
       ${where}
       ORDER BY o.created_at DESC
       LIMIT $${params.length}`,
      params
    );

    const orders = ordersRes.rows;
    if (orders.length > 0) {
      const ids = orders.map((o) => o.id);
      const itemsRes = await query(
        `SELECT id, order_id, inventory_item_id, item_name, unit, quantity,
                price::float AS price, total::float AS total, image_path
         FROM order_items
         WHERE order_id = ANY($1::int[])
         ORDER BY id ASC`,
        [ids]
      );
      const byOrder = new Map();
      for (const it of itemsRes.rows) {
        if (!byOrder.has(it.order_id)) byOrder.set(it.order_id, []);
        byOrder.get(it.order_id).push(it);
      }
      for (const o of orders) {
        o.items = byOrder.get(o.id) || [];
      }
    }

    res.json(orders);
  } catch (err) {
    console.error('[Orders List]', err);
    res.status(500).json({ error: err.message });
  }
});

router.post('/', requireAuth, async (req, res) => {
  try {
    const {
      waiter_id,
      waiter_name = '',
      table_number = 'Walk-in',
      payment_method = 'cash',
      payment_details = {},
      discount = 0,
      notes = '',
      items = [],
    } = req.body;

    if (!waiter_id || !waiter_name.trim()) {
      return res.status(400).json({ error: 'Please select a waiter before placing the order' });
    }
    if (!Array.isArray(items) || items.length === 0) {
      return res.status(400).json({ error: 'Order must contain at least one item' });
    }

    const createdOrder = await withTransaction(async (tx) => {
      // Generate daily sequential order number: ORD-YYMMDD-0001
      const now = new Date();
      const yy = String(now.getFullYear()).slice(-2);
      const mm = String(now.getMonth() + 1).padStart(2, '0');
      const dd = String(now.getDate()).padStart(2, '0');
      const todayCountRes = await tx.query(
        `SELECT COUNT(*)::int AS cnt FROM orders WHERE DATE(created_at) = CURRENT_DATE`
      );
      const seq = todayCountRes.rows[0].cnt + 1;
      const orderNumber = `ORD-${yy}${mm}${dd}-${String(seq).padStart(4, '0')}`;

      let subtotal = 0;
      const resolvedItems = [];

      for (const line of items) {
        const invId = Number(line.inventory_item_id || line.id);
        const qty = Math.max(1, Number(line.quantity) || 1);

        const invRes = await tx.query('SELECT * FROM inventory_items WHERE id = $1', [invId]);
        const inv = invRes.rows[0];
        if (!inv) {
          throw Object.assign(new Error(`Product #${invId} not found in inventory`), { statusCode: 400 });
        }
        if (Number(inv.quantity) < qty) {
          throw Object.assign(
            new Error(`Insufficient stock for "${inv.name}". Available: ${inv.quantity}, Requested: ${qty}`),
            { statusCode: 400 }
          );
        }

        const unitPrice = Number(inv.cost_price);
        const lineTotal = unitPrice * qty;
        subtotal += lineTotal;

        // Deduct stock atomically
        await tx.query(
          `UPDATE inventory_items SET quantity = quantity - $1, updated_at = NOW() WHERE id = $2`,
          [qty, inv.id]
        );

        await tx.query(
          `INSERT INTO inventory_logs (item_id, quantity_change, reason, user_id)
           VALUES ($1, $2, $3, $4)`,
          [inv.id, -qty, `Sold in Order #${orderNumber} (${waiter_name.trim()})`, req.user.id]
        );

        resolvedItems.push({
          inventory_item_id: inv.id,
          item_name: inv.name,
          unit: inv.unit || 'Bottle',
          quantity: qty,
          price: unitPrice,
          total: lineTotal,
          image_path: inv.image_path || '',
        });
      }

      const disc = Math.max(0, Math.min(subtotal, Number(discount) || 0));
      const total = Math.max(0, subtotal - disc);

      const orderRes = await tx.query(
        `INSERT INTO orders (
          order_number, table_number, user_id, operator_name, waiter_id, waiter_name,
          status, payment_method, payment_details, subtotal, discount, total, notes
         ) VALUES ($1,$2,$3,$4,$5,$6,'completed',$7,$8,$9,$10,$11,$12)
         RETURNING id, order_number, table_number, user_id, operator_name, waiter_id, waiter_name,
                   status, payment_method, payment_details, subtotal::float AS subtotal,
                   discount::float AS discount, total::float AS total, notes, created_at`,
        [
          orderNumber,
          (table_number || 'Walk-in').trim(),
          req.user.id,
          req.user.name || req.user.email,
          Number(waiter_id),
          waiter_name.trim(),
          payment_method,
          JSON.stringify(payment_details || {}),
          subtotal,
          disc,
          total,
          notes || '',
        ]
      );

      const order = orderRes.rows[0];
      order.items = [];

      for (const line of resolvedItems) {
        const oiRes = await tx.query(
          `INSERT INTO order_items (order_id, inventory_item_id, item_name, unit, quantity, price, total, image_path)
           VALUES ($1,$2,$3,$4,$5,$6,$7,$8)
           RETURNING id, order_id, inventory_item_id, item_name, unit, quantity,
                     price::float AS price, total::float AS total, image_path`,
          [
            order.id,
            line.inventory_item_id,
            line.item_name,
            line.unit,
            line.quantity,
            line.price,
            line.total,
            line.image_path,
          ]
        );
        order.items.push(oiRes.rows[0]);
      }

      return order;
    });

    res.status(201).json(createdOrder);
  } catch (err) {
    console.error('[Orders Create]', err);
    res.status(err.statusCode || 500).json({ error: err.message });
  }
});

router.delete('/:id', requireAuth, requireAdmin, async (req, res) => {
  try {
    await query('DELETE FROM orders WHERE id = $1', [Number(req.params.id)]);
    res.json({ ok: true });
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

export default router;
