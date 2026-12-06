import './Rentals.css'
import { useState, useEffect, useCallback } from 'react'
import { Search, Filter, Plus, Eye } from 'lucide-react'
import { apiFetch } from '../../lib/api'

const STATUS_OPTIONS = ['All statuses', 'Pending', 'Approved', 'Rejected']

function statusClass(status) {
  const map = { Pending: 'pending', Approved: 'approved', Rejected: 'rejected' }
  return map[status] ?? 'pending'
}

export default function Rentals() {
  const [rows,          setRows]          = useState([])
  const [isLoading,     setIsLoading]     = useState(true)
  const [error,         setError]         = useState(null)
  const [searchTerm,    setSearchTerm]    = useState('')
  const [statusFilter,  setStatusFilter]  = useState('All statuses')
  const [showAddForm,   setShowAddForm]   = useState(false)
  const [selectedListing, setSelectedListing] = useState(null)
  const [newListing, setNewListing] = useState({ item: '', owner: '', price: '', status: 'Pending' })

  const fetchItems = useCallback(async () => {
    setIsLoading(true)
    setError(null)
    try {
      const response = await apiFetch('/api/admin/items')
      if (response.ok) {
        const items = await response.json()
        setRows(items.map(item => [
          item.id.toString(),
          item.title,
          item.owner,
          item.pricePeriod || '₱0/day',
          item.isActive ? (item.isFeatured ? 'Active' : 'Pending') : 'Rejected',
        ]))
      } else {
        const err = await response.json()
        setError(err.error || 'Failed to load listings')
        setRows([])
      }
    } catch (e) {
      setError(e.message || 'Failed to load listings')
      setRows([])
    } finally {
      setIsLoading(false)
    }
  }, [])

  useEffect(() => { fetchItems() }, [fetchItems])

  const filteredRows = rows.filter(row => {
    const q = searchTerm.toLowerCase()
    const matchesSearch = !q || row.slice(0, 3).some(v => v.toLowerCase().includes(q))
    const matchesStatus = statusFilter === 'All statuses' || row[4] === statusFilter
    return matchesSearch && matchesStatus
  })

  const handleAddListing = async e => {
    e.preventDefault()
    try {
      await apiFetch('/api/admin/items', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          title: newListing.item.trim(),
          owner: newListing.owner.trim(),
          price: newListing.price.trim(),
          pricePeriod: '/day',
          isFeatured: false,
          isActive: true,
        }),
      })
      await fetchItems()
    } catch (e) {
      setError(e.message || 'Failed to create listing')
      return
    }
    setNewListing({ item: '', owner: '', price: '', status: 'Pending' })
    setShowAddForm(false)
  }

  const handleUpdateStatus = newStatus => {
    setRows(prev => prev.map(row =>
      row[0] === selectedListing?.[0] ? [...row.slice(0, 4), newStatus] : row
    ))
    setSelectedListing(null)
  }

  return (
    <div className="rl-root">

      {/* ── Page header ── */}
      <div className="rl-page-header">
        <div>
          <h1 className="rl-page-title">Rental Listings</h1>
          <p className="rl-page-subtitle">Review and manage items listed for rent.</p>
        </div>
        <button className="rl-add-btn" onClick={() => setShowAddForm(true)}>
          <Plus size={15} />
          Add Listing
        </button>
      </div>

      {/* ── Add listing modal ── */}
      {showAddForm && (
        <div className="rentals-modal-overlay">
          <div className="rentals-form-panel">
            <h2>Add New Listing</h2>
            <form onSubmit={handleAddListing}>
              <label>Item Name</label>
              <input type="text" placeholder="Enter item name" value={newListing.item}
                onChange={e => setNewListing({ ...newListing, item: e.target.value })} required />
              <label>Owner Name</label>
              <input type="text" placeholder="Enter owner name" value={newListing.owner}
                onChange={e => setNewListing({ ...newListing, owner: e.target.value })} required />
              <label>Rental Price</label>
              <input type="text" placeholder="Example: ₱500/day" value={newListing.price}
                onChange={e => setNewListing({ ...newListing, price: e.target.value })} required />
              <label>Status</label>
              <select value={newListing.status}
                onChange={e => setNewListing({ ...newListing, status: e.target.value })}>
                <option>Pending</option>
                <option>Approved</option>
                <option>Rejected</option>
              </select>
              <div className="rentals-form-actions">
                <button type="submit" className="rentals-save-btn">Save Listing</button>
                <button type="button" className="rentals-cancel-btn" onClick={() => setShowAddForm(false)}>Cancel</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* ── Review modal ── */}
      {selectedListing && (
        <div className="rentals-modal-overlay">
          <div className="rentals-review-panel">
            <h2>Review Listing</h2>
            <p><strong>Listing ID:</strong> {selectedListing[0]}</p>
            <p><strong>Item:</strong> {selectedListing[1]}</p>
            <p><strong>Owner:</strong> {selectedListing[2]}</p>
            <p><strong>Rental Price:</strong> {selectedListing[3]}</p>
            <p><strong>Status:</strong> {selectedListing[4]}</p>
            <div className="rentals-review-actions">
              <button className="rentals-approve-btn" onClick={() => handleUpdateStatus('Approved')}>Approve</button>
              <button className="rentals-reject-btn"  onClick={() => handleUpdateStatus('Rejected')}>Reject</button>
              <button className="rentals-close-btn"   onClick={() => setSelectedListing(null)}>Close</button>
            </div>
          </div>
        </div>
      )}

      {error && <div className="auth-error" style={{ marginBottom: 16 }}>{error}</div>}

      {/* ── Listings table card ── */}
      <div className="rl-card">

        {/* Card header with toolbar */}
        <div className="rl-card-header">
          <div>
            <p className="rl-card-title">All Listings</p>
            <p className="rl-card-count">
              {isLoading ? 'Loading…' : `${filteredRows.length} listing${filteredRows.length !== 1 ? 's' : ''}`}
            </p>
          </div>

          <div className="rl-controls">
            <div className="rl-search-wrap">
              <Search size={15} className="rl-search-icon" />
              <input
                className="rl-search"
                type="text"
                placeholder="Search by item, owner, or ID…"
                value={searchTerm}
                onChange={e => setSearchTerm(e.target.value)}
              />
            </div>
            <div className="rl-filter-wrap">
              <Filter size={14} className="rl-filter-icon" />
              <select
                className="rl-filter-select"
                value={statusFilter}
                onChange={e => setStatusFilter(e.target.value)}
                aria-label="Filter by status"
              >
                {STATUS_OPTIONS.map(o => <option key={o}>{o}</option>)}
              </select>
            </div>
          </div>
        </div>

        {isLoading ? (
          <div className="rl-empty"><p>Loading listings…</p></div>
        ) : filteredRows.length === 0 ? (
          <div className="rl-empty"><p>No listings found.</p></div>
        ) : (
          <div className="rl-table-wrap">
            <table className="rl-table">
              <thead>
                <tr>
                  <th>ID</th>
                  <th>Item</th>
                  <th>Owner</th>
                  <th>Price</th>
                  <th>Status</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {filteredRows.map(row => (
                  <tr key={row[0]}>
                    <td><span className="rl-id">#{row[0]}</span></td>
                    <td className="rl-item">{row[1]}</td>
                    <td className="rl-owner">{row[2]}</td>
                    <td className="rl-price">{row[3]}</td>
                    <td>
                      <span className={`rl-status rl-status-${statusClass(row[4])}`}>
                        {row[4]}
                      </span>
                    </td>
                    <td>
                      <button className="rl-review-btn" onClick={() => setSelectedListing(row)}>
                        <Eye size={13} />
                        Review
                      </button>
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
