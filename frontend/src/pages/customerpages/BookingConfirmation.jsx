import { useParams, useNavigate, useLocation } from 'react-router-dom';
import { mockItems } from '../../data/mockData';
import { Star, MapPin } from 'lucide-react';
import { useApp } from '../../contexts/AppContext';
import RentifyModal from '../../components/RentifyModal';
import './BookingConfirmation.css';

export default function BookingConfirmation() {
  const { id } = useParams();
  const navigate = useNavigate();
  const { state } = useLocation();
  const { items } = useApp();
  const item = items.find(i => i.id === parseInt(id)) || mockItems.find(i => i.id === parseInt(id));

  if (!item) {
    return (
      <div className="page" style={{ padding: '60px 20px', textAlign: 'center' }}>
        <p style={{ fontSize: 16, fontWeight: 700, color: 'var(--ink-1)', marginBottom: 8 }}>Booking not found</p>
        <p style={{ fontSize: 14, color: 'var(--ink-3)', marginBottom: 20 }}>This reservation no longer exists.</p>
        <button className="btn-primary" onClick={() => navigate('/my-rentals')}>View My Rentals</button>
      </div>
    );
  }

  return (
    <RentifyModal
      title="Booking Confirmed!"
      subtitle="Your reservation has been successful"
      onClose={() => navigate('/')}
      closeLabel="Close booking confirmation"
      maxWidth="560px"
      className="booking-confirmation-modal"
    >
      <div className="booking-confirmation-success-icon" aria-hidden="true">
        <svg width="36" height="36" viewBox="0 0 24 24" fill="none" stroke="var(--success)" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round">
            <polyline points="20 6 9 17 4 12" />
        </svg>
      </div>

      <div className="booking-confirmation-item">
        <div className="booking-confirmation-item-main">
          <img src={item.image} alt={item.title} />
          <div className="booking-confirmation-item-details">
            <h3>{item.title}</h3>
            <div className="booking-confirmation-item-meta">
              <Star size={14} fill="var(--rating-star)" stroke="var(--rating-star)" aria-hidden="true" />
              <span>{item.rating}</span>
            </div>
            <div className="booking-confirmation-item-meta">
              <MapPin size={14} color="var(--ink-4)" aria-hidden="true" />
              <span>{item.location}</span>
            </div>
          </div>
        </div>
        <div className="booking-confirmation-summary">
          {[
            { label: 'Store', value: 'Rentify Store' },
            { label: 'Total', value: state?.total != null ? `₱${state.total}` : `₱${item.price}/day` },
            { label: 'Status', value: 'Confirmed' },
          ].map(({ label, value }) => (
            <div className="booking-confirmation-summary-item" key={label}>
              <p>{label}</p>
              <p>{value}</p>
            </div>
          ))}
        </div>
        {state?.startDate && state?.endDate && (
          <p className="booking-confirmation-dates">
            {new Date(state.startDate).toLocaleDateString()} – {new Date(state.endDate).toLocaleDateString()}
            {state.bookingId ? ` · Booking #${state.bookingId}` : ''}
          </p>
        )}
      </div>

      <div className="booking-confirmation-actions">
        <button className="btn-primary" onClick={() => navigate('/my-rentals')}>
          View My Rentals
        </button>
        <button className="btn-outline" onClick={() => navigate('/')}>
          Back to Home
        </button>
      </div>
    </RentifyModal>
  );
}
