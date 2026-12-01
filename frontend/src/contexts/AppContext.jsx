import { createContext, useContext, useEffect, useState } from 'react';
import { mockItems, mockNotifications, mockRentals } from '../data/mockData';
import { apiFetch, isDemoMode } from '../lib/api';
import { calendarDaysBetween, parseCalendarDate } from '../lib/calendarDate';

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

const readStoredFavorites = () => {
  if (!isDemoMode) return new Set();
  try {
    const saved = JSON.parse(localStorage.getItem('rentify_demo_favorites') || '[]');
    return new Set(Array.isArray(saved) ? saved : []);
  } catch {
    return new Set();
  }
};
const readStoredRentals = () => {
  if (!isDemoMode) return [];
  try {
    const saved = JSON.parse(localStorage.getItem('rentify_demo_rentals') || '[]');
    return Array.isArray(saved) ? saved : [];
  } catch {
    return [];
  }
};
const readStoredCart = () => {
  try {
    const saved = JSON.parse(localStorage.getItem('rentify_cart') || '[]');
    return Array.isArray(saved) ? saved : [];
  } catch {
    return [];
  }
};

const toRentalView = (rental) => {
  const start = parseCalendarDate(rental.startDate);
  const end = parseCalendarDate(rental.endDate);
  return {
    ...rental,
    item: rental.itemTitle,
    _start: rental.startDate,
    _end: rental.endDate,
    dayCount: calendarDaysBetween(rental.startDate, rental.endDate),
    startDate: start.toLocaleDateString('en-US', { month: 'short', day: 'numeric' }),
    endDate: end.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' }),
  };
};

