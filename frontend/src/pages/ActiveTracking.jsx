import { useState, useEffect, useCallback } from 'react'
import { MapPin, Package, Clock, CheckCircle, Search, RefreshCw, Filter } from 'lucide-react'
import { apiFetch } from '../lib/api'
import './ActiveTracking.css'

function formatDate(dateStr) {
  if (!dateStr) return ''
  return new Date(dateStr).toLocaleDateString('en-PH', { month: 'short', day: 'numeric', year: 'numeric' })
}

function toTrackingStatus(booking) {
  if (booking.status === 'completed' || booking.status === 'cancelled') return 'Completed'
  const today = new Date()
  const end   = new Date(booking.endDate)
  const diffDays = Math.ceil((end - today) / (1000 * 60 * 60 * 24))
  if (booking.status === 'active') return diffDays <= 2 ? 'Due Soon' : 'Ongoing'
  return 'Ongoing'
}

export default function ActiveTracking() {
  const [trackingData, setTrackingData] = useState([])
  const [loading, setLoading]           = useState(true)
  const [error, setError]               = useState('')
  const [searchTerm, setSearchTerm]     = useState('')
  const [activeFilter, setActiveFilter] = useState('All')

  const fetchBookings = useCallback(async () => {
    setLoading(true)
    setError('')
    try {
      const res = await apiFetch('/api/admin/bookings')
      if (!res.ok) throw new Error('Failed to load bookings')
      const data = await res.json()
      const active = data.filter(b => b.status !== 'cancelled')
      setTrackingData(active.map(b => ({
        id:        b.id,
        customer:  b.renterName,
        item:      b.itemTitle,
        startDate: formatDate(b.startDate),
        endDate:   formatDate(b.endDate),
        status:    toTrackingStatus(b),
      })))
    } catch (err) {
      setError(err.message)
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => { fetchBookings() }, [fetchBookings])

  const filteredData = trackingData.filter(rental => {
    const matchesSearch =
      rental.customer.toLowerCase().includes(searchTerm.toLowerCase()) ||
      rental.item.toLowerCase().includes(searchTerm.toLowerCase())
    const matchesFilter = activeFilter === 'All' || rental.status === activeFilter
    return matchesSearch && matchesFilter
  })

  const ongoingCount   = trackingData.filter(r => r.status === 'Ongoing').length
  const dueSoonCount   = trackingData.filter(r => r.status === 'Due Soon').length
  const completedCount = trackingData.filter(r => r.status === 'Completed').length

  return (
    <div className="at-root">

      {/* ── Page header ── */}
      <div className="at-page-header">
        <div>
          <h1 className="at-page-title">Active Tracking</h1>
          <p className="at-page-subtitle">Monitor rental activities and track item return schedules.</p>
        </div>
        <button className="at-refresh-btn" onClick={fetchBookings} aria-label="Refresh">
          <RefreshCw size={15} />
          Refresh
        </button>
      </div>

      {/* ── Summary cards ── */}
      <div className="at-summary">
        <div className="at-summary-card at-card-ongoing">
          <div className="at-summary-icon at-icon-ongoing">
            <MapPin size={22} />
          </div>
          <div className="at-summary-body">
            <p className="at-summary-label">Ongoing Rentals</p>
            <h2 className="at-summary-value">{ongoingCount}</h2>
          </div>
        </div>

        <div className="at-summary-card at-card-due">
          <div className="at-summary-icon at-icon-due">
            <Clock size={22} />
          </div>
          <div className="at-summary-body">
            <p className="at-summary-label">Due Soon</p>
            <h2 className="at-summary-value">{dueSoonCount}</h2>
          </div>
        </div>

        <div className="at-summary-card at-card-completed">
          <div className="at-summary-icon at-icon-completed">
            <CheckCircle size={22} />
          </div>
          <div className="at-summary-body">
            <p className="at-summary-label">Completed Rentals</p>
            <h2 className="at-summary-value">{completedCount}</h2>
          </div>
        </div>
      </div>

      {/* ── Rental Activities card ── */}
      <div className="at-card">

        <div className="at-card-header">
          <div>
            <p className="at-card-title">Rental Activities</p>
            <p className="at-card-count">
              {loading ? 'Loading…' : `${filteredData.length} record${filteredData.length !== 1 ? 's' : ''}`}
            </p>
          </div>

          {/* Search + filter controls */}
          <div className="at-controls">
            <div className="at-search-wrap">
              <Search size={15} className="at-search-icon" />
              <input
                className="at-search"
                type="text"
                placeholder="Search customer or item…"
                value={searchTerm}
                onChange={e => setSearchTerm(e.target.value)}
              />
            </div>

            <div className="at-filter-wrap">
              <Filter size={14} className="at-filter-icon" />
              <select
                className="at-filter-select"
                value={activeFilter}
                onChange={e => setActiveFilter(e.target.value)}
                aria-label="Filter by status"
              >
                <option value="All">All Status</option>
                <option value="Ongoing">Ongoing</option>
                <option value="Due Soon">Due Soon</option>
                <option value="Completed">Completed</option>
              </select>
            </div>
          </div>
        </div>

        {error && <div className="auth-error" style={{ margin: '12px 20px 0' }}>{error}</div>}

        {loading ? (
          <div className="at-empty"><p>Loading rental activities…</p></div>
        ) : filteredData.length === 0 ? (
          <div className="at-empty"><p>No rental activities found.</p></div>
        ) : (
          <div className="at-table-wrap">
            <table className="at-table">
              <thead>
                <tr>
                  <th>Customer</th>
                  <th>Rental Item</th>
                  <th>Start Date</th>
                  <th>Return Date</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {filteredData.map(rental => (
                  <tr key={rental.id}>
                    <td className="at-customer">{rental.customer}</td>
                    <td className="at-item">
                      <Package size={14} className="at-item-icon" />
                      {rental.item}
                    </td>
                    <td className="at-date">{rental.startDate}</td>
                    <td className="at-date">{rental.endDate}</td>
                    <td>
                      <span className={`at-status at-status-${rental.status.toLowerCase().replace(' ', '-')}`}>
                        {rental.status}
                      </span>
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
