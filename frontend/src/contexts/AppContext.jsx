import { createContext, useCallback, useContext, useEffect, useState } from 'react';
import { mockItems, mockNotifications, mockRentals } from '../data/mockData';
import { apiFetch, isDemoMode } from '../lib/api';

const AppContext = createContext();

const getStoredUser = () => localStorage.getItem('rentify_user') || sessionStorage.getItem('rentify_user');

async function readApiResponse(response, fallback) {
  const data = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(data.error || data.detail || data.title || fallback);
  return data;
}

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

export function AppProvider({ children }) {
  const [isLoggedIn, setIsLoggedIn] = useState(() => Boolean(getStoredUser()));
  const [user, setUser] = useState(() => {
    const saved = getStoredUser();
    if (!saved) return null;
    const storedUser = JSON.parse(saved);
    return { ...storedUser, role: storedUser.role || 'Customer' };
  });
  const [favorites, setFavorites] = useState(readStoredFavorites);
  const [rentals, setRentals] = useState(() => [
    ...Object.values(mockRentals).flat(),
    ...readStoredRentals(),
  ]);
  const [notifications, setNotifications] = useState(isDemoMode ? mockNotifications : []);
  const [unreadMessageCount, setUnreadMessageCount] = useState(0);
  const [messageError, setMessageError] = useState('');
  const [items, setItems] = useState(mockItems);
  const [cart, setCart] = useState(readStoredCart);
  const [theme, setTheme] = useState(() => {
    const stored = localStorage.getItem('rentify_theme');
    if (stored === 'dark' || stored === 'light') return stored;
    // Match the pre-paint script in index.html: respect OS preference until the user picks one.
    return (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches) ? 'dark' : 'light';
  });

  useEffect(() => {
    apiFetch('/api/items')
      .then(response => response.ok ? response.json() : Promise.reject())
      .then(setItems)
      .catch(() => setItems(mockItems));
  }, []);

  const refreshUnreadMessageCount = useCallback(async () => {
    if (!isLoggedIn || isDemoMode) {
      setUnreadMessageCount(0);
      setMessageError('');
      return;
    }

    try {
      const response = await apiFetch('/api/messages/unread-count');
      const data = await response.json();
      if (!response.ok) throw new Error(data.error || 'Unable to load unread messages.');
      if (!Number.isInteger(data.unreadCount) || data.unreadCount < 0) {
        throw new Error('The unread message count response is invalid.');
      }
      setUnreadMessageCount(data.unreadCount);
      setMessageError('');
    } catch (error) {
      setMessageError(error.message || 'Unable to load unread messages.');
      console.error('Unable to refresh unread message count:', error);
    }
  }, [isLoggedIn]);

  useEffect(() => {
    if (!isLoggedIn || isDemoMode) {
      setUnreadMessageCount(0);
      setMessageError('');
      return undefined;
    }

    refreshUnreadMessageCount();
    const timer = window.setInterval(refreshUnreadMessageCount, 5000);
    const handleFocus = () => refreshUnreadMessageCount();
    window.addEventListener('focus', handleFocus);
    return () => {
      window.clearInterval(timer);
      window.removeEventListener('focus', handleFocus);
    };
  }, [isLoggedIn, user?.id, user?.role, refreshUnreadMessageCount]);

  useEffect(() => {
    if (!isLoggedIn || user?.role !== 'Owner' || isDemoMode) return undefined;

    const sendHeartbeat = async () => {
      try {
        const response = await apiFetch('/api/messages/presence', { method: 'POST' });
        await readApiResponse(response, 'Unable to update Owner presence.');
      } catch (error) {
        console.error('Unable to update Owner presence:', error);
      }
    };

    sendHeartbeat();
    const timer = window.setInterval(sendHeartbeat, 30000);
    return () => window.clearInterval(timer);
  }, [isLoggedIn, user?.id, user?.role]);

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
    const data = await readApiResponse(response, 'Unable to sign in.');
    const customer = { ...data.user, role: 'Customer' };
    setUser(customer);
    setIsLoggedIn(true);
    localStorage.removeItem('rentify_user');
    sessionStorage.removeItem('rentify_user');
    (remember ? localStorage : sessionStorage).setItem('rentify_user', JSON.stringify(customer));
    // Record last login time
    upsertLoginLog(customer.email, 'lastLogin', new Date().toISOString());
  };

  const loginOwner = async ({ email, password, remember = true }) => {
    if (isDemoMode) throw new Error('Owner messaging requires the connected API. Set VITE_DEMO_MODE=false.');
    const response = await apiFetch('/api/auth/owner/login', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password }),
    });
    const data = await readApiResponse(response, 'Unable to sign in to the Owner account.');
    const owner = {
      id: data.ownerId,
      name: data.fullName,
      email: data.email,
      role: 'Owner',
    };
    setUser(owner);
    setIsLoggedIn(true);
    localStorage.removeItem('rentify_user');
    sessionStorage.removeItem('rentify_user');
    (remember ? localStorage : sessionStorage).setItem('rentify_user', JSON.stringify(owner));
    upsertLoginLog(owner.email, 'lastLogin', new Date().toISOString());
  };

  const registerOwner = async ({ ownerId, email, password, bootstrapCode }) => {
    if (isDemoMode) throw new Error('Owner account setup requires the connected API. Set VITE_DEMO_MODE=false.');
    const response = await apiFetch('/api/auth/owner/register', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ ownerId, email, password, bootstrapCode }),
    });
    return readApiResponse(response, 'Unable to initialize the Owner account.');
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

  const register = async ({ name, email, password }) => {
    const response = await apiFetch('/api/auth/register', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ name, email, password }),
    });
    const data = await readApiResponse(response, 'Unable to create your account.');
    return data.user;
  };

  const logout = () => {
    if (isLoggedIn && !isDemoMode) {
      apiFetch('/api/auth/logout', { method: 'POST' })
        .then(response => readApiResponse(response, 'Unable to end the account session.'))
        .catch(error => console.error('Unable to end the account session:', error));
    }

    // Record last logout time before clearing user
    if (user?.email) {
      upsertLoginLog(user.email, 'lastLogout', new Date().toISOString());
    }
    setUser(null);
    setIsLoggedIn(false);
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
      item: rental.item.title,
      image: rental.item.image,
      startDate: new Date(rental.startDate).toLocaleDateString('en-US', { month: 'short', day: 'numeric' }),
      endDate: new Date(rental.endDate).toLocaleDateString('en-US', { month: 'short', day: 'numeric' }),
      status: 'upcoming',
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
      isLoggedIn, setIsLoggedIn, user, setUser, updateUser, login, loginOwner, registerOwner, register, logout, items,
      unreadMessageCount, messageError, refreshUnreadMessageCount,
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
