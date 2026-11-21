import React, { useEffect, useMemo, useState, useCallback } from 'react';
import {
  Search,
  Plus,
  Minus,
  Trash2,
  UserPlus,
  X,
  ShoppingBag,
  ArrowRight,
  RefreshCw,
} from 'lucide-react';
import { api, formatMoney } from '../api/client';
import { useAuth } from '../context/AuthContext';
import WaiterModal from '../components/WaiterModal';
import PaymentModal from '../components/PaymentModal';
import ReceiptModal from '../components/ReceiptModal';

let nextTabUid = 1;

export default function PosPage({ onDirtyChange, onToast }) {
  const { settings } = useAuth();
  const currency = settings?.currency_symbol || '₦';

  const [products, setProducts] = useState([]);
  const [waiters, setWaiters] = useState([]);
  const [loading, setLoading] = useState(true);

  const [search, setSearch] = useState('');
  const [selectedCategory, setSelectedCategory] = useState('All');

  // Multi-tab waiter-isolated order state
  const [tabs, setTabs] = useState([]);
  const [activeTabId, setActiveTabId] = useState(null);
  const [waiterModalOpen, setWaiterModalOpen] = useState(false);

  // Payment & receipt modals
  const [paymentOpen, setPaymentOpen] = useState(false);
  const [submittingOrder, setSubmittingOrder] = useState(false);
  const [settledReceipt, setSettledReceipt] = useState(null);
  const [settledTabId, setSettledTabId] = useState(null);

  const loadData = useCallback(async () => {
    try {
      const [inv, wtrs] = await Promise.all([
        api('/api/inventory'),
        api('/api/waiters?active=true'),
      ]);
      setProducts(inv);
      setWaiters(wtrs);
    } catch (err) {
      onToast?.(err.message, 'error');
    } finally {
      setLoading(false);
    }
  }, [onToast]);

  useEffect(() => {
    loadData();
  }, [loadData]);

  // Prompt waiter picker on initial POS open if no tabs exist yet
  useEffect(() => {
    if (!loading && tabs.length === 0 && !settledReceipt) {
      setWaiterModalOpen(true);
    }
  }, [loading, tabs.length, settledReceipt]);

  // Report unsaved carts to navigation guard
  useEffect(() => {
    const dirty = tabs.some((t) => t.items.length > 0);
    onDirtyChange?.(dirty);
    return () => onDirtyChange?.(false);
  }, [tabs, onDirtyChange]);

  const activeTab = useMemo(
    () => tabs.find((t) => t.id === activeTabId) || null,
    [tabs, activeTabId]
  );

  const categories = useMemo(() => {
    const set = new Set(products.map((p) => p.category || 'General'));
    return ['All', ...Array.from(set).sort()];
  }, [products]);

  const filteredProducts = useMemo(() => {
    const q = search.trim().toLowerCase();
    return products.filter((p) => {
      if (selectedCategory !== 'All' && (p.category || 'General') !== selectedCategory) return false;
      if (q && !p.name.toLowerCase().includes(q) && !(p.sku || '').toLowerCase().includes(q)) {
        return false;
      }
      return true;
    });
  }, [products, search, selectedCategory]);

  // Create a brand new isolated tab for selected waiter (never overwrites existing tabs)
  const handleSelectWaiter = (waiter) => {
    const existingForWaiter = tabs.filter((t) => t.waiterId === waiter.id).length;
    const label = existingForWaiter === 0 ? waiter.name : `${waiter.name} #${existingForWaiter + 1}`;
    const newTab = {
      id: `tab_${nextTabUid++}`,
      label,
      waiterId: waiter.id,
      waiterName: waiter.name,
      tableNumber: 'Walk-in',
      items: [],
    };
    setTabs((prev) => [...prev, newTab]);
    setActiveTabId(newTab.id);
    setWaiterModalOpen(false);
  };

  const handleCloseTab = (tabId, e) => {
    e?.stopPropagation();
    const target = tabs.find((t) => t.id === tabId);
    if (target && target.items.length > 0) {
      if (!window.confirm(`Close "${target.label}" and discard ${target.items.length} item(s)?`)) {
        return;
      }
    }
    setTabs((prev) => {
      const next = prev.filter((t) => t.id !== tabId);
      if (activeTabId === tabId) {
        setActiveTabId(next[next.length - 1]?.id || null);
      }
      return next;
    });
  };

  const addToCart = (product) => {
    if (!activeTab) {
      setWaiterModalOpen(true);
      return;
    }
    if (product.quantity <= 0) {
      onToast?.(`${product.name} is out of stock`, 'error');
      return;
    }

    setTabs((prev) =>
      prev.map((tab) => {
        if (tab.id !== activeTab.id) return tab;
        const existing = tab.items.find((i) => i.id === product.id);
        if (existing) {
          if (existing.quantity + 1 > product.quantity) {
            onToast?.(`Only ${product.quantity} ${product.unit}(s) available`, 'error');
            return tab;
          }
          return {
            ...tab,
            items: tab.items.map((i) =>
              i.id === product.id ? { ...i, quantity: i.quantity + 1 } : i
            ),
          };
        }
        return {
          ...tab,
          items: [
            ...tab.items,
            {
              id: product.id,
              name: product.name,
              unit: product.unit,
              price: Number(product.cost_price),
              quantity: 1,
              maxStock: product.quantity,
              image_path: product.image_path,
            },
          ],
        };
      })
    );
  };

  const updateCartQty = (productId, delta) => {
    if (!activeTab) return;
    setTabs((prev) =>
      prev.map((tab) => {
        if (tab.id !== activeTab.id) return tab;
        const prod = products.find((p) => p.id === productId);
        const max = prod ? prod.quantity : 9999;
        return {
          ...tab,
          items: tab.items
            .map((item) => {
              if (item.id !== productId) return item;
              const nextQty = item.quantity + delta;
              if (nextQty > max) {
                onToast?.(`Only ${max} available in stock`, 'error');
                return item;
              }
              return { ...item, quantity: nextQty };
            })
            .filter((i) => i.quantity > 0),
        };
      })
    );
  };

  const updateTableNumber = (val) => {
    if (!activeTab) return;
    setTabs((prev) =>
      prev.map((t) => (t.id === activeTab.id ? { ...t, tableNumber: val } : t))
    );
  };

  const cartSubtotal = useMemo(() => {
    if (!activeTab) return 0;
    return activeTab.items.reduce((sum, i) => sum + i.price * i.quantity, 0);
  }, [activeTab]);

  const handleConfirmPayment = async ({ payment_method, discount, notes, payment_details }) => {
    if (!activeTab || activeTab.items.length === 0) return;
    setSubmittingOrder(true);
    try {
      const order = await api('/api/orders', {
        method: 'POST',
        body: {
          waiter_id: activeTab.waiterId,
          waiter_name: activeTab.waiterName,
          table_number: activeTab.tableNumber || 'Walk-in',
          payment_method,
          payment_details,
          discount,
          notes,
          items: activeTab.items.map((i) => ({
            inventory_item_id: i.id,
            quantity: i.quantity,
          })),
        },
      });
      setPaymentOpen(false);
      setSettledReceipt(order);
      setSettledTabId(activeTab.id);
      onToast?.(`Order ${order.order_number} completed`, 'success');
      loadData(); // refresh live stock
    } catch (err) {
      onToast?.(err.message, 'error');
    } finally {
      setSubmittingOrder(false);
    }
  };

  // Closing the receipt closes that settled tab cleanly
  const handleCloseReceipt = () => {
    const idToRemove = settledTabId;
    setSettledReceipt(null);
    setSettledTabId(null);
    if (idToRemove) {
      setTabs((prev) => {
        const next = prev.filter((t) => t.id !== idToRemove);
        setActiveTabId(next[next.length - 1]?.id || null);
        return next;
      });
    }
  };

  return (
    <div className="h-full flex flex-col lg:flex-row overflow-hidden">
      {/* Left: Catalog & Order Tabs */}
      <div className="flex-1 flex flex-col min-w-0 overflow-hidden">
        {/* Order Tabs Strip */}
        <div className="flex items-center gap-1.5 px-4 pt-3 pb-2 bg-white border-b border-slate-200/80 overflow-x-auto shrink-0">
          {tabs.map((tab) => {
            const isActive = tab.id === activeTabId;
            return (
              <button
                key={tab.id}
                onClick={() => setActiveTabId(tab.id)}
                className={`group inline-flex items-center gap-2 px-3.5 py-1.5 rounded-xl text-xs font-semibold border transition shrink-0 ${
                  isActive
                    ? 'bg-slate-900 text-white border-slate-900 shadow-xs'
                    : 'bg-slate-50 text-slate-600 border-slate-200 hover:bg-slate-100'
                }`}
              >
                <span>{tab.label}</span>
                {tab.items.length > 0 && (
                  <span
                    className={`px-1.5 py-0.5 rounded-full text-[10px] ${
                      isActive ? 'bg-orange-500 text-white' : 'bg-slate-200 text-slate-700'
                    }`}
                  >
                    {tab.items.reduce((s, i) => s + i.quantity, 0)}
                  </span>
                )}
                <span
                  role="button"
                  onClick={(e) => handleCloseTab(tab.id, e)}
                  className={`p-0.5 rounded-md transition ${
                    isActive
                      ? 'text-slate-300 hover:text-white hover:bg-white/15'
                      : 'text-slate-400 hover:text-slate-700 hover:bg-slate-200'
                  }`}
                >
                  <X className="w-3 h-3" />
                </span>
              </button>
            );
          })}

          <button
            onClick={() => setWaiterModalOpen(true)}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-xl text-xs font-semibold text-orange-600 bg-orange-50 hover:bg-orange-100 border border-orange-200/70 transition shrink-0"
          >
            <UserPlus className="w-3.5 h-3.5" />
            New Order
          </button>
        </div>

        {/* Search & Category Pills */}
        <div className="px-4 py-3 bg-slate-50/80 border-b border-slate-200/70 space-y-2.5 shrink-0">
          <div className="flex items-center gap-2">
            <div className="relative flex-1">
              <Search className="w-4 h-4 text-slate-400 absolute left-3.5 top-1/2 -translate-y-1/2" />
              <input
                type="text"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder="Search drinks, bottles, food..."
                className="w-full pl-10 pr-4 py-2 text-sm bg-white border border-slate-200 rounded-xl focus:outline-none focus:border-orange-500 transition"
              />
            </div>
            <button
              onClick={loadData}
              title="Refresh stock"
              className="p-2.5 rounded-xl bg-white border border-slate-200 text-slate-500 hover:text-slate-800 hover:bg-slate-50 transition"
            >
              <RefreshCw className="w-4 h-4" />
            </button>
          </div>

          <div className="flex items-center gap-1.5 overflow-x-auto pb-0.5">
            {categories.map((cat) => {
              const active = selectedCategory === cat;
              return (
                <button
                  key={cat}
                  onClick={() => setSelectedCategory(cat)}
                  className={`px-3 py-1.5 rounded-lg text-xs font-medium transition shrink-0 ${
                    active
                      ? 'bg-orange-600 text-white shadow-xs'
                      : 'bg-white text-slate-600 border border-slate-200/80 hover:border-slate-300'
                  }`}
                >
                  {cat}
                </button>
              );
            })}
          </div>
        </div>

        {/* Product Grid */}
        <div className="flex-1 overflow-y-auto p-4">
          {loading ? (
            <div className="text-center text-sm text-slate-400 py-16">Loading catalog...</div>
          ) : filteredProducts.length === 0 ? (
            <div className="text-center text-sm text-slate-400 py-16">No matching items found.</div>
          ) : (
            <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 xl:grid-cols-5 gap-3">
              {filteredProducts.map((p) => {
                const out = p.quantity <= 0;
                const low = p.quantity > 0 && p.quantity <= p.min_level;
                return (
                  <button
                    key={p.id}
                    type="button"
                    disabled={out}
                    onClick={() => addToCart(p)}
                    className={`group flex flex-col text-left rounded-2xl bg-white border transition overflow-hidden ${
                      out
                        ? 'opacity-50 border-slate-200 cursor-not-allowed'
                        : 'border-slate-200/90 hover:border-orange-400 hover:shadow-md active:scale-[0.98]'
                    }`}
                  >
                    <div className="relative aspect-[4/3] w-full bg-slate-100/80 flex items-center justify-center overflow-hidden">
                      {p.image_path ? (
                        <img
                          src={p.image_path}
                          alt={p.name}
                          loading="lazy"
                          className="w-full h-full object-cover group-hover:scale-105 transition duration-300"
                          onError={(e) => {
                            e.currentTarget.style.display = 'none';
                          }}
                        />
                      ) : (
                        <span className="text-3xl">{p.image_emoji || '🍹'}</span>
                      )}
                      <span
                        className={`absolute top-2 right-2 px-1.5 py-0.5 rounded-md text-[10px] font-semibold backdrop-blur-xs ${
                          out
                            ? 'bg-red-600 text-white'
                            : low
                            ? 'bg-amber-500/90 text-white'
                            : 'bg-white/90 text-slate-700 border border-slate-200/60'
                        }`}
                      >
                        {out ? 'Out' : `${p.quantity} left`}
                      </span>
                    </div>

                    <div className="p-2.5 flex-1 flex flex-col justify-between">
                      <div className="text-xs font-semibold text-slate-800 line-clamp-2 leading-snug">
                        {p.name}
                      </div>
                      <div className="flex items-center justify-between mt-2">
                        <span className="text-xs font-bold text-orange-600 font-mono-receipt">
                          {formatMoney(p.cost_price, currency)}
                        </span>
                        <span className="text-[10px] text-slate-400">{p.unit}</span>
                      </div>
                    </div>
                  </button>
                );
              })}
            </div>
          )}
        </div>
      </div>

      {/* Right: Minimalistic Sticky Cart Panel */}
      <aside className="w-full lg:w-[340px] xl:w-[370px] bg-white border-t lg:border-t-0 lg:border-l border-slate-200/90 flex flex-col shrink-0 max-h-[45vh] lg:max-h-none">
        {/* Cart Header */}
        <div className="px-4 py-3.5 border-b border-slate-100 flex items-center justify-between gap-2 shrink-0">
          <div className="min-w-0">
            <div className="text-xs font-semibold text-slate-900 truncate">
              {activeTab ? `Order · ${activeTab.label}` : 'No Active Order'}
            </div>
            <div className="text-[11px] text-slate-400">
              {activeTab ? `${activeTab.items.reduce((s, i) => s + i.quantity, 0)} items` : 'Pick a waiter to begin'}
            </div>
          </div>

          {activeTab && (
            <input
              type="text"
              value={activeTab.tableNumber}
              onChange={(e) => updateTableNumber(e.target.value)}
              placeholder="Table #"
              className="w-24 px-2.5 py-1 text-xs bg-slate-50 border border-slate-200 rounded-lg text-right focus:outline-none focus:bg-white focus:border-orange-500"
            />
          )}
        </div>

        {/* Cart Items */}
        <div className="flex-1 overflow-y-auto px-4 py-3 space-y-2">
          {!activeTab ? (
            <div className="h-full flex flex-col items-center justify-center text-center py-8">
              <ShoppingBag className="w-8 h-8 text-slate-300 mb-2" />
              <p className="text-xs text-slate-500 mb-3">Select a waiter to open an order tab</p>
              <button
                onClick={() => setWaiterModalOpen(true)}
                className="px-4 py-2 rounded-xl text-xs font-semibold text-white bg-orange-600 hover:bg-orange-700 transition"
              >
                Pick Waiter
              </button>
            </div>
          ) : activeTab.items.length === 0 ? (
            <div className="h-full flex flex-col items-center justify-center text-center py-8 text-slate-400">
              <ShoppingBag className="w-7 h-7 text-slate-300 mb-2" />
              <p className="text-xs">Tap products to add to {activeTab.waiterName}&apos;s order</p>
            </div>
          ) : (
            activeTab.items.map((item) => (
              <div
                key={item.id}
                className="flex items-center justify-between gap-2.5 p-2.5 rounded-xl bg-slate-50/80 border border-slate-200/60"
              >
                <div className="min-w-0 flex-1">
                  <div className="text-xs font-semibold text-slate-800 truncate">{item.name}</div>
                  <div className="text-[11px] text-slate-500 font-mono-receipt">
                    {formatMoney(item.price, currency)} × {item.quantity}
                  </div>
                </div>

                <div className="flex items-center gap-1 shrink-0">
                  <button
                    onClick={() => updateCartQty(item.id, -1)}
                    className="w-7 h-7 rounded-lg bg-white border border-slate-200 flex items-center justify-center text-slate-600 hover:border-slate-300"
                  >
                    <Minus className="w-3 h-3" />
                  </button>
                  <span className="w-6 text-center text-xs font-semibold text-slate-900">
                    {item.quantity}
                  </span>
                  <button
                    onClick={() => updateCartQty(item.id, 1)}
                    className="w-7 h-7 rounded-lg bg-white border border-slate-200 flex items-center justify-center text-slate-600 hover:border-slate-300"
                  >
                    <Plus className="w-3 h-3" />
                  </button>
                  <button
                    onClick={() => updateCartQty(item.id, -item.quantity)}
                    className="w-7 h-7 rounded-lg text-slate-400 hover:text-red-500 flex items-center justify-center"
                  >
                    <Trash2 className="w-3.5 h-3.5" />
                  </button>
                </div>
              </div>
            ))
          )}
        </div>

        {/* Cart Footer */}
        <div className="p-4 border-t border-slate-100 bg-white space-y-3 shrink-0">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-slate-500">Total</span>
            <span className="text-lg font-bold text-slate-900 font-mono-receipt">
              {formatMoney(cartSubtotal, currency)}
            </span>
          </div>

          <button
            type="button"
            disabled={!activeTab || activeTab.items.length === 0}
            onClick={() => setPaymentOpen(true)}
            className="w-full inline-flex items-center justify-center gap-2 py-3 px-4 rounded-xl text-sm font-semibold text-white bg-orange-600 hover:bg-orange-700 disabled:bg-slate-200 disabled:text-slate-400 transition shadow-xs"
          >
            Charge {cartSubtotal > 0 ? formatMoney(cartSubtotal, currency) : ''}
            <ArrowRight className="w-4 h-4" />
          </button>
        </div>
      </aside>

      {/* Modals */}
      <WaiterModal
        open={waiterModalOpen}
        waiters={waiters}
        onSelect={handleSelectWaiter}
        onClose={() => setWaiterModalOpen(false)}
        allowDismiss={tabs.length > 0}
      />

      <PaymentModal
        open={paymentOpen}
        subtotal={cartSubtotal}
        waiterName={activeTab?.waiterName || ''}
        tableNumber={activeTab?.tableNumber || 'Walk-in'}
        enabledMethods={settings?.enabled_payment_methods}
        currency={currency}
        submitting={submittingOrder}
        onConfirm={handleConfirmPayment}
        onClose={() => setPaymentOpen(false)}
      />

      <ReceiptModal order={settledReceipt} settings={settings} onClose={handleCloseReceipt} />
    </div>
  );
}
