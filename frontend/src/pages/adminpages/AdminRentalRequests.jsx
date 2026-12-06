import { useState, useMemo, useEffect, useCallback } from 'react'
import {
  Search,
  Calendar,
  Clock,
  CheckCircle2,
  XCircle,
  Package,
  Tag,
  User,
  RefreshCw,
  ChevronDown,
} from 'lucide-react'
import { apiFetch } from '../../lib/api'
import { activateDueExtensionRequests, reviewExtensionRequest } from '../../lib/extensionRequests'
import { useApp } from '../../contexts/AppContext'
import './AdminRentalRequests.css'

// Map DB status → UI tab
function toTab(status) {
  if (status === 'submitted' || status === 'under_review') return 'pending'
  if (status === 'ready' || status === 'active' || status === 'completed') return 'accepted'
  if (status === 'cancelled') return 'declined'
  return 'pending'
}

function formatPHP(n) {
  return '₱' + Number(n).toLocaleString()
}

function formatDate(dateStr) {
  if (!dateStr) return ''
  return new Date(dateStr).toLocaleDateString('en-PH', { month: 'short', day: 'numeric', year: 'numeric' })
}

function formatShortDate(dateStr) {
  return new Date(`${dateStr}T00:00:00`).toLocaleDateString('en-US', { month: 'short', day: 'numeric' })
}

function initials(name) {
  return (name || '').split(' ').map(n => n[0]).join('').slice(0, 2).toUpperCase()
}

