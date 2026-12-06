import { useState, useEffect, useMemo, useCallback } from 'react'
import { useNavigate } from 'react-router-dom'
import {
  Clock,
  Package,
  CalendarCheck,
  MessageSquare,
  ChevronRight,
  Wind,
  Navigation,
  AlertCircle,
  CheckCircle2,
  SendHorizonal,
  MapPin,
  Tag,
  Calendar,
  DollarSign,
} from 'lucide-react'
import { useApp } from '../../contexts/AppContext'
import { getStaffComplaintThreads } from '../../lib/staffMessages'
import './StaffOverview.css'

// ─── Mock pending rental requests ──────────────────────────
const PENDING_REQUESTS = [
  {
    id: 1,
    customer: 'Mia Reyes',
    avatar: 'MR',
    avatarColor: '#6366F1',
    item: 'Sony Alpha 7 III Camera',
    category: 'Cameras',
    date: 'Nov 29 – Dec 3, 2026',
    duration: '5 days',
    price: 2225,
    timeAgo: '12m ago',
    status: 'pending',
  },
  {
    id: 2,
    customer: 'Paolo Cruz',
    avatar: 'PC',
    avatarColor: '#0EA5E9',
    item: 'DJI Mini 3 Pro Drone',
    category: 'Drones',
    date: 'Nov 30 – Dec 2, 2026',
    duration: '3 days',
    price: 1200,
    timeAgo: '45m ago',
    status: 'pending',
  },
  {
    id: 3,
    customer: 'Ana Lim',
    avatar: 'AL',
    avatarColor: '#10B981',
    item: 'Coleman Sundome Tent',
    category: 'Outdoor',
    date: 'Dec 5 – Dec 8, 2026',
    duration: '4 days',
    price: 800,
    timeAgo: '2h ago',
    status: 'pending',
  },
]

const timeAgoLabel = iso => {
  if (!iso) return ''
  const diff = Date.now() - new Date(iso).getTime()
  const minutes = Math.floor(diff / 60000)
  if (minutes < 1) return 'just now'
  if (minutes < 60) return `${minutes}m ago`
  const hours = Math.floor(minutes / 60)
  if (hours < 24) return `${hours}h ago`
  return `${Math.floor(hours / 24)}d ago`
}

