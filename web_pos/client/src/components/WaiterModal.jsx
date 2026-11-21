import React from 'react';
import { UserCheck, X } from 'lucide-react';

export default function WaiterModal({ open, waiters, onSelect, onClose, allowDismiss = true }) {
  if (!open) return null;

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/40 backdrop-blur-xs p-4">
      <div className="w-full max-w-md rounded-2xl bg-white shadow-xl border border-slate-200 overflow-hidden">
        <div className="flex items-center justify-between px-6 py-4 border-b border-slate-100">
          <div>
            <h3 className="text-base font-semibold text-slate-900">Select Waiter</h3>
            <p className="text-xs text-slate-500 mt-0.5">
              Choose the waiter serving this order tab
            </p>
          </div>
          {allowDismiss && (
            <button
              onClick={onClose}
              className="p-1.5 rounded-lg text-slate-400 hover:text-slate-600 hover:bg-slate-100 transition"
            >
              <X className="w-4 h-4" />
            </button>
          )}
        </div>

        <div className="p-5 max-h-[60vh] overflow-y-auto">
          {waiters.length === 0 ? (
            <p className="text-sm text-slate-500 text-center py-6">
              No active waiters found. Add waiters in Settings.
            </p>
          ) : (
            <div className="grid grid-cols-2 gap-2.5">
              {waiters.map((w) => (
                <button
                  key={w.id}
                  onClick={() => onSelect(w)}
                  className="group flex items-center gap-3 p-3.5 rounded-xl border border-slate-200 bg-white hover:border-orange-500 hover:bg-orange-50/40 transition text-left"
                >
                  <div className="w-9 h-9 rounded-full bg-slate-100 group-hover:bg-orange-100 flex items-center justify-center text-slate-600 group-hover:text-orange-600 shrink-0 transition">
                    <UserCheck className="w-4 h-4" />
                  </div>
                  <div className="min-w-0">
                    <div className="text-sm font-semibold text-slate-900 truncate">{w.name}</div>
                    <div className="text-[11px] text-slate-400">{w.code}</div>
                  </div>
                </button>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
