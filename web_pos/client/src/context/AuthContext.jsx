import React, { createContext, useContext, useEffect, useState, useCallback } from 'react';
import { api, getToken, setToken } from '../api/client';

const AuthContext = createContext(null);

export function AuthProvider({ children }) {
  const [user, setUser] = useState(null);
  const [settings, setSettings] = useState({
    business_name: 'Tamas Lounge',
    business_subtitle: 'Lounge & Bar',
    address: '153 Benin Auchi Road, Eyaen Quarters',
    phone: '+234 803 369 7365',
    currency_symbol: '₦',
    receipt_header: 'Tamas Lounge — Premium Hospitality',
    receipt_footer: 'Thank you for your patronage!',
    trademark_text: 'Built by imax Digital Fusion - 2348033697365',
    accent_color: '#FF5722',
    show_demo_login: false,
    enabled_payment_methods: 'cash,transfer,pos,cash_transfer,cash_pos',
    db_mode: 'embedded-pglite',
  });
  const [loading, setLoading] = useState(true);

  const refreshSettings = useCallback(async () => {
    try {
      const s = await api('/api/settings/public');
      setSettings(s);
    } catch {
      // keep defaults
    }
  }, []);

  useEffect(() => {
    async function boot() {
      await refreshSettings();
      const token = getToken();
      if (token) {
        try {
          const res = await api('/api/auth/me');
          setUser(res.user);
        } catch {
          setToken(null);
          setUser(null);
        }
      }
      setLoading(false);
    }
    boot();
  }, [refreshSettings]);

  const login = async (email, password) => {
    const res = await api('/api/auth/login', {
      method: 'POST',
      body: { email, password },
    });
    setToken(res.token);
    setUser(res.user);
    return res.user;
  };

  const logout = () => {
    setToken(null);
    setUser(null);
  };

  const hasRole = (role) => {
    if (!user?.role) return false;
    return user.role
      .split(',')
      .map((r) => r.trim().toLowerCase())
      .includes(role.toLowerCase());
  };

  const isAdmin = hasRole('admin') || hasRole('developer');

  return (
    <AuthContext.Provider
      value={{ user, isAdmin, hasRole, loading, settings, refreshSettings, login, logout }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within AuthProvider');
  return ctx;
}