export function AppProvider({ children }) {
  const [isLoggedIn, setIsLoggedIn] = useState(() => isDemoMode && Boolean(getStoredUser()));
  const [user, setUser] = useState(() => {
    const saved = isDemoMode ? getStoredUser() : null;
    return saved ? JSON.parse(saved) : null;
  });
  const [favorites, setFavorites] = useState(readStoredFavorites);
  const [rentals, setRentals] = useState(() => isDemoMode
    ? [...Object.values(mockRentals).flat(), ...readStoredRentals()]
    : []);
  const [notifications, setNotifications] = useState(isDemoMode ? mockNotifications : []);
  const [items, setItems] = useState(isDemoMode ? mockItems : []);
  const [catalogLoading, setCatalogLoading] = useState(true);
  const [catalogError, setCatalogError] = useState('');
  const [rentalsLoading, setRentalsLoading] = useState(!isDemoMode);
  const [rentalsError, setRentalsError] = useState('');
  const [sessionError, setSessionError] = useState('');
  const [authLoading, setAuthLoading] = useState(!isDemoMode);
  const [cart, setCart] = useState(readStoredCart);
  const [theme, setTheme] = useState(() => {
    const stored = localStorage.getItem('rentify_theme');
    if (stored === 'dark' || stored === 'light') return stored;
    // Match the pre-paint script in index.html: respect OS preference until the user picks one.
    return (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches) ? 'dark' : 'light';
  });

  useEffect(() => {
    let active = true;
    const loadItems = async () => {
      try {
        const response = await apiFetch('/api/items');
        if (!response.ok) throw new Error(`Catalog request failed (${response.status}).`);
        const catalog = await response.json();
        if (!Array.isArray(catalog)) throw new Error('The server returned an invalid catalog.');
        if (active) {
          setItems(catalog);
          setCatalogError('');
        }
      } catch (error) {
        if (active) {
          setItems(isDemoMode ? mockItems : []);
          setCatalogError(isDemoMode ? '' : error.message || 'Unable to load rentals. Check the API connection and try again.');
        }
      } finally {
        if (active) setCatalogLoading(false);
      }
    };
    loadItems();
    return () => { active = false; };
  }, []);

  useEffect(() => {
    if (isDemoMode) return undefined;

    let active = true;
    const restoreSession = async () => {
      try {
        const response = await apiFetch('/api/auth/me');
        if (response.status === 401) {
          if (active) {
            setUser(null);
            setIsLoggedIn(false);
          }
          return;
        }
        if (!response.ok) throw new Error(`Session request failed (${response.status}).`);
        const data = await response.json();
        if (!data.user) throw new Error('The server returned an invalid customer session.');
        if (active) {
          setUser(data.user);
          setIsLoggedIn(true);
        }
      } catch {
        if (active) {
          setUser(null);
          setIsLoggedIn(false);
          setSessionError('Unable to verify your session. Check the API connection and sign in again.');
        }
      } finally {
        if (active) setAuthLoading(false);
      }
    };

    restoreSession();
    return () => { active = false; };
  }, []);

  useEffect(() => {
    if (isDemoMode) return undefined;
    if (!isLoggedIn) {
      setRentals([]);
      setRentalsError('');
      setRentalsLoading(false);
      return undefined;
    }

    let active = true;
    const loadRentals = async () => {
      setRentalsLoading(true);
      try {
        const response = await apiFetch('/api/rentals');
        if (!response.ok) throw new Error(`Rental history request failed (${response.status}).`);
        const data = await response.json();
        if (!Array.isArray(data.rentals)) throw new Error('The server returned invalid rental history.');
        const rentalHistory = data.rentals.map(toRentalView);
        if (active) {
          setRentals(rentalHistory);
          setRentalsError('');
        }
      } catch (error) {
        if (active) {
          setRentals([]);
          setRentalsError(error.message || 'Unable to load your rentals. Check the API connection and try again.');
        }
      } finally {
        if (active) setRentalsLoading(false);
      }
    };

    loadRentals();
    return () => { active = false; };
  }, [isLoggedIn]);

  useEffect(() => {
    document.documentElement.setAttribute('data-theme', theme);
    localStorage.setItem('rentify_theme', theme);
  }, [theme]);

  const toggleTheme = () => setTheme(t => (t === 'dark' ? 'light' : 'dark'));

  const login = async ({ email, password, remember = true }) => {
    const response = await apiFetch('/api/auth/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password }),
    });
    const data = await response.json();
    if (!response.ok) throw new Error(data.error || 'Unable to sign in.');
    if (!data.user) throw new Error('The server did not return a customer profile.');
    setUser(data.user);
    setIsLoggedIn(true);
    setSessionError('');
    if (isDemoMode) {
      localStorage.removeItem('rentify_user');
      sessionStorage.removeItem('rentify_user');
      (remember ? localStorage : sessionStorage).setItem('rentify_user', JSON.stringify(data.user));
      upsertLoginLog(data.user.email, 'lastLogin', new Date().toISOString());
    }
  };

  const updateUser = (updates) => {
    setUser(prev => {
      const next = { ...(prev || {}), ...updates };
      if (!isDemoMode) return next;
      if (localStorage.getItem('rentify_user')) {
        localStorage.setItem('rentify_user', JSON.stringify(next));
      } else if (sessionStorage.getItem('rentify_user')) {
        sessionStorage.setItem('rentify_user', JSON.stringify(next));
      }
      return next;
    });
  };

  const register = async ({ name, email, password }) => {
    const response = await apiFetch('/api/auth/register', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ name, email, password }),
    });
    const data = await response.json();
    if (!response.ok) throw new Error(data.error || 'Unable to create your account.');
    if (!data.user) throw new Error('The server did not return a customer profile.');
    return data.user;
  };

  const logout = async () => {
    if (!isDemoMode) {
      const response = await apiFetch('/api/auth/logout', { method: 'POST' });
      if (!response.ok) {
        const data = await response.json().catch(() => ({}));
        throw new Error(data.error || `Unable to sign out (${response.status}).`);
      }
    } else if (user?.email) {
      upsertLoginLog(user.email, 'lastLogout', new Date().toISOString());
    }
    setUser(null);
    setIsLoggedIn(false);
    setSessionError('');
    localStorage.removeItem('rentify_user');
    sessionStorage.removeItem('rentify_user');
    localStorage.removeItem('rentify_token');
    localStorage.removeItem('rentify_access_token');
    localStorage.removeItem('rentify_refresh_token');
    sessionStorage.removeItem('rentify_token');
    sessionStorage.removeItem('rentify_access_token');
    sessionStorage.removeItem('rentify_refresh_token');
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

  const toggleFavorite = (id) => {
    setFavorites(prev => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      if (isDemoMode) localStorage.setItem('rentify_demo_favorites', JSON.stringify([...next]));
      return next;
    });
  };

  const addRental = (rental) => {
    const newRental = {
      ...rental,
      itemId: rental.item.id,
      item: rental.item.title,
      image: rental.image || rental.item.image,
      _start: rental.startDate,
      _end: rental.endDate,
      dayCount: calendarDaysBetween(rental.startDate, rental.endDate),
      startDate: parseCalendarDate(rental.startDate).toLocaleDateString('en-US', { month: 'short', day: 'numeric' }),
      endDate: parseCalendarDate(rental.endDate).toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' }),
      status: isDemoMode ? 'upcoming' : rental.status,
    };
    setRentals(prev => {
      const next = [newRental, ...prev];
      if (isDemoMode) {
        const demoRentals = next.filter(item => !Object.values(mockRentals).flat().some(sample => sample.id === item.id));
        localStorage.setItem('rentify_demo_rentals', JSON.stringify(demoRentals));
      }
      return next;
    });
  };

  const updateRental = (id, updates) => {
    setRentals(prev => {
      const next = prev.map(r => r.id === id ? { ...r, ...updates } : r);
      if (isDemoMode) {
        const demoRentals = next.filter(item => !Object.values(mockRentals).flat().some(sample => sample.id === item.id));
        localStorage.setItem('rentify_demo_rentals', JSON.stringify(demoRentals));
      }
      return next;
    });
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
      isLoggedIn, setIsLoggedIn, user, setUser, updateUser, login, register, logout, authLoading, items,
      catalogLoading, catalogError, rentalsLoading, rentalsError, sessionError,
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
