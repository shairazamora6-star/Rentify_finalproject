import { mockItems } from '../data/mockData'
import { resolveApiConfig } from './apiConfig'

const appConfig = resolveApiConfig({
  demoMode: true,
})
export const API_BASE_URL = appConfig.apiBaseUrl
export const isDemoMode = appConfig.demoMode

const demoUsersKey = 'rentify_demo_users'
const jsonResponse = (data, status = 200) => ({
  ok: status >= 200 && status < 300,
  status,
  json: async () => data,
})

function readStoredArray(key) {
  try {
    const value = JSON.parse(localStorage.getItem(key) || '[]')
    return Array.isArray(value) ? value : []
  } catch {
    return []
  }
}

function getDemoUser(email) {
  const normalizedEmail = email.trim().toLowerCase()
  return readStoredArray(demoUsersKey).find(user => user.email === normalizedEmail)
}

function getRecommendations(message) {
  const terms = message.toLowerCase().match(/[a-z0-9]+/g) || []
  const stopWords = new Set(['a', 'an', 'and', 'for', 'i', 'in', 'is', 'it', 'looking', 'need', 'of', 'or', 'rent', 'the', 'to', 'want', 'with'])
  const keywords = terms.filter(term => !stopWords.has(term))
  const budget = message.match(/(?:under|below|less than)\s*\$?(\d+)/i)
  const maxPrice = budget ? Number(budget[1]) : null
  const matches = mockItems
    .map(item => {
      const searchable = `${item.title} ${item.category} ${item.description}`.toLowerCase()
      return { item, score: keywords.reduce((total, term) => total + Number(searchable.includes(term)), 0) }
    })
    .filter(({ item, score }) => score > 0 && (maxPrice === null || item.price <= maxPrice))
    .sort((a, b) => b.score - a.score || Number(b.item.featured) - Number(a.item.featured))
    .slice(0, 3)
  const items = (matches.length ? matches.map(match => match.item) : mockItems
    .filter(item => maxPrice === null || item.price <= maxPrice)
    .sort((a, b) => Number(b.featured) - Number(a.featured))
    .slice(0, 3))

  return {
    reply: matches.length
      ? 'Here are a few listings that may fit what you need.'
      : 'I could not find an exact match, but these popular rentals may help.',
    items,
    external: false,
  }
}

