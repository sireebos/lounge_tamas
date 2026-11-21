import fs from 'fs';
import path from 'path';
import { fileURLToPath } from 'url';
import bcrypt from 'bcryptjs';
import { query } from './client.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const catalogPath = path.resolve(__dirname, '../../../../Resources/Products/catalog_items.json');

function inferCategory(title) {
  const t = title.toLowerCase();
  if (t.includes('shisha') || t.includes('coal')) return 'Shisha & Lounge';
  if (t.includes('wine') || t.includes('andre') || t.includes('martini') || t.includes('pure heaven') || t.includes('four cousins') || t.includes('carlo') || t.includes('valleta') || t.includes('baron') || t.includes('drostdy')) return 'Wines';
  if (t.includes('hennessy') || t.includes('martel') || t.includes('azul') || t.includes('don julio') || t.includes('jameson') || t.includes('jack') || t.includes('red label') || t.includes('black label') || t.includes('american honey') || t.includes('baileys') || t.includes('gordons') || t.includes('vodka') || t.includes('tequila') || t.includes('campari') || t.includes('shots') || t.includes('bitters') || t.includes('spanish fly') || t.includes('best cream') || t.includes('imperial') || t.includes('smirnoff')) return 'Spirits & Bitters';
  if (t.includes('parfait') || t.includes('milk shake') || t.includes('shawarma') || t.includes('rice') || t.includes('noodles') || t.includes('soup') || t.includes('pastry') || t.includes('fish') || t.includes('chicken')) return 'Food & Treats';
  if (t.includes('monster') || t.includes('predator') || t.includes('fearless') || t.includes('water') || t.includes('coke') || t.includes('fanta') || t.includes('sprite') || t.includes('malt') || t.includes('teem') || t.includes('vital milk') || t.includes('holandia') || t.includes('chivita') || t.includes('fayrouz') || t.includes('lacoco')) return 'Soft & Energy';
  return 'Beers & Cider';
}

function inferUnit(title) {
  const t = title.toLowerCase();
  if (t.includes('shot')) return 'Shot';
  if (t.includes('parfait') || t.includes('milk shake')) return 'Cup';
  if (t.includes('shisha')) return 'Pack';
  if (t.includes('coal')) return 'Pcs';
  if (t.includes('shawarma')) return 'Wrap';
  if (t.includes('rice') || t.includes('noodles')) return 'Plate';
  if (t.includes('soup')) return 'Bowl';
  if (t.includes('can') || t.includes('monster') || t.includes('predator')) return 'Can';
  return 'Bottle';
}

export async function runSeed() {
  // 1. Seed default BrandingSettings
  const brandingCount = await query('SELECT COUNT(*)::int AS cnt FROM branding_settings');
  if (brandingCount.rows[0].cnt === 0) {
    await query(
      `INSERT INTO branding_settings (
        business_name, business_subtitle, address, phone, currency_symbol,
        receipt_header, receipt_footer, trademark_text, accent_color, show_demo_login, enabled_payment_methods
      ) VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11)`,
      [
        'Tamas Lounge',
        'Lounge & Bar',
        '153 Benin Auchi Road, Eyaen Quarters',
        '+234 803 369 7365',
        '₦',
        'Tamas Lounge — Premium Hospitality',
        'Thank you for your patronage!',
        'Built by imax Digital Fusion - 2348033697365',
        '#FF5722',
        false,
        'cash,transfer,pos,cash_transfer,cash_pos',
      ]
    );
  }

  // 2. Seed default accounts: dev@tamas.com and admin@tamas.com
  const userCount = await query('SELECT COUNT(*)::int AS cnt FROM users');
  if (userCount.rows[0].cnt === 0) {
    const hash = await bcrypt.hash('password', 10);
    await query(
      `INSERT INTO users (name, email, password_hash, role, department, status)
       VALUES
         ('Developer', 'dev@tamas.com', $1, 'developer,admin', 'management', 'active'),
         ('Administrator', 'admin@tamas.com', $1, 'admin', 'management', 'active')`,
      [hash]
    );
  }

  // 3. Seed default Waiters
  const waiterCount = await query('SELECT COUNT(*)::int AS cnt FROM waiters');
  if (waiterCount.rows[0].cnt === 0) {
    const defaultWaiters = [
      ['Precious', 'W01', ''],
      ['Blessing', 'W02', ''],
      ['Chioma', 'W03', ''],
      ['Joy', 'W04', ''],
      ['Peace', 'W05', ''],
      ['Faith', 'W06', ''],
    ];
    for (const [name, code, phone] of defaultWaiters) {
      await query(
        'INSERT INTO waiters (name, code, phone, is_active) VALUES ($1, $2, $3, TRUE) ON CONFLICT (code) DO NOTHING',
        [name, code, phone]
      );
    }
  }

  // 4. Seed Categories & 56+ Inventory Items from catalog_items.json
  const invCount = await query('SELECT COUNT(*)::int AS cnt FROM inventory_items');
  if (invCount.rows[0].cnt === 0 && fs.existsSync(catalogPath)) {
    const raw = fs.readFileSync(catalogPath, 'utf-8').replace(/^\uFEFF/, '');
    const items = JSON.parse(raw);
    const seenCategories = new Set();

    let skuIdx = 1;
    for (const entry of items) {
      const name = (entry.Title || '').trim();
      if (!name) continue;
      const category = inferCategory(name);
      const unit = inferUnit(name);
      const price = Number(entry.Price) || 0;
      const fileName = entry.LocalImagePath ? path.basename(entry.LocalImagePath.replace(/\\/g, '/')) : '';
      const imagePath = fileName ? `/products/${fileName}` : '';
      const sku = `TL-${String(skuIdx++).padStart(3, '0')}`;

      seenCategories.add(category);

      await query(
        `INSERT INTO inventory_items (name, description, category, sub_category, unit, quantity, cost_price, min_level, reorder_quantity, sku, image_path, image_emoji)
         VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12)`,
        [name, '', category, '', unit, 50, price, 5, 20, sku, imagePath, '🍹']
      );
    }

    let order = 1;
    for (const cat of seenCategories) {
      await query(
        'INSERT INTO categories (name, sort_order) VALUES ($1, $2) ON CONFLICT (name) DO NOTHING',
        [cat, order++]
      );
    }
    console.log(`[Seed] Seeded ${items.length} catalog products across ${seenCategories.size} categories.`);
  }
}
