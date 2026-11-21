import React from 'react';
import { Printer, CheckCircle2, X } from 'lucide-react';
import { formatMoney, PAYMENT_METHOD_LABELS } from '../api/client';

export default function ReceiptModal({ order, settings, onClose }) {
  if (!order) return null;
  const currency = settings?.currency_symbol || '₦';

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 backdrop-blur-xs p-4">
      <div className="w-full max-w-sm rounded-2xl bg-white border border-slate-200 shadow-2xl flex flex-col max-h-[90vh] overflow-hidden">
        {/* Top bar */}
        <div className="flex items-center justify-between px-5 py-3.5 border-b border-slate-100">
          <div className="flex items-center gap-2 text-emerald-600">
            <CheckCircle2 className="w-4 h-4" />
            <span className="text-sm font-semibold">Order Completed</span>
          </div>
          <button
            onClick={onClose}
            className="p-1.5 rounded-lg text-slate-400 hover:text-slate-600 hover:bg-slate-100"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Printable 80mm Thermal Receipt */}
        <div className="p-5 overflow-y-auto bg-slate-50/70">
          <div
            id="thermal-receipt-printable"
            className="mx-auto bg-white border border-slate-200 rounded-xl p-5 text-slate-900 font-mono-receipt text-[11px] leading-relaxed shadow-xs"
          >
            <div className="text-center border-b border-dashed border-slate-300 pb-3 mb-3">
              <div className="text-sm font-bold uppercase tracking-wide">
                {settings?.business_name || 'Tamas Lounge'}
              </div>
              <div className="text-[10px] text-slate-600 mt-0.5">
                {settings?.address || '153 Benin Auchi Road, Eyaen Quarters'}
              </div>
              {settings?.phone && (
                <div className="text-[10px] text-slate-600">Tel: {settings.phone}</div>
              )}
            </div>

            <div className="space-y-0.5 text-[10.5px] border-b border-dashed border-slate-300 pb-2.5 mb-2.5">
              <div className="flex justify-between">
                <span className="text-slate-500">Order #:</span>
                <span className="font-semibold">{order.order_number}</span>
              </div>
              <div className="flex justify-between">
                <span className="text-slate-500">Date:</span>
                <span>{new Date(order.created_at).toLocaleString()}</span>
              </div>
              <div className="flex justify-between">
                <span className="text-slate-500">Waiter:</span>
                <span className="font-semibold">{order.waiter_name}</span>
              </div>
              <div className="flex justify-between">
                <span className="text-slate-500">Table:</span>
                <span>{order.table_number || 'Walk-in'}</span>
              </div>
              <div className="flex justify-between">
                <span className="text-slate-500">Cashier:</span>
                <span>{order.operator_name}</span>
              </div>
              <div className="flex justify-between">
                <span className="text-slate-500">Payment:</span>
                <span className="uppercase">
                  {PAYMENT_METHOD_LABELS[order.payment_method] || order.payment_method}
                </span>
              </div>
            </div>

            <div className="border-b border-dashed border-slate-300 pb-2.5 mb-2.5">
              <div className="flex justify-between font-semibold text-[10px] text-slate-500 uppercase mb-1.5">
                <span>Item</span>
                <span>Amount</span>
              </div>
              {(order.items || []).map((item, i) => (
                <div key={item.id || i} className="flex justify-between gap-2 py-0.5">
                  <span className="truncate">
                    {item.quantity}x {item.item_name}
                  </span>
                  <span className="shrink-0">{formatMoney(item.total, currency)}</span>
                </div>
              ))}
            </div>

            <div className="space-y-1">
              <div className="flex justify-between text-slate-600">
                <span>Subtotal</span>
                <span>{formatMoney(order.subtotal, currency)}</span>
              </div>
              {Number(order.discount) > 0 && (
                <div className="flex justify-between text-slate-600">
                  <span>Discount</span>
                  <span>-{formatMoney(order.discount, currency)}</span>
                </div>
              )}
              <div className="flex justify-between text-sm font-bold pt-1.5 border-t border-slate-200">
                <span>TOTAL</span>
                <span>{formatMoney(order.total, currency)}</span>
              </div>
            </div>

            <div className="text-center text-[10px] text-slate-500 border-t border-dashed border-slate-300 pt-3 mt-3">
              <div>{settings?.receipt_footer || 'Thank you for your patronage!'}</div>
            </div>
          </div>
        </div>

        {/* Actions */}
        <div className="flex items-center gap-2.5 px-5 py-3.5 bg-white border-t border-slate-100">
          <button
            type="button"
            onClick={() => window.print()}
            className="flex-1 inline-flex items-center justify-center gap-2 px-4 py-2.5 rounded-xl text-xs font-semibold border border-slate-200 text-slate-700 hover:bg-slate-50 transition"
          >
            <Printer className="w-4 h-4" />
            Print Receipt
          </button>
          <button
            type="button"
            onClick={onClose}
            className="flex-1 px-4 py-2.5 rounded-xl text-xs font-semibold text-white bg-slate-900 hover:bg-slate-800 transition"
          >
            Close Tab
          </button>
        </div>
      </div>
    </div>
  );
}
