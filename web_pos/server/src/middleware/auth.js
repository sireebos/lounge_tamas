import jwt from 'jsonwebtoken';

const JWT_SECRET = process.env.JWT_SECRET || 'tamas_lounge_pos_secret_change_in_production';

export function signToken(user) {
  return jwt.sign(
    {
      id: user.id,
      email: user.email,
      name: user.name,
      role: user.role,
    },
    JWT_SECRET,
    { expiresIn: '18h' }
  );
}

export function requireAuth(req, res, next) {
  const header = req.headers.authorization || '';
  const token = header.startsWith('Bearer ') ? header.slice(7) : null;
  if (!token) {
    return res.status(401).json({ error: 'Authentication required' });
  }
  try {
    req.user = jwt.verify(token, JWT_SECRET);
    next();
  } catch {
    return res.status(401).json({ error: 'Invalid or expired session' });
  }
}

export function hasRole(user, role) {
  if (!user?.role) return false;
  return user.role
    .split(',')
    .map((r) => r.trim().toLowerCase())
    .includes(role.toLowerCase());
}

export function requireAdmin(req, res, next) {
  if (!req.user) return res.status(401).json({ error: 'Authentication required' });
  if (hasRole(req.user, 'admin') || hasRole(req.user, 'developer')) {
    return next();
  }
  return res.status(403).json({ error: 'Administrator access required' });
}
