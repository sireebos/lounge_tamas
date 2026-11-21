import React, { useEffect, useState, useCallback } from 'react';
import { Printer, Search, Calendar } from 'lucide-react';
import { api, formatMoney, PAYMENT_METHOD_LABELS } from '../api/client';
import { useAuth } from '../context/AuthContext';
import ReceiptModal from '../components/ReceiptModal';

export default function SalesHistoryPage({ onToast }) {
  const { settings } = useAuth();
  const currency = settings?.currency_symbol || '₦';

  const [orders, setOrders] = useState([]);
  const [loading, setLoading] = useState(true);
  const [date, setDate] = useState(new Date().toISOString().slice(0, 10));
  const [search, setSearch] = useState('');
  const [previewOrder, setPreviewOrder] = useState(null);

  const loadOrders = useCallback(async () => {
    setLoading(true);
    try {
      const qs = date ? `?date=${encodeURIComponent(date)}` : '';
      const data = await api(`/api/orders${qs}`);
      setOrders(data);
    } catch (err) {
      onToast?.(err.message, 'error');
    } finally {
      setLoading(false);
    }
  }, [date, onToast]);

  useEffect(() => {
    loadOrders();
  }, [loadOrders]);

  const filtered = orders.filter((o) => {
    const q = search.trim().toLowerCase();
    if (!q) return true;
    return (
      (o.order_number || '').toLowerCase().includes(q) ||
      (o.waiter_name || '').toLowerCase().includes(q) ||
      (o.table_number || '').toLowerCase().includes(q)
    );
  });

  const totalRev = filtered.reduce((s, o) => s + Number(o.total || 0), 0);

  return (
    <div className="h-full flex flex-col overflow-hidden p-5 max-w-7xl mx-auto w-full">
      <div className="flex flex-wrap items-center justify-between gap-3 mb-5 shrink-0">
        <div>
          <h2 className="text-lg font-bold text-slate-900">Sales History</h2>
          <p className="text-xs text-slate-500">
            {filtered.length} orders · Total{' '}
            <span className="font-semibold text-slate-800 font-mono-receipt">
              {formatMoney(totalRev, currency)}
            </span>
          </p>
        </div>

        <div className="flex items-center gap-2">
          <div className="relative">
            <Calendar className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
            <input
              type="date"
              value={date}
              onChange={(e) => setDate(e.target.value)}
              className="pl-9 pr-3 py-2 text-xs font-medium bg-white border border-slate-200 rounded-xl focus:outline-none focus:border-orange-500"
            />
          </div>
          {date && (
            <button
              onClick={() => setDate('')}
              className="px-3 py-2 text-xs font-medium text-slate-500 hover:text-slate-800 bg-white border border-slate-200 rounded-xl"
            >
              All Dates
            </button>
          )}
        </div>
      </div>

      <div className="relative mb-4 shrink-0">
        <Search className="w-4 h-4 text-slate-400 absolute left-3.5 top-1/2 -translate-y-1/2" />
        <input
          type="text"
          value={search}
          onChange={(e) => setSearch(e.target.value)}
          placeholder="Search order #, waiter, or table..."
          className="w-full pl-10 pr-4 py-2 text-sm bg-white border border-slate-200 rounded-xl focus:outline-none focus:border-orange-500"
        />
      </div>

      <div className="flex-1 bg-white rounded-2xl border border-slate-200/90 overflow-auto">
        <table className="w-full text-left border-collapse min-w-[700px]">
          <thead className="sticky top-0 bg-slate-50/95 border-b border-slate-200/80 text-[11px] font-semibold uppercase tracking-wider text-slate-500">
            <tr>
              <th className="py-3 px-4">Order #</th>
              <th className="py-3 px-4">Time</th>
              <th className="py-3 px-4">Waiter</th>
              <th className="py-3 px-4">Items</th>
              <th className="py-3 px-4">Payment</th>
              <th className="py-3 px-4 text-right">Total</th>
              <th className="py-3 px-4 text-right">Receipt</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100 text-xs">
            {loading ? (
              <tr>
                <td colSpan={7} className="py-12 text-center text-slate-400">
                  Loading orders...
                </td>
              </tr>
            ) : filtered.length === 0 ? (
              <tr>
                <td colSpan={7} className="py-12 text-center text-slate-400">
                  No orders found for this date.
                </td>
              </tr>
            ) : (
              filtered.map((o) => (
                <tr key={o.id} className="hover:bg-slate-50/70 transition">
                  <td className="py-3 px-4 font-semibold text-slate-900 font-mono-receipt">
                    {o.order_number}
                  </td>
                  <td className="py-3 px-4 text-slate-500">
                    {new Date(o.created_at).toLocaleTimeString([], {
                      hour: '2-digit',
                      minute: '2-digit',
                    })}
                  </td>
                  <td className="py-3 px-4 font-medium text-slate-800">{o.waiter_name}</td>
                  <td className="py-3 px-4 text-slate-600">
                    {(o.items || []).map((i) => `${i.quantity}x ${i.item_name}`).join(', ')}
                  </td>
                  <td className="py-3 px-4">
                    <span className="px-2 py-0.5 rounded-md bg-slate-100 text-slate-700 font-medium">
                      {PAYMENT_METHOD_LABELS[o.payment_method] || o.payment_method}
                    </span>
                  </td>
                  <td className="py-3 px-4 text-right font-bold text-slate-900 font-mono-receipt">
                    {formatMoney(o.total, currency)}
                  </td>
                  <td className="py-3 px-4 text-right">
                    <button
                      onClick={() => setPreviewOrder(o)}
                      className="inline-flex items-center gap-1 px-2.5 py-1 rounded-lg text-slate-600 hover:text-orange-600 hover:bg-orange-50 transition"
                    >
                      <Printer className="w-3.5 h-3.5" />
                      Print
                    </button>
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      <ReceiptModal order={previewOrder} settings={settings} onClose={() => setPreviewOrder(null)} />
    </div>
  );
}