async function mockApiFetch(url, options = {}) {
  const requestUrl = new URL(url, window.location.origin)
  const method = (options.method || 'GET').toUpperCase()
  let body = {}
  if (options.body) {
    try {
      body = JSON.parse(options.body)
    } catch {
      return jsonResponse({ error: 'Request body must be valid JSON' }, 400)
    }
  }

  if (requestUrl.pathname === '/api/items' && method === 'GET') {
    return jsonResponse(mockItems)
  }

  if (requestUrl.pathname === '/api/auth/register' && method === 'POST') {
    const name = (typeof body.fullName === 'string' ? body.fullName.trim() : '') || (typeof body.name === 'string' ? body.name.trim() : '')
    const email = typeof body.email === 'string' ? body.email.trim().toLowerCase() : ''
    if (!email || typeof body.password !== 'string' || !body.password) {
      return jsonResponse({ error: 'Email and password are required' }, 400)
    }
    if (getDemoUser(email)) {
      return jsonResponse({ error: 'An account with this email already exists' }, 409)
    }
    const user = {
      id: Date.now(),
      name,
      email,
      location: 'San Francisco, CA',
      avatar: name.split(/\s+/).map(part => part[0]).join('').slice(0, 2).toUpperCase(),
    }
    localStorage.setItem(demoUsersKey, JSON.stringify([...readStoredArray(demoUsersKey), user]))
    return jsonResponse({ user }, 201)
  }

  if (requestUrl.pathname === '/api/auth/login' && method === 'POST') {
    const email = typeof body.email === 'string' ? body.email.trim().toLowerCase() : ''
    const password = typeof body.password === 'string' ? body.password : ''
    
    // Accept ANY credentials in demo mode
    if (!email) {
      return jsonResponse({ error: 'Email is required' }, 400)
    }
    
    const user = getDemoUser(email) || {
      id: Date.now(),
      name: email.split('@')[0].replace(/[._-]+/g, ' '),
      email,
      location: 'San Francisco, CA',
      avatar: email.slice(0, 2).toUpperCase(),
    }
    return jsonResponse({ user })
  }

  if (requestUrl.pathname === '/api/auth/admin-login' && method === 'POST') {
    const email = typeof body.email === 'string' ? body.email.trim().toLowerCase() : ''
    if (!email) {
      return jsonResponse({ error: 'Email is required' }, 400)
    }
    return jsonResponse({
      Admin: {
        id: Date.now(),
        name: email.split('@')[0].replace(/[._-]+/g, ' '),
        email,
        role: 'admin',
      }
    })
  }

  if (requestUrl.pathname === '/api/auth/forgot-password' && method === 'POST') {
    return jsonResponse({ message: 'Demo mode: no reset email was sent.' })
  }

  if (requestUrl.pathname === '/api/auth/reset-password' && method === 'POST') {
    return jsonResponse({ message: 'Demo mode: the reset flow was previewed; no password was changed.' })
  }

  if (requestUrl.pathname === '/api/assistant/recommendations' && method === 'POST') {
    const message = typeof body.message === 'string' ? body.message.trim() : ''
    if (!message) return jsonResponse({ error: 'Tell us what you are looking to rent' }, 400)
    return jsonResponse(getRecommendations(message))
  }

  if (requestUrl.pathname === '/api/rentals' && method === 'POST') {
    const rentals = (Array.isArray(body.items) ? body.items : []).map((item, index) => ({
      id: Date.now() + index,
      itemId: item.itemId,
      startDate: item.startDate,
      endDate: item.endDate,
      status: 'submitted',
      paymentMethod: body.paymentMethod,
      total: 0,
    }))
    return jsonResponse({ rentals }, 201)
  }

  if (requestUrl.pathname === '/api/admin/bookings' && method === 'GET') {
    return jsonResponse([
      { id: 101, renterName: 'Dana Cruz', itemTitle: 'Canon EOS R5 Camera', startDate: '2026-12-05', endDate: '2026-12-08', status: 'active', paymentMethod: 'gcash', total: 135 },
      { id: 102, renterName: 'Miguel Santos', itemTitle: 'PlayStation 5 Console', startDate: '2026-12-06', endDate: '2026-12-10', status: 'submitted', paymentMethod: 'cod', total: 100 },
      { id: 103, renterName: 'Ana Reyes', itemTitle: 'DeWalt Drill Set', startDate: '2026-11-20', endDate: '2026-11-23', status: 'completed', paymentMethod: 'paymaya', total: 45 },
    ])
  }

  if (/^\/api\/admin\/bookings\/\d+\/status$/.test(requestUrl.pathname) && method === 'PATCH') {
    const id = Number(requestUrl.pathname.split('/')[4])
    return jsonResponse({ id, renterName: 'Dana Cruz', itemTitle: 'Canon EOS R5 Camera', startDate: '2026-12-05', endDate: '2026-12-08', status: body.status || 'submitted', paymentMethod: 'gcash', total: 135 })
  }

  if (requestUrl.pathname === '/api/admin/customers' && method === 'GET') {
    return jsonResponse([
      { id: 1, name: 'Dana Cruz', email: 'dana@example.com', status: 'active', createdAt: '2026-11-10T08:00:00Z' },
      { id: 2, name: 'Miguel Santos', email: 'miguel@example.com', status: 'active', createdAt: '2026-11-18T08:00:00Z' },
      { id: 3, name: 'Ana Reyes', email: 'ana@example.com', status: 'inactive', createdAt: '2026-10-22T08:00:00Z' },
    ])
  }

  if (/^\/api\/admin\/customers\/\d+\/status$/.test(requestUrl.pathname) && method === 'PATCH') {
    const id = Number(requestUrl.pathname.split('/')[4])
    return jsonResponse({ id, name: 'Dana Cruz', email: 'dana@example.com', status: body.status || 'active', createdAt: '2026-11-10T08:00:00Z' })
  }

  if (requestUrl.pathname === '/api/auth/csrf' && method === 'GET') {
    return jsonResponse({ token: 'frontend-only' })
  }

  if (requestUrl.pathname === '/api/admin/items' && method === 'GET') {
    return jsonResponse(mockItems.map(item => ({
      ...item,
      isActive: item.available !== false,
      isFeatured: item.featured === true,
    })))
  }

  if (requestUrl.pathname === '/api/admin/items' && method === 'POST') {
    const item = {
      id: Date.now(),
      title: body.title || 'New Listing',
      owner: body.owner || 'Sample Owner',
      price: body.price || '0',
      pricePeriod: body.pricePeriod || '/day',
      isFeatured: false,
      isActive: true,
    }
    return jsonResponse(item, 201)
  }

  if (requestUrl.pathname === '/api/messages' && method === 'GET') {
    return jsonResponse({
      conversations: [{
        id: 1,
        otherParticipantName: 'Rentify Owner',
        lastMessage: 'Thanks! The item is available.',
        unreadCount: 0,
        ownerOnline: true,
      }],
    })
  }

  if (requestUrl.pathname === '/api/messages/conversations' && method === 'POST') {
    return jsonResponse({ id: 1 })
  }

  if (/^\/api\/messages\/\d+$/.test(requestUrl.pathname)) {
    const conversationId = Number(requestUrl.pathname.split('/').pop())
    if (method === 'GET') {
      return jsonResponse({
        conversation: { id: conversationId, otherParticipantName: 'Rentify Owner', ownerOnline: true },
        messages: [
          { id: 1, sender: 'owner', text: 'Hello! How can I help?', createdAt: new Date().toISOString() },
          { id: 2, sender: 'customer', text: 'Is this item available?', createdAt: new Date().toISOString() },
          { id: 3, sender: 'owner', text: 'Thanks! The item is available.', createdAt: new Date().toISOString() },
        ],
      })
    }
    if (method === 'POST') {
      return jsonResponse({ ok: true })
    }
  }

  return jsonResponse({ error: 'This action is not available in frontend demo mode.' }, 501)
}

export async function apiFetch(url, options = {}) {
  return mockApiFetch(url, options)
}
