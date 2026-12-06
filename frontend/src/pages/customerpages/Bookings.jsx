import { useState, useEffect, useCallback } from 'react'
import { Search, Filter } from 'lucide-react'
import { apiFetch } from '../../lib/api'
import './Bookings.css'

function formatDate(dateStr) {
  if (!dateStr) return ''
  return new Date(dateStr).toLocaleDateString('en-PH', { month: 'short', day: 'numeric', year: 'numeric' })
}

function statusLabel(status) {
  const map = {
    submitted:    'Pending',
    under_review: 'Under Review',
    ready:        'Ready',
    active:       'Confirmed',
    completed:    'Completed',
    cancelled:    'Cancelled',
  }
  return map[status] ?? status
}

function statusClass(status) {
  const map = {
    submitted:    'pending',
    under_review: 'pending',
    ready:        'approved',
    active:       'confirmed',
    completed:    'completed',
    cancelled:    'cancelled',
  }
  return map[status] ?? status
}

export default function Bookings() {
  const [bookings, setBookings] = useState([])
  const [loading, setLoading]   = useState(true)
  const [error, setError]       = useState('')
  const [search, setSearch]     = useState('')
  const [statusFilter, setStatusFilter] = useState('all')

  const fetchBookings = useCallback(async () => {
    setLoading(true)
    setError('')
    try {
      const res = await apiFetch('/api/admin/bookings')
      if (!res.ok) throw new Error('Failed to load bookings')
      setBookings(await res.json())
    } catch (err) {
      setError(err.message)
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => { fetchBookings() }, [fetchBookings])

  const filtered = bookings.filter(b => {
    // Status filter
    if (statusFilter === 'confirmed' && b.status !== 'active')       return false
    if (statusFilter === 'pending'   && b.status !== 'submitted' && b.status !== 'under_review') return false
    if (statusFilter === 'completed' && b.status !== 'completed')    return false
    if (statusFilter === 'cancelled' && b.status !== 'cancelled')    return false
    if (statusFilter === 'extend'    && !b.extensionStatus && !b.extensionPending) return false

    // Text search
    const q = search.toLowerCase()
    return !q ||
      b.renterName?.toLowerCase().includes(q) ||
      b.itemTitle?.toLowerCase().includes(q) ||
      String(b.id).includes(q)
  })

  return (
    <div className="bk-root">

      {/* ── Page header — same design as Rental Requests ── */}
      <div className="bk-page-header">
        <div>
          <h1 className="bk-page-title">Bookings</h1>
          <p className="bk-page-subtitle">Track and manage rental transactions.</p>
        </div>
      </div>

      {error && <div className="auth-error" style={{ marginBottom: 16 }}>{error}</div>}

      {/* ── Bookings table card ── */}
      <div className="bk-card">

        <div className="bk-card-header">
          <div>
            <p className="bk-card-title">All Bookings</p>
            <p className="bk-card-count">
              {loading ? 'Loading…' : `${filtered.length} booking${filtered.length !== 1 ? 's' : ''}`}
            </p>
          </div>

          <div className="bk-controls">
            <div className="bk-search-wrap">
              <Search size={15} className="bk-search-icon" />
              <input
                className="bk-search"
                placeholder="Search by renter, item, or ID…"
                value={search}
                onChange={e => setSearch(e.target.value)}
              />
            </div>

            <div className="bk-filter-wrap">
              <Filter size={14} className="bk-filter-icon" />
              <select
                className="bk-filter-select"
                value={statusFilter}
                onChange={e => setStatusFilter(e.target.value)}
                aria-label="Filter by status"
              >
                <option value="all">All</option>
                <option value="confirmed">Confirmed</option>
                <option value="pending">Pending</option>
                <option value="completed">Completed</option>
                <option value="cancelled">Cancelled</option>
                <option value="extend">Extend</option>
              </select>
            </div>
          </div>
        </div>

        {loading ? (
          <div className="bk-empty">
            <p>Loading bookings…</p>
          </div>
        ) : filtered.length === 0 ? (
          <div className="bk-empty">
            <p>No bookings found.</p>
          </div>
        ) : (
          <div className="bk-table-wrap">
            <table className="bk-table">
              <thead>
                <tr>
                  <th>Booking ID</th>
                  <th>Renter</th>
                  <th>Item</th>
                  <th>Start Date</th>
                  <th>Status</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {filtered.map(b => (
                  <tr key={b.id}>
                    <td>
                      <span className="bk-id">BK{String(b.id).padStart(3, '0')}</span>
                    </td>
                    <td className="bk-renter">{b.renterName}</td>
                    <td>
                      <span className="bk-item" title={b.itemTitle}>{b.itemTitle}</span>
                    </td>
                    <td className="bk-date">{formatDate(b.startDate)}</td>
                    <td>
                      <span className={`bk-status bk-status-${statusClass(b.status)}`}>
                        {statusLabel(b.status)}
                      </span>
                    </td>
                    <td>
                      <button className="bk-details-btn">Details</button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

      </div>
    </div>
  )
}