export default function AdminRentalRequests() {
  const { rentals, updateRental, addNotification } = useApp()
  const [activeTab, setActiveTab] = useState('pending')
  const [search, setSearch]       = useState('')
  const [bookings, setBookings]   = useState([])
  const [loading, setLoading]     = useState(true)
  const [error, setError]         = useState('')
  const [updating, setUpdating]   = useState(null)
  const [refundRequests, setRefundRequests] = useState([])
  const [refundLoading, setRefundLoading] = useState(true)
  const [refundError, setRefundError] = useState('')
  const [updatingRefund, setUpdatingRefund] = useState(null)
  const [extensionRequests, setExtensionRequests] = useState([])
  const [extensionLoading, setExtensionLoading] = useState(true)
  const [extensionError, setExtensionError] = useState('')
  const [updatingExtension, setUpdatingExtension] = useState(null)

  // Independent collapse state for each panel — all expanded by default
  const [rentalOpen,    setRentalOpen]    = useState(true)
  const [refundOpen,    setRefundOpen]    = useState(true)
  const [extensionOpen, setExtensionOpen] = useState(true)

  // Per-card collapse state for individual rental request cards
  const [openCards, setOpenCards] = useState({})
  const toggleCard = id => setOpenCards(prev => ({ ...prev, [id]: prev[id] === false ? true : false }))
  const isCardOpen = id => openCards[id] !== false // default open

  // Tab state for Refund and Extension panels
  const [refundTab,    setRefundTab]    = useState('pending')
  const [extensionTab, setExtensionTab] = useState('submitted')

  const fetchBookings = useCallback(async () => {
    setLoading(true)
    setError('')
    try {
      const res = await apiFetch('/api/admin/bookings')
      if (!res.ok) throw new Error('Failed to load bookings')
      setBookings(await res.json())
    } catch (err) {
      setError(err.message || 'Could not load bookings')
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => { fetchBookings() }, [fetchBookings])

  const fetchRefundRequests = useCallback(async () => {
    setRefundLoading(true)
    setRefundError('')
    try {
      const response = await apiFetch('/api/admin/refund-requests')
      const data = await response.json()
      if (!response.ok) throw new Error(data.error || 'Failed to load refund requests')
      if (!Array.isArray(data)) throw new Error('Refund request data is invalid')
      setRefundRequests(data)
    } catch (err) {
      setRefundError(err.message || 'Could not load refund requests')
    } finally {
      setRefundLoading(false)
    }
  }, [])

  useEffect(() => { fetchRefundRequests() }, [fetchRefundRequests])

  const fetchExtensionRequests = useCallback(() => {
    setExtensionLoading(true)
    setExtensionError('')
    try {
      setExtensionRequests(activateDueExtensionRequests())
    } catch (err) {
      setExtensionError(err.message || 'Could not load extension requests')
    } finally {
      setExtensionLoading(false)
    }
  }, [])

  useEffect(() => { fetchExtensionRequests() }, [fetchExtensionRequests])
  useEffect(() => {
    const handleStorage = event => {
      if (event.key === 'rentify_demo_extension_requests') fetchExtensionRequests()
    }
    window.addEventListener('storage', handleStorage)
    return () => window.removeEventListener('storage', handleStorage)
  }, [fetchExtensionRequests])

  function updateExtensionStatus(request, status) {
    setUpdatingExtension(request.id)
    setExtensionError('')
    try {
      const updatedRequest = reviewExtensionRequest(request.id, status)
      setExtensionRequests(previous => previous.map(item => item.id === updatedRequest.id ? updatedRequest : item))
      addNotification({
        type: status === 'ready'
          ? 'extension_approved'
          : status === 'rejected'
            ? 'extension_rejected'
            : 'extension_under_review',
        customerId: updatedRequest.customerId,
        title: updatedRequest.customerNotification.title,
        message: updatedRequest.customerNotification.message,
      })
      const rental = rentals.find(item => String(item.id) === String(updatedRequest.rentalId))
      if (status === 'ready') {
        if (rental) {
          updateRental(rental.id, {
            endDate: formatShortDate(updatedRequest.requestedEndDate),
            extendedEndDate: updatedRequest.requestedEndDate,
            extensionStatus: 'ready',
            extensionPending: false,
            extended: true,
          })
        }
      } else if (status === 'rejected') {
        if (rental) updateRental(rental.id, { extensionStatus: 'rejected', extensionPending: false })
      } else if (rental) {
        updateRental(rental.id, { extensionStatus: 'under_review', extensionPending: true })
      }
    } catch (err) {
      setExtensionError(err.message || 'Unable to update extension request')
    } finally {
      setUpdatingExtension(null)
    }
  }

  async function updateStatus(id, newStatus) {
    setUpdating(id)
    try {
      const csrf = await apiFetch('/api/auth/csrf')
      const { token } = await csrf.json()
      const res = await apiFetch(`/api/admin/bookings/${id}/status`, {
        method: 'PATCH',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ status: newStatus }),
      })
      if (!res.ok) throw new Error('Update failed')
      const updated = await res.json()
      setBookings(prev => prev.map(b => b.id === id ? updated : b))
    } catch (err) {
      setError(err.message)
    } finally {
      setUpdating(null)
    }
  }

  async function updateRefundStatus(id, status) {
    setUpdatingRefund(id)
    setRefundError('')
    try {
      const csrf = await apiFetch('/api/auth/csrf')
      const { token } = await csrf.json()
      const response = await apiFetch(`/api/admin/refund-requests/${encodeURIComponent(id)}/status`, {
        method: 'PATCH',
        headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
        body: JSON.stringify({ status }),
      })
      const data = await response.json()
      if (!response.ok) throw new Error(data.error || 'Unable to update refund request')
      setRefundRequests(previous => previous.map(request => request.id === id ? data : request))
    } catch (err) {
      setRefundError(err.message || 'Unable to update refund request')
    } finally {
      setUpdatingRefund(null)
    }
  }

  const filtered = useMemo(() => bookings.filter(b => {
    if (toTab(b.status) !== activeTab) return false
    const q = search.toLowerCase()
    return !q ||
      b.renterName?.toLowerCase().includes(q) ||
      b.itemTitle?.toLowerCase().includes(q) ||
      b.paymentMethod?.toLowerCase().includes(q)
  }), [bookings, activeTab, search])

  const counts = {
    pending:  bookings.filter(b => toTab(b.status) === 'pending').length,
    accepted: bookings.filter(b => toTab(b.status) === 'accepted').length,
    declined: bookings.filter(b => toTab(b.status) === 'declined').length,
  }

  const refundCounts = {
    pending:  refundRequests.filter(r => r.status === 'pending').length,
    approved: refundRequests.filter(r => r.status === 'approved').length,
    rejected: refundRequests.filter(r => r.status === 'rejected').length,
  }
  const filteredRefunds = refundRequests.filter(r =>
    refundTab === 'pending'  ? r.status === 'pending'  :
    refundTab === 'approved' ? r.status === 'approved' :
    r.status === 'rejected'
  )

  const extensionCounts = {
    submitted:    extensionRequests.filter(r => r.status === 'submitted').length,
    under_review: extensionRequests.filter(r => r.status === 'under_review').length,
    resolved:     extensionRequests.filter(r => r.status === 'ready' || r.status === 'active' || r.status === 'rejected').length,
  }
  const filteredExtensions = extensionRequests.filter(r =>
    extensionTab === 'submitted'    ? r.status === 'submitted' :
    extensionTab === 'under_review' ? r.status === 'under_review' :
    r.status === 'ready' || r.status === 'active' || r.status === 'rejected'
  )

  return (
    <div className="rr-root">

      {/* Page Header */}
      <div className="rr-page-header">
        <div>
          <h1 className="rr-page-title">Rental Requests</h1>
          <p className="rr-page-subtitle">Review and manage incoming rental requests from customers.</p>
        </div>
        <div className="rr-header-controls">
          <div className="rr-search-wrap">
            <Search size={15} className="rr-search-icon" />
            <input
              className="rr-search"
              placeholder="Search by customer, item, or payment…"
              value={search}
              onChange={e => setSearch(e.target.value)}
            />
          </div>
          <button className="rr-filter-btn" onClick={fetchBookings}>
            <RefreshCw size={15} />
            Refresh
          </button>
        </div>
      </div>

      {/* Three management panels — side by side */}
      <div className="rr-panels-grid">

        {/* ── Rental Requests Management ── */}
        <div className="rr-main-card">
          <div className="rr-card-header">
            <div>
              <h2 className="rr-card-title">Rental Requests Management</h2>
              <p className="rr-card-subtitle">Review customer requests and take action.</p>
            </div>
          </div>

          <div className={`rr-collapsible ${rentalOpen ? 'rr-collapsible-open' : ''}`}>
            {/* Tabs — centered, evenly spaced */}
            <div className="rr-tabs-bar rr-tabs-centered">
              {[
                { key: 'pending',  label: 'Pending',  color: 'orange', count: counts.pending  },
                { key: 'accepted', label: 'Accepted', color: 'green',  count: counts.accepted },
                { key: 'declined', label: 'Declined', color: 'red',    count: counts.declined },
              ].map((t, i, arr) => (
                <button
                  key={t.key}
                  className={`rr-tab ${activeTab === t.key ? 'rr-tab-active' : ''}`}
                  onClick={() => setActiveTab(t.key)}
                  data-color={t.color}
                >
                  {t.label}
                  <span className={`rr-tab-count rr-tc-${t.color}`}>{t.count}</span>
                  {i < arr.length - 1 && <span className="rr-tab-sep" aria-hidden="true" />}
                </button>
              ))}
            </div>

            {error && <div className="auth-error" style={{ margin: '12px 20px' }}>{error}</div>}

            {loading ? (
              <div className="rr-empty"><Clock size={28} color="#CBD5E1" /><p>Loading bookings…</p></div>
            ) : (
              <div className="rr-list">
                {filtered.length === 0 ? (
                  <div className="rr-empty">
                    <CheckCircle2 size={36} color="#CBD5E1" />
                    <p>No {activeTab} requests</p>
                  </div>
                ) : filtered.map(b => (
                  <div key={b.id} className="rr-request-card">

                    {/* Always-visible top row */}
                    <div className="rr-item-top">
                      <div className="rr-customer">
                        <span className="rr-avatar" style={{ background: '#6366F1' }}>
                          {initials(b.renterName)}
                        </span>
                        <div className="rr-customer-info">
                          <p className="rr-customer-name">{b.renterName}</p>
                          <p className="rr-item-name">{b.itemTitle}</p>
                        </div>
                      </div>

                      {/* Price + chevron on same row; status badge below */}
                      <div className="rr-meta-right">
                        <div className="rr-price-row">
                          <span className="rr-price">{formatPHP(b.total)}</span>
                          <button
                            className="rr-collapse-btn rr-card-collapse-btn"
                            onClick={() => toggleCard(b.id)}
                            aria-expanded={isCardOpen(b.id)}
                            aria-label={isCardOpen(b.id) ? 'Collapse details' : 'Expand details'}
                          >
                            <ChevronDown size={15} className={isCardOpen(b.id) ? 'rr-chevron-up' : 'rr-chevron-down'} />
                          </button>
                        </div>
                        <span className={`rr-status-badge rr-status-${toTab(b.status)}`}>
                          {b.status.replace(/_/g, ' ')}
                        </span>
                      </div>
                    </div>

                    {/* Collapsible details body */}
                    <div className={`rr-collapsible ${isCardOpen(b.id) ? 'rr-collapsible-open' : ''}`}>
                      <div>
                        <div className="rr-chips">
                          <span className="rr-chip rr-chip-blue"><Calendar size={12} />{formatDate(b.startDate)} – {formatDate(b.endDate)}</span>
                          <span className="rr-chip rr-chip-blue"><Tag size={12} />{b.paymentMethod?.toUpperCase()}</span>
                          <span className="rr-chip rr-chip-blue"><User size={12} />{b.renterEmail}</span>
                        </div>
                        {toTab(b.status) === 'pending' && (
                          <div className="rr-actions">
                            <button className="rr-btn-decline" disabled={updating === b.id} onClick={() => updateStatus(b.id, 'cancelled')}><XCircle size={14} /> Decline</button>
                            <button className="rr-btn-approve" disabled={updating === b.id} onClick={() => updateStatus(b.id, 'active')}><CheckCircle2 size={14} />{updating === b.id ? 'Updating…' : 'Approve'}</button>
                          </div>
                        )}
                        {toTab(b.status) === 'accepted' && (
                          <div className="rr-actions"><span className="rr-accepted-note"><CheckCircle2 size={14} color="#059669" /> Booking confirmed</span></div>
                        )}
                        {toTab(b.status) === 'declined' && (
                          <div className="rr-actions"><span className="rr-declined-note"><XCircle size={14} color="#DC2626" /> Request declined</span></div>
                        )}
                      </div>
                    </div>

                  </div>
                ))}
              </div>
            )}
          </div>
        </div>

        {/* ── Refund Requests ── */}
        <section className="rr-main-card" aria-label="Refund requests for admin review">
          <div className="rr-card-header">
            <div>
              <h2 className="rr-card-title">Refund Requests</h2>
              <p className="rr-card-subtitle">Review customer requests for cancelled rentals.</p>
            </div>
          </div>

          <div className={`rr-collapsible ${refundOpen ? 'rr-collapsible-open' : ''}`}>
            {/* Tabs — centered */}
            <div className="rr-tabs-bar rr-tabs-centered">
              {[
                { key: 'pending',  label: 'Pending',  color: 'orange', count: refundCounts.pending  },
                { key: 'approved', label: 'Approved', color: 'green',  count: refundCounts.approved },
                { key: 'rejected', label: 'Declined', color: 'red',    count: refundCounts.rejected },
              ].map((t, i, arr) => (
                <button
                  key={t.key}
                  className={`rr-tab ${refundTab === t.key ? 'rr-tab-active' : ''}`}
                  onClick={() => setRefundTab(t.key)}
                  data-color={t.color}
                >
                  {t.label}
                  <span className={`rr-tab-count rr-tc-${t.color}`}>{t.count}</span>
                  {i < arr.length - 1 && <span className="rr-tab-sep" aria-hidden="true" />}
                </button>
              ))}
            </div>

            {refundError && <div className="auth-error" style={{ margin: '12px 20px' }} role="alert">{refundError}</div>}
            {refundLoading ? (
              <div className="rr-empty"><Clock size={28} color="#CBD5E1" /><p>Loading refund requests…</p></div>
            ) : filteredRefunds.length === 0 ? (
              <div className="rr-empty"><CheckCircle2 size={36} color="#CBD5E1" /><p>No {refundTab} refund requests</p></div>
            ) : (
              <div className="rr-list">
                {filteredRefunds.map(request => (
                  <article className="rr-request-card rr-refund-request-card" key={request.id}>

                    {/* Always-visible top row */}
                    <div className="rr-item-top">
                      <div className="rr-customer">
                        <span className="rr-avatar" style={{ background: '#2563EB' }}>
                          {initials(request.customerName || request.customerEmail || 'Customer')}
                        </span>
                        <div className="rr-customer-info">
                          <p className="rr-customer-name">{request.customerName || `Customer ${request.customerId}`}</p>
                          <p className="rr-item-name">{request.productName}</p>
                        </div>
                      </div>

                      {/* Price + chevron on same row; status badge below */}
                      <div className="rr-meta-right">
                        <div className="rr-price-row">
                          <span className="rr-price">{formatPHP(request.amount)}</span>
                          <button
                            className="rr-collapse-btn rr-card-collapse-btn"
                            onClick={() => toggleCard(request.id)}
                            aria-expanded={isCardOpen(request.id)}
                            aria-label={isCardOpen(request.id) ? 'Collapse details' : 'Expand details'}
                          >
                            <ChevronDown size={15} className={isCardOpen(request.id) ? 'rr-chevron-up' : 'rr-chevron-down'} />
                          </button>
                        </div>
                        <span className={`rr-status-badge rr-refund-status--${request.status}`}>
                          {request.status.charAt(0).toUpperCase() + request.status.slice(1)}
                        </span>
                      </div>
                    </div>

                    {/* Collapsible details body */}
                    <div className={`rr-collapsible ${isCardOpen(request.id) ? 'rr-collapsible-open' : ''}`}>
                      <div>
                        <div className="rr-refund-details">
                          <p><strong>Rental ID:</strong> {request.rentalId}</p>
                          {request.customerEmail && <p><strong>Customer:</strong> {request.customerEmail}</p>}
                          <p><strong>Phone:</strong> {request.phoneNumber}</p>
                          <p><strong>Reason:</strong> {request.reason}</p>
                          <p><strong>Submitted:</strong> {formatDate(request.createdAt)}</p>
                        </div>
                        {request.status === 'pending' ? (
                          <div className="rr-actions">
                            <button className="rr-btn-decline" disabled={updatingRefund === request.id} onClick={() => updateRefundStatus(request.id, 'rejected')}><XCircle size={14} /> Reject</button>
                            <button className="rr-btn-approve" disabled={updatingRefund === request.id} onClick={() => updateRefundStatus(request.id, 'approved')}><CheckCircle2 size={14} />{updatingRefund === request.id ? 'Updating…' : 'Approve Request'}</button>
                          </div>
                        ) : (
                          <p className="rr-refund-reviewed-note">
                            {request.status === 'approved' ? 'Request approved for processing.' : 'Request rejected.'}{' '}No refund is issued automatically.
                          </p>
                        )}
                      </div>
                    </div>

                  </article>
                ))}
              </div>
            )}
          </div>
        </section>

        {/* ── Extension Requests ── */}
        <section className="rr-main-card" aria-label="Extension requests for admin review">
          <div className="rr-card-header">
            <div>
              <h2 className="rr-card-title">Extension Requests</h2>
              <p className="rr-card-subtitle">Review requested rental date changes before they take effect.</p>
            </div>
          </div>

          <div className={`rr-collapsible ${extensionOpen ? 'rr-collapsible-open' : ''}`}>
            {/* Tabs — centered */}
            <div className="rr-tabs-bar rr-tabs-centered">
              {[
                { key: 'submitted',    label: 'Submitted', color: 'orange', count: extensionCounts.submitted    },
                { key: 'under_review', label: 'In Review', color: 'blue',   count: extensionCounts.under_review },
                { key: 'resolved',     label: 'Resolved',  color: 'green',  count: extensionCounts.resolved     },
              ].map((t, i, arr) => (
                <button
                  key={t.key}
                  className={`rr-tab ${extensionTab === t.key ? 'rr-tab-active' : ''}`}
                  onClick={() => setExtensionTab(t.key)}
                  data-color={t.color}
                >
                  {t.label}
                  <span className={`rr-tab-count rr-tc-${t.color}`}>{t.count}</span>
                  {i < arr.length - 1 && <span className="rr-tab-sep" aria-hidden="true" />}
                </button>
              ))}
            </div>

            {extensionError && <div className="auth-error" style={{ margin: '12px 20px' }} role="alert">{extensionError}</div>}
            {extensionLoading ? (
              <div className="rr-empty"><Clock size={28} color="#CBD5E1" /><p>Loading extension requests…</p></div>
            ) : filteredExtensions.length === 0 ? (
              <div className="rr-empty"><CheckCircle2 size={36} color="#CBD5E1" /><p>No {extensionTab.replace('_', ' ')} extension requests</p></div>
            ) : (
              <div className="rr-list">
                {filteredExtensions.map(request => (
                  <article className="rr-request-card rr-extension-request-card" key={request.id}>

                    {/* Always-visible top row */}
                    <div className="rr-item-top">
                      <div className="rr-customer">
                        <span className="rr-avatar" style={{ background: '#2563EB' }}>
                          {initials(request.customerName || request.customerEmail || 'Customer')}
                        </span>
                        <div className="rr-customer-info">
                          <p className="rr-customer-name">{request.customerName}</p>
                          <p className="rr-item-name">{request.productName} · Rental #{request.rentalId}</p>
                        </div>
                      </div>

                      {/* Price + chevron on same row; status badge below */}
                      <div className="rr-meta-right">
                        <div className="rr-price-row">
                          <span className="rr-price">{formatPHP(request.additionalAmount)}</span>
                          <button
                            className="rr-collapse-btn rr-card-collapse-btn"
                            onClick={() => toggleCard(request.id)}
                            aria-expanded={isCardOpen(request.id)}
                            aria-label={isCardOpen(request.id) ? 'Collapse details' : 'Expand details'}
                          >
                            <ChevronDown size={15} className={isCardOpen(request.id) ? 'rr-chevron-up' : 'rr-chevron-down'} />
                          </button>
                        </div>
                        <span className={`rr-status-badge rr-extension-status--${request.status}`}>
                          {{ submitted: 'Submitted', under_review: 'Under Review', ready: 'Ready', active: 'Active', rejected: 'Rejected' }[request.status] || request.status}
                        </span>
                      </div>
                    </div>

                    {/* Collapsible details body */}
                    <div className={`rr-collapsible ${isCardOpen(request.id) ? 'rr-collapsible-open' : ''}`}>
                      <div>
                        <div className="rr-extension-details">
                          <p><strong>Customer:</strong> {request.customerEmail}</p>
                          <p><strong>Original rental:</strong> {formatDate(request.originalStartDate)} – {formatDate(request.originalEndDate)}</p>
                          <p><strong>Requested extension:</strong> {formatDate(request.requestedStartDate)} – {formatDate(request.requestedEndDate)} ({request.extensionDays} days)</p>
                          <p><strong>Additional payment:</strong> {formatPHP(request.additionalAmount)} <span>(rental {formatPHP(request.rentalAmount)} + fees and tax)</span></p>
                          <p><strong>Payment method:</strong> {request.paymentMethod?.toUpperCase()}</p>
                        </div>
                        {request.status === 'submitted' ? (
                          <div className="rr-actions">
                            <button className="rr-btn-decline" disabled={updatingExtension === request.id} onClick={() => updateExtensionStatus(request, 'rejected')}><XCircle size={14} /> Reject</button>
                            <button className="rr-btn-approve" disabled={updatingExtension === request.id} onClick={() => updateExtensionStatus(request, 'under_review')}><Clock size={14} />{updatingExtension === request.id ? 'Updating…' : 'Start Review'}</button>
                          </div>
                        ) : request.status === 'under_review' ? (
                          <div className="rr-actions">
                            <button className="rr-btn-decline" disabled={updatingExtension === request.id} onClick={() => updateExtensionStatus(request, 'rejected')}><XCircle size={14} /> Reject</button>
                            <button className="rr-btn-approve" disabled={updatingExtension === request.id} onClick={() => updateExtensionStatus(request, 'ready')}><CheckCircle2 size={14} />{updatingExtension === request.id ? 'Updating…' : 'Approve Extension'}</button>
                          </div>
                        ) : (
                          <p className={`rr-extension-reviewed-note rr-extension-reviewed-note--${request.status}`}>
                            {request.status === 'ready' || request.status === 'active'
                              ? `Approved. The existing rental now ends ${formatDate(request.requestedEndDate)}.`
                              : request.status === 'rejected'
                                ? `Rejected. The original rental end date remains ${formatDate(request.originalEndDate)}.`
                                : 'This request is awaiting review.'}
                          </p>
                        )}
                      </div>
                    </div>

                  </article>
                ))}
              </div>
            )}
          </div>
        </section>

      </div>{/* end rr-panels-grid */}

    </div>
  )
}
