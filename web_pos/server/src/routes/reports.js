import express from 'express';
import { query } from '../db/client.js';
import { requireAuth, requireAdmin } from '../middleware/auth.js';

const router = express.Router();

router.get('/dashboard', requireAuth, requireAdmin, async (req, res) => {
  try {
    const date = req.query.date || new Date().toISOString().slice(0, 10);

    const kpiRes = await query(
      `SELECT
         COUNT(*)::int AS orders_today,
         COALESCE(SUM(total), 0)::float AS revenue_today,
         COALESCE(AVG(total), 0)::float AS avg_order_value
       FROM orders
       WHERE DATE(created_at) = $1 AND status = 'completed'`,
      [date]
    );

    const invKpiRes = await query(
      `SELECT
         COUNT(*)::int AS total_products,
         COUNT(*) FILTER (WHERE quantity <= min_level AND quantity > 0)::int AS low_stock_count,
         COUNT(*) FILTER (WHERE quantity <= 0)::int AS out_of_stock_count,
         COALESCE(SUM(quantity * cost_price), 0)::float AS total_stock_value
       FROM inventory_items`
    );

    const paymentBreakdownRes = await query(
      `SELECT payment_method, COUNT(*)::int AS count, COALESCE(SUM(total), 0)::float AS total
       FROM orders
       WHERE DATE(created_at) = $1 AND status = 'completed'
       GROUP BY payment_method
       ORDER BY total DESC`,
      [date]
    );

    const topItemsRes = await query(
      `SELECT oi.item_name, SUM(oi.quantity)::int AS qty_sold, COALESCE(SUM(oi.total), 0)::float AS revenue
       FROM order_items oi
       JOIN orders o ON o.id = oi.order_id
       WHERE DATE(o.created_at) = $1 AND o.status = 'completed'
       GROUP BY oi.item_name
       ORDER BY revenue DESC
       LIMIT 8`,
      [date]
    );

    const lowStockRes = await query(
      `SELECT id, name, category, unit, quantity, min_level
       FROM inventory_items
       WHERE quantity <= min_level
       ORDER BY quantity ASC
       LIMIT 10`
    );

    res.json({
      date,
      kpis: {
        ...kpiRes.rows[0],
        ...invKpiRes.rows[0],
      },
      payment_breakdown: paymentBreakdownRes.rows,
      top_items: topItemsRes.rows,
      low_stock_items: lowStockRes.rows,
    });
  } catch (err) {
    console.error('[Reports Dashboard]', err);
    res.status(500).json({ error: err.message });
  }
});

router.get('/waiters', requireAuth, requireAdmin, async (req, res) => {
  try {
    const date = req.query.date || new Date().toISOString().slice(0, 10);

    const waitersRes = await query(
      `SELECT
         COALESCE(o.waiter_id, 0) AS waiter_id,
         COALESCE(NULLIF(o.waiter_name, ''), 'Unassigned') AS waiter_name,
         COUNT(*)::int AS total_orders,
         COALESCE(SUM(o.total), 0)::float AS total_sales,
         COALESCE(SUM(CASE WHEN o.payment_method = 'cash' THEN o.total ELSE 0 END), 0)::float AS cash_total,
         COALESCE(SUM(CASE WHEN o.payment_method = 'transfer' THEN o.total ELSE 0 END), 0)::float AS transfer_total,
         COALESCE(SUM(CASE WHEN o.payment_method = 'pos' THEN o.total ELSE 0 END), 0)::float AS pos_total,
         COALESCE(SUM(CASE WHEN o.payment_method NOT IN ('cash','transfer','pos') THEN o.total ELSE 0 END), 0)::float AS split_total
       FROM orders o
       WHERE DATE(o.created_at) = $1 AND o.status = 'completed'
       GROUP BY o.waiter_id, o.waiter_name
       ORDER BY total_sales DESC`,
      [date]
    );

    res.json({ date, waiters: waitersRes.rows });
  } catch (err) {
    console.error('[Reports Waiters]', err);
    res.status(500).json({ error: err.message });
  }
});

