import React, { useState, useEffect } from 'react';
import { Banknote, Building2, CreditCard, Layers, X, Check } from 'lucide-react';
import { formatMoney } from '../api/client';

const METHODS = [
  { id: 'cash', label: 'Cash', icon: Banknote },
  { id: 'transfer', label: 'Bank Transfer', icon: Building2 },
  { id: 'pos', label: 'POS Card', icon: CreditCard },
  { id: 'cash_transfer', label: 'Cash + Transfer', icon: Layers },
  { id: 'cash_pos', label: 'Cash + POS', icon: Layers },
];

export default function PaymentModal({
  open,
  subtotal,
  waiterName,
  tableNumber,
  enabledMethods = 'cash,transfer,pos,cash_transfer,cash_pos',
  currency = '₦',
  submitting = false,
  onConfirm,
  onClose,
}) {
  const allowed = enabledMethods
    .split(',')
    .map((s) => s.trim().toLowerCase())
    .filter(Boolean);
  const visibleMethods = METHODS.filter((m) => allowed.length === 0 || allowed.includes(m.id));

  const [method, setMethod] = useState(visibleMethods[0]?.id || 'cash');
  const [discount, setDiscount] = useState('');
  const [cashPart, setCashPart] = useState('');
  const [notes, setNotes] = useState('');

  useEffect(() => {
    if (open) {
      setMethod(visibleMethods[0]?.id || 'cash');
      setDiscount('');
      setCashPart('');
      setNotes('');
    }
  }, [open]);

  if (!open) return null;

  const discVal = Math.max(0, Math.min(subtotal, Number(discount) || 0));
  const total = Math.max(0, subtotal - discVal);
  const isSplit = method === 'cash_transfer' || method === 'cash_pos';
  const cashAmount = isSplit ? Math.min(total, Math.max(0, Number(cashPart) || 0)) : method === 'cash' ? total : 0;
  const secondaryAmount = isSplit ? Math.max(0, total - cashAmount) : 0;

  const handleConfirm = () => {
    onConfirm({
      payment_method: method,
      discount: discVal,
      notes: notes.trim(),
      payment_details: isSplit
        ? {
            cash: cashAmount,
            [method === 'cash_transfer' ? 'transfer' : 'pos']: secondaryAmount,
          }
        : { [method]: total },
    });
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 backdrop-blur-xs p-4">
      <div className="w-full max-w-md rounded-2xl bg-white border border-slate-200 shadow-2xl flex flex-col max-h-[90vh] overflow-hidden">
        {/* Header */}
        <div className="flex items-center justify-between px-6 py-4 border-b border-slate-100">
          <div>
            <h3 className="text-base font-semibold text-slate-900">Settle Payment</h3>
            <p className="text-xs text-slate-500 mt-0.5">
              Waiter: <span className="font-medium text-slate-700">{waiterName}</span> · {tableNumber || 'Walk-in'}
            </p>
          </div>
          <button
            onClick={onClose}
            className="p-1.5 rounded-lg text-slate-400 hover:text-slate-600 hover:bg-slate-100"
          >
            <X className="w-4 h-4" />
          </button>
        </div>

        {/* Scrollable Body */}
        <div className="p-6 space-y-5 overflow-y-auto">
          {/* Amount Due Card */}
          <div className="rounded-xl bg-slate-50 border border-slate-200/80 p-4 text-center">
            <div className="text-[11px] font-semibold uppercase tracking-wider text-slate-400">
              Total Amount Due
            </div>
            <div className="text-3xl font-bold text-slate-900 mt-1 font-mono-receipt">
              {formatMoney(total, currency)}
            </div>
            {discVal > 0 && (
              <div className="text-xs text-emerald-600 mt-1">
                Discount applied: -{formatMoney(discVal, currency)}
              </div>
            )}
          </div>

          {/* Payment Methods */}
          <div>
            <label className="block text-xs font-semibold text-slate-600 mb-2">
              Payment Method
            </label>
            <div className="grid grid-cols-2 gap-2">
              {visibleMethods.map((m) => {
                const Icon = m.icon;
                const active = method === m.id;
                return (
                  <button
                    key={m.id}
                    type="button"
                    onClick={() => setMethod(m.id)}
                    className={`flex items-center gap-2.5 px-3.5 py-2.5 rounded-xl border text-left text-xs font-medium transition ${
                      active
                        ? 'border-orange-500 bg-orange-50 text-orange-700 ring-1 ring-orange-500/30'
                        : 'border-slate-200 bg-white text-slate-700 hover:border-slate-300 hover:bg-slate-50'
                    }`}
                  >
                    <Icon className={`w-4 h-4 shrink-0 ${active ? 'text-orange-600' : 'text-slate-400'}`} />
                    <span className="truncate">{m.label}</span>
                  </button>
                );
              })}
            </div>
          </div>

          {/* Split Breakdown */}
          {isSplit && (
            <div className="grid grid-cols-2 gap-3 p-3.5 rounded-xl bg-orange-50/50 border border-orange-200/60">
              <div>
                <label className="block text-[11px] font-medium text-slate-600 mb-1">
                  Cash Part ({currency})
                </label>
                <input
                  type="number"
                  min="0"
                  max={total}
                  value={cashPart}
                  onChange={(e) => setCashPart(e.target.value)}
                  placeholder="0"
                  className="w-full px-3 py-2 text-sm bg-white border border-slate-200 rounded-lg focus:outline-none focus:border-orange-500"
                />
              </div>
              <div>
                <label className="block text-[11px] font-medium text-slate-600 mb-1">
                  {method === 'cash_transfer' ? 'Transfer' : 'POS'} Balance
                </label>
                <div className="px-3 py-2 text-sm font-semibold text-slate-800 bg-white/70 border border-slate-200 rounded-lg font-mono-receipt">
                  {formatMoney(secondaryAmount, currency)}
                </div>
              </div>
            </div>
          )}

          {/* Optional Discount & Notes */}
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">
                Discount ({currency})
              </label>
              <input
                type="number"
                min="0"
                value={discount}
                onChange={(e) => setDiscount(e.target.value)}
                placeholder="0"
                className="w-full px-3 py-2 text-sm bg-slate-50 border border-slate-200 rounded-lg focus:outline-none focus:bg-white focus:border-orange-500"
              />
            </div>
            <div>
              <label className="block text-xs font-medium text-slate-600 mb-1">Note (optional)</label>
              <input
                type="text"
                value={notes}
                onChange={(e) => setNotes(e.target.value)}
                placeholder="Ref / VIP..."
                className="w-full px-3 py-2 text-sm bg-slate-50 border border-slate-200 rounded-lg focus:outline-none focus:bg-white focus:border-orange-500"
              />
            </div>
          </div>
        </div>

        {/* Pinned Footer */}
        <div className="flex items-center justify-end gap-2.5 px-6 py-4 bg-slate-50 border-t border-slate-100">
          <button
            type="button"
            onClick={onClose}
            disabled={submitting}
            className="px-4 py-2.5 rounded-xl text-xs font-semibold text-slate-600 hover:bg-slate-200/70 transition"
          >
            Cancel
          </button>
          <button
            type="button"
            onClick={handleConfirm}
            disabled={submitting}
            className="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl text-xs font-semibold text-white bg-orange-600 hover:bg-orange-700 disabled:opacity-60 transition shadow-sm"
          >
            <Check className="w-4 h-4" />
            {submitting ? 'Processing...' : `Confirm ${formatMoney(total, currency)}`}
          </button>
        </div>
      </div>
    </div>
  );
}
