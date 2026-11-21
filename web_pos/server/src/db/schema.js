import { exec } from './client.js';

export async function runSchema() {
  await exec(`
    CREATE TABLE IF NOT EXISTS users (
      id SERIAL PRIMARY KEY,
      name VARCHAR(100) NOT NULL,
      email VARCHAR(150) NOT NULL UNIQUE,
      password_hash VARCHAR(255) NOT NULL,
      role VARCHAR(50) NOT NULL DEFAULT 'staff',
      department VARCHAR(50) DEFAULT 'service',
      status VARCHAR(20) NOT NULL DEFAULT 'active',
      created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
      updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
    );

    CREATE TABLE IF NOT EXISTS waiters (
      id SERIAL PRIMARY KEY,
      name VARCHAR(100) NOT NULL,
      code VARCHAR(30) NOT NULL UNIQUE,
      phone VARCHAR(40) DEFAULT '',
      is_active BOOLEAN NOT NULL DEFAULT TRUE,
      created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
    );

    CREATE TABLE IF NOT EXISTS categories (
      id SERIAL PRIMARY KEY,
      name VARCHAR(100) NOT NULL UNIQUE,
      icon VARCHAR(16) DEFAULT '🏷',
      color VARCHAR(20) DEFAULT '#FF5722',
      sort_order INTEGER NOT NULL DEFAULT 0,
      created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
    );

    CREATE TABLE IF NOT EXISTS inventory_items (
      id SERIAL PRIMARY KEY,
      name VARCHAR(150) NOT NULL,
      description TEXT DEFAULT '',
      category VARCHAR(80) DEFAULT 'Tama''s Lounge',
      sub_category VARCHAR(80) DEFAULT '',
      unit VARCHAR(30) NOT NULL DEFAULT 'Bottle',
      quantity INTEGER NOT NULL DEFAULT 0,
      cost_price NUMERIC(12,2) NOT NULL DEFAULT 0,
      min_level INTEGER NOT NULL DEFAULT 5,
      reorder_quantity INTEGER NOT NULL DEFAULT 10,
      sku VARCHAR(60) DEFAULT '',
      image_path TEXT DEFAULT '',
      image_emoji VARCHAR(16) DEFAULT '🍹',
      created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
      updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
    );

    CREATE TABLE IF NOT EXISTS orders (
      id SERIAL PRIMARY KEY,
      order_number VARCHAR(50) NOT NULL UNIQUE,
      table_number VARCHAR(50) DEFAULT 'Walk-in',
      user_id INTEGER REFERENCES users(id) ON DELETE SET NULL,
      operator_name VARCHAR(100) DEFAULT '',
      waiter_id INTEGER REFERENCES waiters(id) ON DELETE SET NULL,
      waiter_name VARCHAR(100) DEFAULT '',
      status VARCHAR(30) NOT NULL DEFAULT 'completed',
      payment_method VARCHAR(50) DEFAULT 'cash',
      payment_details JSONB DEFAULT '{}'::jsonb,
      subtotal NUMERIC(12,2) NOT NULL DEFAULT 0,
      discount NUMERIC(12,2) NOT NULL DEFAULT 0,
      total NUMERIC(12,2) NOT NULL DEFAULT 0,
      notes TEXT DEFAULT '',
      created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
      updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
    );

    CREATE TABLE IF NOT EXISTS order_items (
      id SERIAL PRIMARY KEY,
      order_id INTEGER NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
      inventory_item_id INTEGER REFERENCES inventory_items(id) ON DELETE SET NULL,
      item_name VARCHAR(150) NOT NULL,
      unit VARCHAR(30) DEFAULT 'Bottle',
      quantity INTEGER NOT NULL DEFAULT 1,
      price NUMERIC(12,2) NOT NULL DEFAULT 0,
      total NUMERIC(12,2) NOT NULL DEFAULT 0,
      image_path TEXT DEFAULT '',
      created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
    );

    CREATE TABLE IF NOT EXISTS inventory_logs (
      id SERIAL PRIMARY KEY,
      item_id INTEGER NOT NULL REFERENCES inventory_items(id) ON DELETE CASCADE,
      quantity_change INTEGER NOT NULL,
      reason TEXT DEFAULT '',
      user_id INTEGER REFERENCES users(id) ON DELETE SET NULL,
      created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
    );

    CREATE TABLE IF NOT EXISTS branding_settings (
      id SERIAL PRIMARY KEY,
      business_name VARCHAR(150) NOT NULL DEFAULT 'Tamas Lounge',
      business_subtitle VARCHAR(150) NOT NULL DEFAULT 'Lounge & Bar',
      address TEXT NOT NULL DEFAULT '153 Benin Auchi Road, Eyaen Quarters',
      phone VARCHAR(60) NOT NULL DEFAULT '+234 803 369 7365',
      currency_symbol VARCHAR(10) NOT NULL DEFAULT '₦',
      receipt_header TEXT NOT NULL DEFAULT 'Welcome to Tamas Lounge',
      receipt_footer TEXT NOT NULL DEFAULT 'Thank you for your patronage!',
      trademark_text TEXT NOT NULL DEFAULT 'Built by imax Digital Fusion - 2348033697365',
      accent_color VARCHAR(20) NOT NULL DEFAULT '#FF5722',
      show_demo_login BOOLEAN NOT NULL DEFAULT FALSE,
      enabled_payment_methods TEXT NOT NULL DEFAULT 'cash,transfer,pos,cash_transfer,cash_pos',
      updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
    );

    CREATE INDEX IF NOT EXISTS idx_orders_created_at ON orders(created_at DESC);
    CREATE INDEX IF NOT EXISTS idx_orders_waiter_id ON orders(waiter_id);
    CREATE INDEX IF NOT EXISTS idx_order_items_order_id ON order_items(order_id);
    CREATE INDEX IF NOT EXISTS idx_inventory_logs_item_id ON inventory_logs(item_id);
    CREATE INDEX IF NOT EXISTS idx_inventory_logs_created_at ON inventory_logs(created_at DESC);
  `);
}
