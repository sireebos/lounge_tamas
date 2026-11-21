const TOKEN_KEY = 'tamas_pos_token';

export function getToken() {
  return localStorage.getItem(TOKEN_KEY);
}

export function setToken(token) {
  if (token) localStorage.setItem(TOKEN_KEY, token);
  else localStorage.removeItem(TOKEN_KEY);
}

export async function api(path, options = {}) {
  const token = getToken();
  const isFormData = options.body instanceof FormData;
  const headers = {
    ...(isFormData ? {} : { 'Content-Type': 'application/json' }),
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
    ...(options.headers || {}),
  };

  const res = await fetch(path, {
    ...options,
    headers,
    body: isFormData
      ? options.body
      : options.body && typeof options.body !== 'string'
      ? JSON.stringify(options.body)
      : options.body,
  });

  const data = await res.json().catch(() => ({}));
  if (!res.ok) {
    throw new Error(data.error || `Request failed (${res.status})`);
  }
  return data;
}

export function formatMoney(amount, symbol = '₦') {
  const n = Number(amount) || 0;
  return `${symbol}${n.toLocaleString('en-NG', { maximumFractionDigits: 0 })}`;
}

export const UNIT_OPTIONS = [
  'Bottle',
  'Can',
  'Plate',
  'Glass',
  'Shot',
  'Cup',
  'Portion',
  'Bowl',
  'Wrap',
  'Pack',
  'Carton',
  'Crate',
  'Pcs',
  'Stick',
  'Kg',
  'Litre',
];

export const PAYMENT_METHOD_LABELS = {
  cash: 'Cash',
  transfer: 'Bank Transfer',
  pos: 'POS Card',
  cash_transfer: 'Cash + Transfer',
  cash_pos: 'Cash + POS',
};
