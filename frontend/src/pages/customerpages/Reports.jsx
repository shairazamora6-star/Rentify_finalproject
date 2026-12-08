import {
  TrendingUp,
  Users,
  Package,
  BookOpen,
  CheckCircle2,
  Download,
  BarChart2,
  Eye,
  MessageCircle,
  Percent,
} from 'lucide-react'
import '../adminpages/AdminRentalRequests.css'
import './Reports.css'

// ── Static data (unchanged from original) ─────────────────────
const STATS = [
  { label: 'Total Bookings',    value: '892',  sub: 'Across all listings',  Icon: BookOpen,  color: '#2563EB' },
  { label: 'Active Listings',   value: '356',  sub: 'Currently listed',     Icon: Package,   color: '#10B981' },
  { label: 'Registered Users',  value: '1,248', sub: 'All accounts',        Icon: Users,     color: '#7C3AED' },
  { label: 'Revenue (sample)',  value: '₱42,350', sub: 'Demo data only',    Icon: TrendingUp, color: '#F97316' },
]

const BAR_DATA = [
  { label: 'Bookings',          pct: 82, color: '#2563EB' },
  { label: 'Listings',          pct: 66, color: '#10B981' },
  { label: 'Users',             pct: 90, color: '#7C3AED' },
  { label: 'Reports resolved',  pct: 58, color: '#F97316' },
]

const SNAPSHOT = [
  { label: 'Total Views',   value: '1,247', Icon: Eye },
  { label: 'Inquiries',     value: '34',    Icon: MessageCircle },
  { label: 'Conversion',    value: '8.2%',  Icon: Percent },
]

export default function Reports() {
  function handleExport() {
    const rows = [
      ['Metric', 'Value'],
      ...STATS.map(s => [s.label, s.value]),
      ...BAR_DATA.map(b => [b.label, b.pct + '%']),
    ]
    const csv = rows.map(r => r.join(',')).join('\n')
    const blob = new Blob([csv], { type: 'text/csv' })
    const url  = URL.createObjectURL(blob)
    const a    = document.createElement('a')
    a.href = url; a.download = 'rentify-analytics.csv'
    document.body.appendChild(a); a.click()
    document.body.removeChild(a); URL.revokeObjectURL(url)
  }

  return (
    <div className="rr-root rep-root">

      {/* ── Page header — identical classes to Applications ── */}
      <div className="rr-page-header">
        <div>
          <h1 className="rr-page-title">Reports &amp; Analytics</h1>
          <p className="rr-page-subtitle">Platform performance and activity summaries.</p>
        </div>
        <button className="rr-filter-btn rep-export-btn" onClick={handleExport}>
          <Download size={15} />
          Export report
        </button>
      </div>

      {/* ── Summary stat cards ── */}
      <div className="rep-stats">
        {STATS.map(stat => (
          <div key={stat.label} className="rep-stat-card">
            <div className="rep-stat-top">
              <span className="rep-stat-label">{stat.label}</span>
              <span className="rep-stat-icon" style={{ background: stat.color + '1A', color: stat.color }}>
                <stat.Icon size={18} />
              </span>
            </div>
            <div className="rep-stat-value">{stat.value}</div>
            <div className="rep-stat-sub">{stat.sub}</div>
          </div>
        ))}
      </div>

      {/* ── Mid grid: Activity bars + Snapshot ── */}
      <div className="rep-mid-grid">

        {/* Activity bars */}
        <div className="rep-card">
          <div className="rep-card-header">
            <div>
              <h2 className="rep-card-title">Activity Summary</h2>
              <p className="rep-card-subtitle">Relative performance across key metrics.</p>
            </div>
          </div>
          <div className="rep-bars">
            {BAR_DATA.map(item => (
              <div key={item.label} className="rep-bar-row">
                <span className="rep-bar-label">{item.label}</span>
                <div className="rep-bar-track">
                  <div
                    className="rep-bar-fill"
                    style={{ width: item.pct + '%', background: item.color }}
                  />
                </div>
                <span className="rep-bar-pct">{item.pct}%</span>
              </div>
            ))}
          </div>
        </div>

        {/* Performance snapshot */}
        <div className="rep-card">
          <div className="rep-card-header">
            <div>
              <h2 className="rep-card-title">Performance Snapshot</h2>
              <p className="rep-card-subtitle">Key indicators at a glance.</p>
            </div>
          </div>
          <div className="rep-snapshot">
            {SNAPSHOT.map(item => (
              <div key={item.label} className="rep-snapshot-item">
                <span className="rep-snapshot-icon"><item.Icon size={18} /></span>
                <div className="rep-snapshot-body">
                  <strong>{item.value}</strong>
                  <span>{item.label}</span>
                </div>
              </div>
            ))}
          </div>
          <div className="rep-snapshot-note">
            <BarChart2 size={14} />
            Analytics visualisations and export tools can be connected to your database later.
          </div>
        </div>

      </div>
    </div>
  )
}