router.get('/cashiers', requireAuth, requireAdmin, async (req, res) => {
  try {
    const date = req.query.date || new Date().toISOString().slice(0, 10);

    const cashiersRes = await query(
      `SELECT
         COALESCE(o.user_id, 0) AS user_id,
         COALESCE(NULLIF(o.operator_name, ''), 'System') AS operator_name,
         COUNT(*)::int AS total_orders,
         COALESCE(SUM(o.total), 0)::float AS total_sales,
         COALESCE(SUM(CASE WHEN o.payment_method = 'cash' THEN o.total ELSE 0 END), 0)::float AS cash_total,
         COALESCE(SUM(CASE WHEN o.payment_method = 'transfer' THEN o.total ELSE 0 END), 0)::float AS transfer_total,
         COALESCE(SUM(CASE WHEN o.payment_method = 'pos' THEN o.total ELSE 0 END), 0)::float AS pos_total
       FROM orders o
       WHERE DATE(o.created_at) = $1 AND o.status = 'completed'
       GROUP BY o.user_id, o.operator_name
       ORDER BY total_sales DESC`,
      [date]
    );

    res.json({ date, cashiers: cashiersRes.rows });
  } catch (err) {
    console.error('[Reports Cashiers]', err);
    res.status(500).json({ error: err.message });
  }
});

router.get('/daily-stock', requireAuth, requireAdmin, async (req, res) => {
  try {
    const date = req.query.date || new Date().toISOString().slice(0, 10);

    const itemsRes = await query(
      `SELECT id, name, category, unit, quantity, cost_price::float AS unit_price
       FROM inventory_items
       ORDER BY category ASC, name ASC`
    );

    const soldRes = await query(
      `SELECT oi.inventory_item_id AS item_id, SUM(oi.quantity)::int AS sold, COALESCE(SUM(oi.total), 0)::float AS revenue
       FROM order_items oi
       JOIN orders o ON o.id = oi.order_id
       WHERE DATE(o.created_at) = $1 AND o.status = 'completed' AND oi.inventory_item_id IS NOT NULL
       GROUP BY oi.inventory_item_id`,
      [date]
    );

    const logsTodayRes = await query(
      `SELECT
         item_id,
         COALESCE(SUM(CASE WHEN quantity_change > 0 THEN quantity_change ELSE 0 END), 0)::int AS added,
         COALESCE(SUM(CASE WHEN quantity_change < 0 AND reason NOT LIKE 'Sold in Order%' THEN ABS(quantity_change) ELSE 0 END), 0)::int AS wasted
       FROM inventory_logs
       WHERE DATE(created_at) = $1
       GROUP BY item_id`,
      [date]
    );

    const logsAfterRes = await query(
      `SELECT item_id, COALESCE(SUM(quantity_change), 0)::int AS net_after
       FROM inventory_logs
       WHERE DATE(created_at) > $1
       GROUP BY item_id`,
      [date]
    );

    const soldMap = new Map(soldRes.rows.map((r) => [r.item_id, r]));
    const logsTodayMap = new Map(logsTodayRes.rows.map((r) => [r.item_id, r]));
    const logsAfterMap = new Map(logsAfterRes.rows.map((r) => [r.item_id, r.net_after]));

    let totalUnitsSold = 0;
    let totalUnitsAdded = 0;
    let totalUnitsWasted = 0;
    let totalSalesValue = 0;

    const rows = itemsRes.rows.map((item) => {
      const s = soldMap.get(item.id) || { sold: 0, revenue: 0 };
      const l = logsTodayMap.get(item.id) || { added: 0, wasted: 0 };
      const netAfter = logsAfterMap.get(item.id) || 0;

      const closingStock = Math.max(0, Number(item.quantity) - netAfter);
      const openingStock = Math.max(0, closingStock + s.sold + l.wasted - l.added);

      totalUnitsSold += s.sold;
      totalUnitsAdded += l.added;
      totalUnitsWasted += l.wasted;
      totalSalesValue += s.revenue;

      return {
        id: item.id,
        name: item.name,
        category: item.category,
        unit: item.unit,
        unit_price: item.unit_price,
        opening_stock: openingStock,
        units_added: l.added,
        units_sold: s.sold,
        units_wasted: l.wasted,
        closing_stock: closingStock,
        sales_value: s.revenue,
      };
    });

    res.json({
      date,
      summary: {
        total_units_sold: totalUnitsSold,
        total_units_added: totalUnitsAdded,
        total_units_wasted: totalUnitsWasted,
        total_sales_value: totalSalesValue,
      },
      rows,
    });
  } catch (err) {
    console.error('[Reports Daily Stock]', err);
    res.status(500).json({ error: err.message });
  }
});

export default router;
