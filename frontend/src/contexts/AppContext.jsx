import { createContext, useContext, useEffect, useState } from 'react';
import { mockNotifications } from '../data/mockData';
import { clearAuthSession, rentifyApi, storeAuthSession } from '../lib/api';

const AppContext = createContext();

const getStoredUser = () => localStorage.getItem('rentify_user') || sessionStorage.getItem('rentify_user');

const readLoginLog = () => {
  try {
    const saved = localStorage.getItem('rentify_login_log');
    return saved ? JSON.parse(saved) : [];
  } catch {
    return [];
  }
};

const writeLoginLog = (log) => {
  try {
    localStorage.setItem('rentify_login_log', JSON.stringify(log));
  } catch {
    // ignore write errors
  }
};

const upsertLoginLog = (email, field, value) => {
  const log = readLoginLog();
  const idx = log.findIndex(e => e.email === email);
  if (idx >= 0) {
    log[idx][field] = value;
  } else {
    log.push({ email, [field]: value });
  }
  writeLoginLog(log);
};

const readStoredCart = () => {
  try {
    const saved = JSON.parse(localStorage.getItem('rentify_cart') || '[]');
    return Array.isArray(saved) ? saved : [];
  } catch {
    return [];
  }
};

const normalizeUser = profile => ({
  id: profile.id,
  name: profile.fullName,
  email: profile.email,
  phone: profile.phone || '',
  location: profile.location || '',
  profileImage: profile.avatarUrl || '',
  avatarUrl: profile.avatarUrl || '',
  role: profile.role || 'User',
  rentalsCount: profile.rentalCount || 0,
  favoritesCount: profile.favoriteCount || 0,
});

export function AppProvider({ children }) {
  const [isLoggedIn, setIsLoggedIn] = useState(() => Boolean(getStoredUser()));
  const [user, setUser] = useState(() => {
    const saved = getStoredUser();
    return saved ? JSON.parse(saved) : null;
  });
  const [favorites, setFavorites] = useState(() => new Set());
  const [rentals, setRentals] = useState([]);
  const [notifications, setNotifications] = useState([]);
  const [items, setItems] = useState([]);
  const [cart, setCart] = useState(readStoredCart);
  const [theme, setTheme] = useState(() => {
    const stored = localStorage.getItem('rentify_theme');
    if (stored === 'dark' || stored === 'light') return stored;
    // Match the pre-paint script in index.html: respect OS preference until the user picks one.
    return (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches) ? 'dark' : 'light';
  });

  useEffect(() => {
    rentifyApi.listings.list()
      .then(setItems)
      .catch(() => setItems([]));

    const hasToken = Boolean(localStorage.getItem('rentify_token') || sessionStorage.getItem('rentify_token'));
    if (!hasToken) return;

    rentifyApi.auth.me()
      .then(profile => {
        setUser(normalizeUser(profile));
        setIsLoggedIn(true);
      })
      .catch(() => {
        clearAuthSession();
        setUser(null);
        setIsLoggedIn(false);
      });

    rentifyApi.favorites.list().then(favorites =>
      setFavorites(new Set(favorites.map(item => item.id))))
      .catch(() => setFavorites(new Set()));
    rentifyApi.rentals.list().then(setRentals).catch(() => setRentals([]));
  }, []);

  useEffect(() => {
    document.documentElement.setAttribute('data-theme', theme);
    localStorage.setItem('rentify_theme', theme);
  }, [theme]);

  const toggleTheme = () => setTheme(t => (t === 'dark' ? 'light' : 'dark'));

  const login = async ({ email, password, remember = true }) => {
    const data = await rentifyApi.auth.login({ email, password });
    const profile = normalizeUser(data.user);
    storeAuthSession({ token: data.token, user: profile }, remember);
    setUser(profile);
    setIsLoggedIn(true);
    upsertLoginLog(profile.email, 'lastLogin', new Date().toISOString());
  };

  const updateUser = (updates) => {
    setUser(prev => {
      const next = { ...(prev || {}), ...updates };
      if (localStorage.getItem('rentify_user')) {
        localStorage.setItem('rentify_user', JSON.stringify(next));
      } else if (sessionStorage.getItem('rentify_user')) {
        sessionStorage.setItem('rentify_user', JSON.stringify(next));
      }
      return next;
    });
  };

  const updateProfile = async (profile) => {
    const updated = await rentifyApi.profile.update({
      fullName: profile.name || profile.fullName,
      email: profile.email,
      phone: profile.phone || '',
      location: profile.location || '',
      avatarUrl: profile.profileImage || profile.avatarUrl || '',
    });
    const normalized = normalizeUser(updated);
    setUser(normalized);
    return normalized;
  };

  const register = async ({ name, email, password }) => {
    const data = await rentifyApi.auth.register({ fullName: name, email, password });
    return data.user;
  };

  const logout = () => {
    // Record last logout time before clearing user
    if (user?.email) {
      upsertLoginLog(user.email, 'lastLogout', new Date().toISOString());
    }
    setUser(null);
    setIsLoggedIn(false);
    clearAuthSession();
  };

  const addNotification = (notification) => {
    setNotifications(prev => [{ id: Date.now(), read: false, ...notification }, ...prev]);
  };

  const deleteNotification = (id) => {
    setNotifications(prev => prev.filter(n => n.id !== id));
  };

  const markNotificationRead = (id) => {
    setNotifications(prev => prev.map(n => n.id === id ? { ...n, read: true } : n));
  };

  const markAllNotificationsRead = () => {
    setNotifications(prev => prev.map(n => ({ ...n, read: true })));
  };

  const clearNotifications = () => {
    setNotifications([]);
  };

  const toggleFavorite = async (id) => {
    if (favorites.has(id)) await rentifyApi.favorites.remove(id);
    else await rentifyApi.favorites.add(id);
    setFavorites(prev => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  };

  const addRental = (rental) => {
    setRentals(prev => [rental, ...prev.filter(item => item.id !== rental.id)]);
  };

  const updateRental = (id, updates) => {
    setRentals(prev => prev.map(r => r.id === id ? { ...r, ...updates } : r));
  };

  const isFavorited = (id) => favorites.has(id);

  const addToCart = (item) => {
    setCart(prev => {
      if (prev.some(c => c.id === item.id)) return prev;
      const next = [...prev, { ...item, addedAt: Date.now() }];
      localStorage.setItem('rentify_cart', JSON.stringify(next));
      return next;
    });
  };

  const removeFromCart = (itemId) => {
    setCart(prev => {
      const next = prev.filter(c => c.id !== itemId);
      localStorage.setItem('rentify_cart', JSON.stringify(next));
      return next;
    });
  };

  const isInCart = (itemId) => cart.some(c => c.id === itemId);

  return (
    <AppContext.Provider value={{
      isLoggedIn, setIsLoggedIn, user, setUser, updateUser, updateProfile, login, register, logout, items,
      favorites, toggleFavorite, isFavorited,
      rentals, addRental, updateRental, notifications, addNotification, deleteNotification,
      markNotificationRead, markAllNotificationsRead, clearNotifications,
      cart, addToCart, removeFromCart, isInCart,
      theme, setTheme, toggleTheme,
    }}>
      {children}
    </AppContext.Provider>
  );
}

export function useApp() {
  return useContext(AppContext);
}
