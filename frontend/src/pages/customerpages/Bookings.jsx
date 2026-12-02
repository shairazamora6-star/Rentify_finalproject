import React from 'react';

const rows = [
  ['BK001', 'Mika Santos', 'Camera', 'Nov 25, 2026', 'Confirmed'],
  ['BK002', 'John Reyes', 'Bike', 'Nov 24, 2026', 'Completed'],
  ['BK003', 'Aira Cruz', 'Tent', 'Nov 23, 2026', 'Pending'],
  ['BK004', 'Mark Dela', 'Laptop', 'Nov 22, 2026', 'Cancelled']
];

export default function Bookings() {
  const [selectedBooking, setSelectedBooking] = React.useState(null);
  const [searchQuery, setSearchQuery] = React.useState('');
  const normalizedQuery = searchQuery.trim().toLowerCase();
  const filteredRows = rows.filter((row) =>
    row.some((value) => value.toLowerCase().includes(normalizedQuery))
  );

  return (
    <section className="page">
      <div className="page-title">
        <div>
          <h1>Bookings</h1>
          <p>Track and manage rental transactions.</p>
        </div>
      </div>

      <div className="panel table-panel">
        <div className="toolbar">
          <input
            placeholder="Search bookings..."
            value={searchQuery}
            onChange={(event) => setSearchQuery(event.target.value)}
          />
        </div>

        <table>
          <thead>
            <tr>
              <th>Booking ID</th>
              <th>Renter</th>
              <th>Item</th>
              <th>Date</th>
              <th>Status</th>
              <th>Action</th>
            </tr>
          </thead>

          <tbody>
            {filteredRows.length ? (
              filteredRows.map((r) => (
                <tr key={r[0]}>
                  {r.map((v, j) => (
                    <td key={j}>
                      {j === 4 ? (
                        <span className={`status ${v.toLowerCase()}`}>
                          {v}
                        </span>
                      ) : (
                        v
                      )}
                    </td>
                  ))}
                  <td>
                    <button
                      className="textbtn"
                      type="button"
                      aria-label={`View details for booking ${r[0]}`}
                      onClick={() => setSelectedBooking(r)}
                    >
                      Details
                    </button>
                  </td>
                </tr>
              ))
            ) : (
              <tr>
                <td colSpan={6} style={{ color: 'var(--ink-3)', textAlign: 'center' }}>
                  No bookings found.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>

      {selectedBooking && (
        <>
          <style>{`
            .bookings-details-backdrop {
              position: fixed;
              inset: 0;
              z-index: 1000;
              display: flex;
              align-items: center;
              justify-content: center;
              padding: 20px;
              background: rgba(15, 23, 42, .58);
            }
            .bookings-details-modal {
              width: min(100%, 480px);
              max-height: 90vh;
              overflow-y: auto;
              padding: 24px;
              border: 1px solid var(--border);
              border-radius: 16px;
              color: var(--ink-1);
              background: var(--surface);
              box-shadow: var(--shadow-lg);
            }
            .bookings-details-modal h2 {
              margin: 0 0 16px;
              color: var(--ink-1);
              font-size: 19px;
            }
            .bookings-details-list { margin: 0; }
            .bookings-details-row {
              display: grid;
              grid-template-columns: minmax(100px, .7fr) minmax(0, 1.3fr);
              align-items: center;
              gap: 16px;
              padding: 13px 0;
              border-bottom: 1px solid var(--border-light);
            }
            .bookings-details-row:last-child { border-bottom: 0; }
            .bookings-details-row dt {
              color: var(--ink-3);
              font-size: 12px;
              font-weight: 600;
            }
            .bookings-details-row dd {
              margin: 0;
              color: var(--ink-1);
              font-size: 14px;
              font-weight: 600;
              text-align: right;
              overflow-wrap: anywhere;
            }
            .bookings-details-footer {
              display: flex;
              justify-content: flex-end;
              margin-top: 20px;
            }
            @media (max-width: 420px) {
              .bookings-details-modal { padding: 20px; }
              .bookings-details-row { grid-template-columns: minmax(76px, .7fr) minmax(0, 1.3fr); gap: 10px; }
            }
          `}</style>
          <div
            className="bookings-details-backdrop"
            role="presentation"
            onClick={(event) => {
              if (event.target === event.currentTarget) setSelectedBooking(null);
            }}
          >
            <div
              className="bookings-details-modal"
              role="dialog"
              aria-modal="true"
              aria-labelledby="booking-details-title"
            >
              <h2 id="booking-details-title">Booking details</h2>
              <dl className="bookings-details-list">
                <div className="bookings-details-row">
                  <dt>Booking ID</dt>
                  <dd>{selectedBooking[0]}</dd>
                </div>
                <div className="bookings-details-row">
                  <dt>Renter</dt>
                  <dd>{selectedBooking[1]}</dd>
                </div>
                <div className="bookings-details-row">
                  <dt>Item</dt>
                  <dd>{selectedBooking[2]}</dd>
                </div>
                <div className="bookings-details-row">
                  <dt>Date</dt>
                  <dd>{selectedBooking[3]}</dd>
                </div>
                <div className="bookings-details-row">
                  <dt>Status</dt>
                  <dd>
                    <span className={`status ${selectedBooking[4].toLowerCase()}`}>
                      {selectedBooking[4]}
                    </span>
                  </dd>
                </div>
              </dl>
              <div className="bookings-details-footer">
                <button
                  className="primary"
                  type="button"
                  onClick={() => setSelectedBooking(null)}
                >
                  Close
                </button>
              </div>
            </div>
          </div>
        </>
      )}
    </section>
  );
}