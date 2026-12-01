export const API_BASE_URL =
  (import.meta.env?.VITE_API_BASE_URL || 'http://localhost:5089').replace(/\/$/, '')

export function getStoredToken() {
  return localStorage.getItem('rentify_token')
    || sessionStorage.getItem('rentify_token')
    || null
}

export function storeAuthSession({ token, user }, remember = true) {
  const storage = remember ? localStorage : sessionStorage
  const otherStorage = remember ? sessionStorage : localStorage
  otherStorage.removeItem('rentify_token')
  otherStorage.removeItem('rentify_user')
  storage.setItem('rentify_token', token)
  storage.setItem('rentify_user', JSON.stringify(user))
}

export function clearAuthSession() {
  for (const storage of [localStorage, sessionStorage]) {
    storage.removeItem('rentify_token')
    storage.removeItem('rentify_user')
  }
}

export function apiFetch(path, options = {}) {
  const token = getStoredToken()
  const headers = new Headers(options.headers || {})
  if (options.body && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }
  if (token) {
    headers.set('Authorization', `Bearer ${token}`)
  }
  const url = /^https?:\/\//i.test(path)
    ? path
    : `${API_BASE_URL}${path.startsWith('/') ? path : `/${path}`}`
  return fetch(url, { ...options, headers })
}

async function responseJson(response) {
  const data = await response.json().catch(() => ({}))
  if (!response.ok) {
    throw new Error(data.message || data.error || `Request failed (${response.status}).`)
  }
  return data
}

export const rentifyApi = {
  auth: {
    register: async ({ fullName, email, password }) =>
      responseJson(await apiFetch('/api/auth/register', {
        method: 'POST',
        body: JSON.stringify({ fullName, email, password }),
      })),
    login: async ({ email, password }) =>
      responseJson(await apiFetch('/api/auth/login', {
        method: 'POST',
        body: JSON.stringify({ email, password }),
      })),
    me: async () => responseJson(await apiFetch('/api/auth/me')),
  },
  profile: {
    get: async () => responseJson(await apiFetch('/api/users/profile')),
    update: async profile =>
      responseJson(await apiFetch('/api/users/profile', {
        method: 'PUT',
        body: JSON.stringify(profile),
      })),
  },
  listings: {
    list: async ({ category, search, location } = {}) => {
      const params = new URLSearchParams()
      if (category && category !== 'all') params.set('category', category)
      if (search) params.set('search', search)
      if (location) params.set('location', location)
      const suffix = params.size ? `?${params}` : ''
      return responseJson(await apiFetch(`/api/listings/${suffix}`))
    },
    get: async id => responseJson(await apiFetch(`/api/listings/${id}`)),
  },
  favorites: {
    list: async () => responseJson(await apiFetch('/api/favorites')),
    add: async id => {
      const response = await apiFetch(`/api/favorites/${id}`, { method: 'POST' })
      if (!response.ok) throw new Error('Could not add favorite.')
      return true
    },
    remove: async id => {
      const response = await apiFetch(`/api/favorites/${id}`, { method: 'DELETE' })
      if (!response.ok) throw new Error('Could not remove favorite.')
      return true
    },
  },
  rentals: {
    list: async () => responseJson(await apiFetch('/api/rentals/my')),
    create: async ({ paymentMethod, items }) =>
      responseJson(await apiFetch('/api/rentals', {
        method: 'POST',
        body: JSON.stringify({ paymentMethod, items }),
      })),
    cancel: async (id, reason) =>
      responseJson(await apiFetch(`/api/rentals/${id}/cancel`, {
        method: 'POST',
        body: JSON.stringify({ reason }),
      })),
  },
}
