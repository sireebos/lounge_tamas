import React, { useEffect, useMemo, useState, useCallback } from 'react';
import {
  Search,
  Plus,
  PackagePlus,
  Pencil,
  Trash2,
  Upload,
  X,
  Check,
} from 'lucide-react';
import { api, formatMoney, UNIT_OPTIONS } from '../api/client';
import { useAuth } from '../context/AuthContext';

const EMPTY_FORM = {
  name: '',
  category: 'Beers & Cider',
  sub_category: '',
  unit: 'Bottle',
  quantity: '0',
  cost_price: '0',
  min_level: '5',
  reorder_quantity: '20',
  description: '',
  image_path: '',
};

export default function InventoryPage({ onToast }) {
  const { settings } = useAuth();
  const currency = settings?.currency_symbol || '₦';

  const [items, setItems] = useState([]);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState('');
  const [catFilter, setCatFilter] = useState('All');
  const [statusFilter, setStatusFilter] = useState('all');

  // Add/Edit Modal
  const [modalOpen, setModalOpen] = useState(false);
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(EMPTY_FORM);
  const [saving, setSaving] = useState(false);
  const [uploading, setUploading] = useState(false);

  // Restock Modal
  const [restockOpen, setRestockOpen] = useState(false);
  const [restockItemId, setRestockItemId] = useState('');
  const [restockDelta, setRestockDelta] = useState('0');
  const [restockReason, setRestockReason] = useState('Restock intake');
  const [restocking, setRestocking] = useState(false);

  const loadItems = useCallback(async () => {
    try {
      const data = await api('/api/inventory');
      setItems(data);
    } catch (err) {
      onToast?.(err.message, 'error');
    } finally {
      setLoading(false);
    }
  }, [onToast]);

  useEffect(() => {
    loadItems();
  }, [loadItems]);

  const categories = useMemo(() => {
    const s = new Set(items.map((i) => i.category || 'General'));
    return ['All', ...Array.from(s).sort()];
  }, [items]);

  const filtered = useMemo(() => {
    const q = search.trim().toLowerCase();
    return items.filter((item) => {
      if (catFilter !== 'All' && (item.category || 'General') !== catFilter) return false;
      if (statusFilter === 'low' && !(item.quantity > 0 && item.quantity <= item.min_level)) return false;
      if (statusFilter === 'out' && item.quantity > 0) return false;
      if (statusFilter === 'ok' && item.quantity <= item.min_level) return false;
      if (q && !item.name.toLowerCase().includes(q) && !(item.sku || '').toLowerCase().includes(q)) return false;
      return true;
    });
  }, [items, search, catFilter, statusFilter]);

  const openAdd = () => {
    setEditingId(null);
    setForm(EMPTY_FORM);
    setModalOpen(true);
  };

  const openEdit = (item) => {
    setEditingId(item.id);
    setForm({
      name: item.name || '',
      category: item.category || 'Beers & Cider',
      sub_category: item.sub_category || '',
      unit: item.unit || 'Bottle',
      quantity: String(item.quantity ?? 0),
      cost_price: String(item.cost_price ?? 0),
      min_level: String(item.min_level ?? 5),
      reorder_quantity: String(item.reorder_quantity ?? 20),
      description: item.description || '',
      image_path: item.image_path || '',
    });
    setModalOpen(true);
  };

  const handleImageUpload = async (e) => {
    const file = e.target.files?.[0];
    if (!file) return;
    setUploading(true);
    try {
      const fd = new FormData();
      fd.append('image', file);
      const res = await api('/api/inventory/upload', { method: 'POST', body: fd });
      setForm((prev) => ({ ...prev, image_path: res.image_path }));
      onToast?.('Image uploaded', 'success');
    } catch (err) {
      onToast?.(err.message, 'error');
    } finally {
      setUploading(false);
    }
  };

  const handleSaveItem = async (e) => {
    e.preventDefault();
    if (!form.name.trim()) return onToast?.('Item name is required', 'error');
    setSaving(true);
    try {
      const payload = {
        ...form,
        quantity: Number(form.quantity) || 0,
        cost_price: Number(String(form.cost_price).replace(/[₦,\s]/g, '')) || 0,
        min_level: Number(form.min_level) || 0,
        reorder_quantity: Number(form.reorder_quantity) || 0,
      };
      if (editingId) {
        await api(`/api/inventory/${editingId}`, { method: 'PUT', body: payload });
        onToast?.('Item updated', 'success');
      } else {
        await api('/api/inventory', { method: 'POST', body: payload });
        onToast?.('Item added to inventory', 'success');
      }
      setModalOpen(false);
      loadItems();
    } catch (err) {
      onToast?.(err.message, 'error');
    } finally {
      setSaving(false);
    }
  };

  const openRestock = (item = null) => {
    if (items.length === 0) {
      onToast?.('Add inventory items first', 'error');
      return;
    }
    setRestockItemId(String(item ? item.id : items[0].id));
    setRestockDelta('0');
    setRestockReason('Restock intake');
    setRestockOpen(true);
  };

  const selectedRestockItem = useMemo(
    () => items.find((i) => String(i.id) === String(restockItemId)) || null,
    [items, restockItemId]
  );

  const handleConfirmRestock = async (e) => {
    e.preventDefault();
    const delta = Number(restockDelta);
    if (!selectedRestockItem || !Number.isFinite(delta) || delta === 0) {
      return onToast?.('Enter a non-zero quantity to add or deduct', 'error');
    }
    setRestocking(true);
    try {
      await api(`/api/inventory/${selectedRestockItem.id}/restock`, {
        method: 'POST',
        body: { delta, reason: restockReason },
      });
      onToast?.(`Stock updated for ${selectedRestockItem.name}`, 'success');
      setRestockOpen(false);
      loadItems();
    } catch (err) {
      onToast?.(err.message, 'error');
    } finally {
      setRestocking(false);
    }
  };

  const handleDelete = async (item) => {
    if (!window.confirm(`Delete "${item.name}" from inventory?`)) return;
    try {
      await api(`/api/inventory/${item.id}`, { method: 'DELETE' });
      onToast?.('Item deleted', 'success');
      loadItems();
    } catch (err) {
      onToast?.(err.message, 'error');
    }
  };

  return (
    <div className="h-full flex flex-col overflow-hidden p-5 max-w-7xl mx-auto w-full">
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-3 mb-5 shrink-0">
        <div>
          <h2 className="text-lg font-bold text-slate-900">Inventory</h2>
          <p className="text-xs text-slate-500">{items.length} products in catalog</p>
        </div>
        <div className="flex items-center gap-2">
          <button
            onClick={() => openRestock(null)}
            className="inline-flex items-center gap-2 px-3.5 py-2 rounded-xl text-xs font-semibold text-emerald-700 bg-emerald-50 hover:bg-emerald-100 border border-emerald-200/80 transition"
          >
            <PackagePlus className="w-4 h-4" />
            Restock
          </button>
          <button
            onClick={openAdd}
            className="inline-flex items-center gap-2 px-4 py-2 rounded-xl text-xs font-semibold text-white bg-orange-600 hover:bg-orange-700 transition shadow-xs"
          >
            <Plus className="w-4 h-4" />
            Add Item
          </button>
        </div>
      </div>

      {/* Filters */}
      <div className="flex flex-wrap items-center gap-2.5 mb-4 shrink-0">
        <div className="relative flex-1 min-w-[200px]">
          <Search className="w-4 h-4 text-slate-400 absolute left-3.5 top-1/2 -translate-y-1/2" />
          <input
            type="text"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder="Search by name or SKU..."
            className="w-full pl-10 pr-3.5 py-2 text-sm bg-white border border-slate-200 rounded-xl focus:outline-none focus:border-orange-500"
          />
        </div>
        <select
          value={catFilter}
          onChange={(e) => setCatFilter(e.target.value)}
          className="px-3 py-2 text-xs font-medium bg-white border border-slate-200 rounded-xl text-slate-700 focus:outline-none focus:border-orange-500"
        >
          {categories.map((c) => (
            <option key={c} value={c}>
              {c === 'All' ? 'All Categories' : c}
            </option>
          ))}
        </select>
        <select
          value={statusFilter}
          onChange={(e) => setStatusFilter(e.target.value)}
          className="px-3 py-2 text-xs font-medium bg-white border border-slate-200 rounded-xl text-slate-700 focus:outline-none focus:border-orange-500"
        >
          <option value="all">All Stock</option>
          <option value="ok">In Stock</option>
          <option value="low">Low Stock</option>
          <option value="out">Out of Stock</option>
        </select>
      </div>

      {/* Table */}
      <div className="flex-1 bg-white rounded-2xl border border-slate-200/90 overflow-auto">
        <table className="w-full text-left border-collapse min-w-[700px]">
          <thead className="sticky top-0 bg-slate-50/95 backdrop-blur-xs border-b border-slate-200/80 text-[11px] font-semibold uppercase tracking-wider text-slate-500">
            <tr>
              <th className="py-3 px-4">Product</th>
              <th className="py-3 px-4">Category</th>
              <th className="py-3 px-4">Price</th>
              <th className="py-3 px-4">Stock</th>
              <th className="py-3 px-4">Status</th>
              <th className="py-3 px-4 text-right">Actions</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100 text-sm">
            {loading ? (
              <tr>
                <td colSpan={6} className="py-12 text-center text-slate-400 text-xs">
                  Loading inventory...
                </td>
              </tr>
            ) : filtered.length === 0 ? (
              <tr>
                <td colSpan={6} className="py-12 text-center text-slate-400 text-xs">
                  No items match your filter.
                </td>
              </tr>
            ) : (
              filtered.map((item) => {
                const out = item.quantity <= 0;
                const low = !out && item.quantity <= item.min_level;
                return (
                  <tr key={item.id} className="hover:bg-slate-50/70 transition">
                    <td className="py-2.5 px-4">
                      <div className="flex items-center gap-3">
                        <div className="w-9 h-9 rounded-lg bg-slate-100 border border-slate-200/70 overflow-hidden flex items-center justify-center shrink-0">
                          {item.image_path ? (
                            <img
                              src={item.image_path}
                              alt={item.name}
                              className="w-full h-full object-cover"
                            />
                          ) : (
                            <span className="text-base">{item.image_emoji || '🍹'}</span>
                          )}
                        </div>
                        <div>
                          <div className="font-semibold text-slate-900 text-xs">{item.name}</div>
                          <div className="text-[11px] text-slate-400">{item.sku || `#${item.id}`}</div>
                        </div>
                      </div>
                    </td>
                    <td className="py-2.5 px-4 text-xs text-slate-600">{item.category}</td>
                    <td className="py-2.5 px-4 text-xs font-semibold text-slate-800 font-mono-receipt">
                      {formatMoney(item.cost_price, currency)}
                    </td>
                    <td className="py-2.5 px-4 text-xs font-semibold text-slate-900">
                      {item.quantity}{' '}
                      <span className="font-normal text-slate-400">{item.unit}</span>
                    </td>
                    <td className="py-2.5 px-4">
                      <span
                        className={`inline-flex px-2 py-0.5 rounded-full text-[10.5px] font-semibold ${
                          out
                            ? 'bg-red-50 text-red-600'
                            : low
                            ? 'bg-amber-50 text-amber-700'
                            : 'bg-emerald-50 text-emerald-700'
                        }`}
                      >
                        {out ? 'Out of stock' : low ? 'Low stock' : 'In stock'}
                      </span>
                    </td>
                    <td className="py-2.5 px-4 text-right">
                      <div className="inline-flex items-center gap-1">
                        <button
                          onClick={() => openRestock(item)}
                          title="Restock"
                          className="p-1.5 rounded-lg text-emerald-600 hover:bg-emerald-50 transition"
                        >
                          <PackagePlus className="w-4 h-4" />
                        </button>
                        <button
                          onClick={() => openEdit(item)}
                          title="Edit"
                          className="p-1.5 rounded-lg text-slate-500 hover:text-orange-600 hover:bg-orange-50 transition"
                        >
                          <Pencil className="w-4 h-4" />
                        </button>
                        <button
                          onClick={() => handleDelete(item)}
                          title="Delete"
                          className="p-1.5 rounded-lg text-slate-400 hover:text-red-600 hover:bg-red-50 transition"
                        >
                          <Trash2 className="w-4 h-4" />
                        </button>
                      </div>
                    </td>
                  </tr>
                );
              })
            )}
          </tbody>
        </table>
      </div>

      {/* Add / Edit Modal */}
      {modalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 backdrop-blur-xs p-4">
          <form
            onSubmit={handleSaveItem}
            className="w-full max-w-lg rounded-2xl bg-white border border-slate-200 shadow-2xl flex flex-col max-h-[90vh] overflow-hidden"
          >
            <div className="flex items-center justify-between px-6 py-4 border-b border-slate-100">
              <h3 className="text-base font-semibold text-slate-900">
                {editingId ? 'Edit Inventory Item' : 'Add New Item'}
              </h3>
              <button
                type="button"
                onClick={() => setModalOpen(false)}
                className="p-1.5 rounded-lg text-slate-400 hover:bg-slate-100"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            <div className="p-6 space-y-4 overflow-y-auto">
              <div>
                <label className="block text-xs font-medium text-slate-600 mb-1">Item Name *</label>
                <input
                  type="text"
                  required
                  value={form.name}
                  onChange={(e) => setForm({ ...form, name: e.target.value })}
                  placeholder="e.g. Heineken, Hennessy VS..."
                  className="w-full px-3.5 py-2 text-sm bg-slate-50 border border-slate-200 rounded-xl focus:outline-none focus:bg-white focus:border-orange-500"
                />
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-medium text-slate-600 mb-1">Category</label>
                  <input
                    type="text"
                    list="inv-categories"
                    value={form.category}
                    onChange={(e) => setForm({ ...form, category: e.target.value })}
                    className="w-full px-3.5 py-2 text-sm bg-slate-50 border border-slate-200 rounded-xl focus:outline-none focus:bg-white focus:border-orange-500"
                  />
                  <datalist id="inv-categories">
                    {categories.filter((c) => c !== 'All').map((c) => (
                      <option key={c} value={c} />
                    ))}
                  </datalist>
                </div>

                <div>
                  <label className="block text-xs font-medium text-slate-600 mb-1">Unit</label>
                  <select
                    value={form.unit}
                    onChange={(e) => setForm({ ...form, unit: e.target.value })}
                    className="w-full px-3.5 py-2 text-sm bg-slate-50 border border-slate-200 rounded-xl focus:outline-none focus:bg-white focus:border-orange-500"
                  >
                    {UNIT_OPTIONS.map((u) => (
                      <option key={u} value={u}>
                        {u}
                      </option>
                    ))}
                  </select>
                </div>
              </div>

              <div className="grid grid-cols-3 gap-3">
                <div>
                  <label className="block text-xs font-medium text-slate-600 mb-1">
                    Price ({currency})
                  </label>
                  <input
                    type="number"
                    min="0"
                    value={form.cost_price}
                    onChange={(e) => setForm({ ...form, cost_price: e.target.value })}
                    className="w-full px-3 py-2 text-sm bg-slate-50 border border-slate-200 rounded-xl focus:outline-none focus:bg-white focus:border-orange-500"
                  />
                </div>
                <div>
                  <label className="block text-xs font-medium text-slate-600 mb-1">Quantity</label>
                  <input
                    type="number"
                    min="0"
                    value={form.quantity}
                    onChange={(e) => setForm({ ...form, quantity: e.target.value })}
                    className="w-full px-3 py-2 text-sm bg-slate-50 border border-slate-200 rounded-xl focus:outline-none focus:bg-white focus:border-orange-500"
                  />
                </div>
                <div>
                  <label className="block text-xs font-medium text-slate-600 mb-1">Min Level</label>
                  <input
                    type="number"
                    min="0"
                    value={form.min_level}
                    onChange={(e) => setForm({ ...form, min_level: e.target.value })}
                    className="w-full px-3 py-2 text-sm bg-slate-50 border border-slate-200 rounded-xl focus:outline-none focus:bg-white focus:border-orange-500"
                  />
                </div>
              </div>

              {/* Image Upload */}
              <div>
                <label className="block text-xs font-medium text-slate-600 mb-1.5">
                  Product Image
                </label>
                <div className="flex items-center gap-3">
                  <div className="w-12 h-12 rounded-xl bg-slate-100 border border-slate-200 overflow-hidden flex items-center justify-center shrink-0">
                    {form.image_path ? (
                      <img src={form.image_path} alt="Preview" className="w-full h-full object-cover" />
                    ) : (
                      <span className="text-lg">🍹</span>
                    )}
                  </div>
                  <label className="inline-flex items-center gap-2 px-3.5 py-2 rounded-xl text-xs font-semibold border border-slate-200 text-slate-700 hover:bg-slate-50 cursor-pointer transition">
                    <Upload className="w-3.5 h-3.5" />
                    {uploading ? 'Uploading...' : 'Upload Image'}
                    <input
                      type="file"
                      accept="image/*"
                      onChange={handleImageUpload}
                      className="hidden"
                    />
                  </label>
                  {form.image_path && (
                    <button
                      type="button"
                      onClick={() => setForm({ ...form, image_path: '' })}
                      className="text-xs text-slate-400 hover:text-red-500"
                    >
                      Clear
                    </button>
                  )}
                </div>
              </div>
            </div>

            <div className="flex items-center justify-end gap-2 px-6 py-4 bg-slate-50 border-t border-slate-100">
              <button
                type="button"
                onClick={() => setModalOpen(false)}
                className="px-4 py-2 rounded-xl text-xs font-semibold text-slate-600 hover:bg-slate-200/70"
              >
                Cancel
              </button>
              <button
                type="submit"
                disabled={saving}
                className="inline-flex items-center gap-1.5 px-5 py-2 rounded-xl text-xs font-semibold text-white bg-orange-600 hover:bg-orange-700 disabled:opacity-60"
              >
                <Check className="w-4 h-4" />
                {saving ? 'Saving...' : editingId ? 'Save Changes' : 'Add Item'}
              </button>
            </div>
          </form>
        </div>
      )}

      {/* Restock Modal with Item Selector */}
      {restockOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/45 backdrop-blur-xs p-4">
          <form
            onSubmit={handleConfirmRestock}
            className="w-full max-w-md rounded-2xl bg-white border border-slate-200 shadow-2xl flex flex-col max-h-[90vh] overflow-hidden"
          >
            <div className="flex items-center justify-between px-6 py-4 border-b border-slate-100">
              <div>
                <h3 className="text-base font-semibold text-slate-900">Restock & Adjust Stock</h3>
                <p className="text-xs text-slate-500 mt-0.5">Select any item and enter intake quantity</p>
              </div>
              <button
                type="button"
                onClick={() => setRestockOpen(false)}
                className="p-1.5 rounded-lg text-slate-400 hover:bg-slate-100"
              >
                <X className="w-4 h-4" />
              </button>
            </div>

            <div className="p-6 space-y-4 overflow-y-auto">
              <div>
                <label className="block text-[11px] font-semibold uppercase tracking-wider text-slate-500 mb-1.5">
                  Item to Restock
                </label>
                <select
                  value={restockItemId}
                  onChange={(e) => setRestockItemId(e.target.value)}
                  className="w-full px-3.5 py-2.5 text-sm font-medium bg-slate-50 border border-slate-200 rounded-xl focus:outline-none focus:bg-white focus:border-emerald-500"
                >
                  {items.map((it) => (
                    <option key={it.id} value={it.id}>
                      {it.name} ({it.unit}) — Stock: {it.quantity}
                    </option>
                  ))}
                </select>
              </div>

              {selectedRestockItem && (
                <div className="grid grid-cols-2 gap-3">
                  <div className="rounded-xl bg-slate-50 border border-slate-200 p-3 text-center">
                    <div className="text-[11px] text-slate-500">Current Stock</div>
                    <div className="text-2xl font-bold text-slate-900 mt-0.5 font-mono-receipt">
                      {selectedRestockItem.quantity}
                    </div>
                  </div>
                  <div className="rounded-xl bg-emerald-50/70 border border-emerald-200 p-3 text-center">
                    <div className="text-[11px] text-emerald-700 font-medium">Qty to Add (+/-)</div>
                    <input
                      type="number"
                      value={restockDelta}
                      onChange={(e) => setRestockDelta(e.target.value)}
                      className="w-full mt-0.5 text-center text-xl font-bold text-emerald-700 bg-white border border-emerald-300 rounded-lg py-0.5 focus:outline-none focus:border-emerald-600"
                    />
                  </div>
                </div>
              )}

              <div>
                <div className="text-[10px] font-semibold uppercase tracking-wider text-slate-400 mb-2">
                  Quick Presets
                </div>
                <div className="flex flex-wrap gap-1.5">
                  {[5, 10, 20, 50, 100].map((n) => (
                    <button
                      key={n}
                      type="button"
                      onClick={() => setRestockDelta(String((Number(restockDelta) || 0) + n))}
                      className="px-3 py-1.5 rounded-lg text-xs font-semibold bg-slate-100 hover:bg-emerald-100 hover:text-emerald-700 text-slate-700 transition"
                    >
                      +{n}
                    </button>
                  ))}
                </div>
              </div>

              <div>
                <label className="block text-xs font-medium text-slate-600 mb-1">Reason</label>
                <input
                  type="text"
                  value={restockReason}
                  onChange={(e) => setRestockReason(e.target.value)}
                  className="w-full px-3.5 py-2 text-sm bg-slate-50 border border-slate-200 rounded-xl focus:outline-none focus:bg-white focus:border-emerald-500"
                />
              </div>
            </div>

            <div className="flex items-center justify-end gap-2 px-6 py-4 bg-slate-50 border-t border-slate-100">
              <button
                type="button"
                onClick={() => setRestockOpen(false)}
                className="px-4 py-2 rounded-xl text-xs font-semibold text-slate-600 hover:bg-slate-200/70"
              >
                Cancel
              </button>
              <button
                type="submit"
                disabled={restocking}
                className="inline-flex items-center gap-1.5 px-5 py-2 rounded-xl text-xs font-semibold text-white bg-emerald-600 hover:bg-emerald-700 disabled:opacity-60"
              >
                <Check className="w-4 h-4" />
                {restocking ? 'Updating...' : 'Update Stock'}
              </button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}