export default function StaffOverview() {
  const navigate = useNavigate()
  const { user, items, rentals } = useApp()
  const [threads, setThreads] = useState([])

  const loadThreads = useCallback(() => {
    try { setThreads(getStaffComplaintThreads()) }
    catch { setThreads([]) }
  }, [])

  useEffect(() => {
    loadThreads()
    window.addEventListener('storage', loadThreads)
    window.addEventListener('rentify:staff-messages-updated', loadThreads)
    return () => {
      window.removeEventListener('storage', loadThreads)
      window.removeEventListener('rentify:staff-messages-updated', loadThreads)
    }
  }, [loadThreads])

  const openThreads  = useMemo(() => threads.filter(t => t.status === 'open'), [threads])
  const activeRentals = rentals.filter(r => r.status === 'active' || r.status === 'upcoming').length
  const latestComplaints = openThreads.slice(0, 3)

  const stats = [
    {
      key: 'complaints', variant: 'orange',
      icon: AlertCircle,  label: 'Open Complaints',
      value: openThreads.length,
      sub: openThreads.length > 0 ? 'Needs attention' : 'All caught up',
      to: '/staff/messages',
    },
    {
      key: 'requests', variant: 'blue',
      icon: Clock,         label: 'Pending Requests',
      value: PENDING_REQUESTS.length,
      sub: 'Awaiting review',
      to: '/staff/rental-requests',
    },
    {
      key: 'rentals', variant: 'green',
      icon: CalendarCheck, label: 'Active Rentals',
      value: activeRentals,
      sub: 'In progress now',
      to: '/staff/bookings',
    },
    {
      key: 'listings', variant: 'violet',
      icon: Package,       label: 'Listings',
      value: items.length,
      sub: 'On marketplace',
      to: '/staff/listings',
    },
  ]

  const quickLinks = [
    { to: '/staff/rental-requests', label: 'Rental Requests',      desc: 'Review, approve or decline rental requests.',   Icon: Clock },
    { to: '/staff/bookings',        label: 'Bookings',             desc: 'Upcoming and active rental bookings.',          Icon: CalendarCheck },
    { to: '/staff/active-tracking', label: 'Active Tracking',      desc: 'Track items out in the wild right now.',        Icon: Navigation },
    { to: '/staff/listings',        label: 'Listings',             desc: 'Browse and manage marketplace listings.',       Icon: Package },
    { to: '/staff/categories',      label: 'Categories & Search',  desc: 'Organize categories and search.',               Icon: Tag },
    { to: '/staff/messages',        label: 'Messages & Complaints',desc: `Answer customer complaints${openThreads.length ? ` (${openThreads.length} open)` : ''}.`, Icon: MessageSquare },
  ]

  return (
    <div className="so-root">

      {/* ── Page header ── */}
      <div className="so-page-header">
        <div>
          <h1 className="so-page-title">Staff Dashboard</h1>
          <p className="so-page-subtitle">
            Welcome back, <strong>{user?.name ? user.name.split(' ')[0] : 'team'}</strong> — here is what needs your attention today.
          </p>
        </div>
        <div className="so-header-right">
          <span className="so-date">
            <Calendar size={13} />
            {new Date().toLocaleDateString('en-PH', { weekday: 'short', month: 'short', day: 'numeric', year: 'numeric' })}
          </span>
          <button className="so-inbox-btn" onClick={() => navigate('/staff/messages')}>
            <MessageSquare size={15} />
            {openThreads.length > 0
              ? `${openThreads.length} open complaint${openThreads.length === 1 ? '' : 's'}`
              : 'No open complaints'}
          </button>
        </div>
      </div>

      {/* ── Stat cards ── */}
      <div className="so-stats">
        {stats.map(stat => (
          <button
            key={stat.key}
            className={`so-stat-card so-stat-${stat.variant}`}
            onClick={() => navigate(stat.to)}
            aria-label={`Open ${stat.label}`}
          >
            <div className="so-stat-top">
              <span className="so-stat-label">{stat.label}</span>
              <span className={`so-stat-icon so-icon-${stat.variant}`}>
                <stat.icon size={24} />
              </span>
            </div>
            <div className="so-stat-value">{stat.value}</div>
            <div className="so-stat-sub">{stat.sub}</div>
          </button>
        ))}
      </div>

      {/* ── Mid grid: requests + complaints ── */}
      <div className="so-mid-grid">

        {/* Rental Requests */}
        <div className="so-card">
          <div className="so-card-header">
            <div>
              <h2 className="so-card-title">Rental Requests</h2>
              <p className="so-card-subtitle">Latest requests waiting for review.</p>
            </div>
            <button className="so-link-btn" onClick={() => navigate('/staff/rental-requests')}>
              View all <ChevronRight size={14} />
            </button>
          </div>

          <div className="so-requests-list">
            {PENDING_REQUESTS.map(req => (
              <div className="so-request-row" key={req.id}>
                <span className="so-req-avatar" style={{ background: req.avatarColor }}>
                  {req.avatar}
                </span>
                <div className="so-req-info">
                  <p className="so-req-name">{req.customer}</p>
                  <p className="so-req-item">{req.item}</p>
                  <div className="so-req-chips">
                    <span className="so-chip"><Clock size={11} />{req.duration}</span>
                    <span className="so-chip"><Calendar size={11} />{req.date}</span>
                    <span className="so-chip"><Tag size={11} />{req.category}</span>
                  </div>
                </div>
                <div className="so-req-right">
                  <span className="so-req-price">₱{req.price.toLocaleString()}</span>
                  <span className="so-req-time">{req.timeAgo}</span>
                  <button
                    className="so-review-btn"
                    onClick={() => navigate('/staff/rental-requests')}
                  >
                    Review
                  </button>
                </div>
              </div>
            ))}
          </div>
        </div>

        {/* Recent Complaints */}
        <div className="so-card">
          <div className="so-card-header">
            <div>
              <h2 className="so-card-title">Recent Complaints</h2>
              <p className="so-card-subtitle">Customers reaching out through the inbox.</p>
            </div>
            <button className="so-link-btn" onClick={() => navigate('/staff/messages')}>
              Open inbox <ChevronRight size={14} />
            </button>
          </div>

          <div className="so-complaints-list">
            {latestComplaints.length === 0 ? (
              <div className="so-empty">
                <CheckCircle2 size={30} color="#10B981" />
                <p>No open complaints — nice work.</p>
              </div>
            ) : latestComplaints.map(thread => {
              const last = thread.messages[thread.messages.length - 1]
              const answered = last?.from === 'staff'
              return (
                <button
                  key={thread.id}
                  className="so-complaint-row"
                  onClick={() => navigate('/staff/messages')}
                >
                  <span className="so-complaint-avatar">
                    {thread.customerName.split(' ').map(p => p[0]).join('').slice(0, 2).toUpperCase()}
                  </span>
                  <div className="so-complaint-body">
                    <p className="so-complaint-name">{thread.customerName}</p>
                    <p className="so-complaint-subject">{thread.subject}</p>
                    <p className="so-complaint-preview">
                      {answered ? 'Replied — awaiting customer' : last?.text}
                    </p>
                  </div>
                  <div className="so-complaint-meta">
                    <span className={`so-complaint-flag${answered ? ' answered' : ''}`}>
                      {answered ? 'Replied' : 'Needs reply'}
                    </span>
                    <span className="so-complaint-time">{timeAgoLabel(last?.sentAt)}</span>
                  </div>
                </button>
              )
            })}
          </div>
        </div>
      </div>

      {/* ── Bottom grid: support queue + quick links ── */}
      <div className="so-bottom-grid">

        {/* Support Queue */}
        <div className="so-card">
          <div className="so-card-header">
            <div>
              <h2 className="so-card-title">Support Queue</h2>
              <p className="so-card-subtitle">Open complaints, most recent first.</p>
            </div>
            <button className="so-link-btn" onClick={() => navigate('/staff/messages')}>
              <SendHorizonal size={13} /> Message all
            </button>
          </div>

          {openThreads.length === 0 ? (
            <div className="so-empty">
              <CheckCircle2 size={28} color="#10B981" />
              <p>Everything resolved. Check back later.</p>
            </div>
          ) : (
            <div className="so-queue-table">
              <div className="so-queue-head">
                <span>ID</span>
                <span>Subject</span>
                <span>Customer</span>
                <span>Time</span>
              </div>
              {openThreads.map(thread => (
                <button
                  key={thread.id}
                  className="so-queue-row"
                  onClick={() => navigate('/staff/messages')}
                >
                  <span className="so-queue-id">{thread.id}</span>
                  <span className="so-queue-subject">{thread.subject}</span>
                  <span className="so-queue-customer">{thread.customerName}</span>
                  <span className="so-queue-time">
                    {timeAgoLabel(thread.messages[thread.messages.length - 1]?.sentAt)}
                  </span>
                </button>
              ))}
            </div>
          )}
        </div>

        {/* Quick Links */}
        <div className="so-card">
          <div className="so-card-header">
            <div>
              <h2 className="so-card-title">Quick Links</h2>
              <p className="so-card-subtitle">Jump straight to a workspace section.</p>
            </div>
          </div>

          <div className="so-links-grid">
            {quickLinks.map(link => (
              <button key={link.to} className="so-link-tile" onClick={() => navigate(link.to)}>
                <span className="so-link-tile-icon">
                  <link.Icon size={16} />
                </span>
                <span className="so-link-tile-text">
                  <strong>{link.label}</strong>
                  <small>{link.desc}</small>
                </span>
                <ChevronRight size={14} className="so-link-tile-arrow" />
              </button>
            ))}
          </div>
        </div>
      </div>

    </div>
  )
}
