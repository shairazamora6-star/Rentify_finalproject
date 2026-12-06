import { useState } from 'react';
import { Check, Smartphone, Truck, Wallet } from 'lucide-react';
import { useNavigate, useParams } from 'react-router-dom';
import { mockItems } from '../../data/mockData';
import { useApp } from '../../contexts/AppContext';
import BackButton from '../../components/BackButton';
import RentifyModal from '../../components/RentifyModal';
import { createExtensionRequest } from '../../lib/extensionRequests';
import { DateRangePicker, getPaymentDetailsForSubtotal, PAYMENT_METHODS } from './Reserve';
import './ExtendRental.css';
import './Reserve.css';

const DAY_MS = 86400000;
const paymentIcons = {
  gcash: Smartphone,
  paymaya: Smartphone,
  gotyme: Wallet,
  cod: Truck,
};

function parseRentalDate(value) {
  if (!value) return null;
  const text = String(value).trim();
  const dateOnly = text.match(/^\d{4}-\d{2}-\d{2}/)?.[0];
  const monthDay = text.match(/^([A-Za-z]{3,})\s+(\d{1,2})$/);
  const date = new Date(dateOnly
    ? `${dateOnly}T00:00:00`
    : monthDay
      ? `${text}, ${new Date().getFullYear()}`
      : text);
  return Number.isNaN(date.getTime()) ? null : date;
}

function toDateInput(date) {
  if (!(date instanceof Date) || Number.isNaN(date.getTime())) return '';
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

function fromDateInput(value) {
  return value ? new Date(`${value}T00:00:00`) : null;
}

function addDays(value, days) {
  const date = fromDateInput(value);
  if (!date) return '';
  date.setDate(date.getDate() + days);
  return toDateInput(date);
}

function daysBetween(start, end) {
  if (!start || !end) return 0;
  return (Date.parse(`${end}T00:00:00.000Z`) - Date.parse(`${start}T00:00:00.000Z`)) / DAY_MS;
}

function formatDate(value) {
  const date = fromDateInput(value);
  return date
    ? date.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' })
    : '—';
}

function ExtensionPriceBreakdown({ itemPrice, days, paymentMethod, details }) {
  const serviceLabel = paymentMethod === 'cod' ? 'Service fee (0%)' : 'Service fee (10%)';
  const insuranceLabel = paymentMethod === 'cod' ? 'Damage Insurance (5%)' : 'Damage Insurance (8%)';

  return (
    <div className="extend-rental-price-breakdown">
      <h3>Extension Price Breakdown</h3>
      <div>
        <span>₱{itemPrice} × {days} additional days</span>
        <strong>₱{details.subtotal.toFixed(2)}</strong>
      </div>
      <div>
        <span>{serviceLabel}</span>
        <strong>₱{details.serviceFee.toFixed(2)}</strong>
      </div>
      <div>
        <span>{insuranceLabel}</span>
        <strong>₱{details.damageInsurance.toFixed(2)}</strong>
      </div>
      <div className="extend-rental-price-total">
        <span>Total extension amount</span>
        <strong>₱{details.total.toFixed(2)}</strong>
      </div>
    </div>
  );
}

export default function ExtendRental() {
  const { id } = useParams();
  const navigate = useNavigate();
  const { rentals, items, user } = useApp();
  const rental = rentals.find(record => String(record.id) === String(id));
  const item = rental
    ? items.find(entry => String(entry.id) === String(rental.itemId) || entry.title === rental.item)
      || mockItems.find(entry => String(entry.id) === String(rental.itemId) || entry.title === rental.item)
    : null;

  const [step, setStep] = useState(1);
  const [requestedEndDate, setRequestedEndDate] = useState('');
  const [agreed, setAgreed] = useState(false);
  const [paymentMethod, setPaymentMethod] = useState('gcash');
  const [processing, setProcessing] = useState(false);
  const [submissionError, setSubmissionError] = useState('');
  const [submittedRequest, setSubmittedRequest] = useState(null);

  const originalStartDate = toDateInput(parseRentalDate(rental?.startDate));
  const originalEndDate = toDateInput(parseRentalDate(rental?.extendedEndDate || rental?.endDate));
  const extensionDays = daysBetween(originalEndDate, requestedEndDate);
  const itemPrice = Number(item?.price) || 0;
  const extensionSubtotal = extensionDays > 0 ? extensionDays * itemPrice : 0;
  const paymentDetails = getPaymentDetailsForSubtotal(paymentMethod, extensionSubtotal);
  const steps = ['Select Dates', 'Review & Agree', 'Payment'];

  const handleCalendarSelect = range => {
    const selectedDate = range.end || range.start;
    if (!selectedDate) return;
    const newReturnDate = toDateInput(new Date(selectedDate));
    if (newReturnDate <= originalEndDate) return;
    setRequestedEndDate(newReturnDate);
    setSubmissionError('');
  };

  const handleSubmit = async () => {
    setSubmissionError('');
    if (!user?.id) {
      setSubmissionError('Sign in before submitting an extension request.');
      return;
    }
    if (
      !rental || !item || !originalStartDate || !originalEndDate ||
      !requestedEndDate || requestedEndDate <= originalEndDate ||
      extensionDays < 1 || !agreed
    ) {
      setSubmissionError('Review the extension dates and agree to the terms before submitting.');
      return;
    }

    setProcessing(true);
    try {
      const request = createExtensionRequest({
        rentalId: rental.id,
        customerId: user.id,
        customerName: user.name || user.fullName || user.email,
        customerEmail: user.email,
        productName: item.title,
        originalStartDate,
        originalEndDate,
        requestedStartDate: originalEndDate,
        requestedEndDate,
        extensionDays,
        rentalAmount: extensionSubtotal,
        serviceFee: paymentDetails.serviceFee,
        tax: paymentDetails.damageInsurance,
        additionalAmount: paymentDetails.total,
        paymentMethod,
      });

      setSubmittedRequest(request);
    } catch (error) {
      setSubmissionError(error.message || 'Unable to submit your extension request.');
    } finally {
      setProcessing(false);
    }
  };

  const goToSubmittedRequests = () => navigate('/my-rentals', { state: { activeRentalTab: 'submitted' } });

  if (!rental || !item || !originalStartDate || !originalEndDate) {
    return (
      <div className="page" style={{ padding: '60px 20px', textAlign: 'center' }}>
        <p style={{ fontSize: 16, fontWeight: 700, color: 'var(--ink-1)', marginBottom: 8 }}>Rental not found</p>
        <p style={{ fontSize: 14, color: 'var(--ink-3)', marginBottom: 20 }}>This rental is no longer available to extend.</p>
        <button className="btn-primary" onClick={() => navigate('/my-rentals')}>Back to My Rentals</button>
      </div>
    );
  }

  return (
    <div className="page reserve-page extend-rental-page">
      <header className="home-section reserve-header">
        <div className="search-title-row reserve-title-row">
          <BackButton
            onClick={() => step > 1 ? setStep(step - 1) : navigate('/my-rentals')}
            label={step > 1 ? 'Go to previous extension step' : 'Back to My Rentals'}
          />
          <h1>Extend Rental</h1>
          <div
            className="reserve-header-progress"
            role="progressbar"
            aria-label="Extension request progress"
            aria-valuemin={1}
            aria-valuemax={steps.length}
            aria-valuenow={step}
          >
            {steps.map((_, index) => (
              <div
                key={index}
                className={`extend-rental-header-progress-segment${index + 1 <= step ? ' is-active' : ''}`}
              />
            ))}
          </div>
        </div>
      </header>

      <div className="reserve-content">
        <div className="extend-rental-timeline" aria-label="Extension steps">
          <div className="extend-rental-timeline-track" />
          <div
            className="extend-rental-timeline-fill"
            style={{ width: `${((step - 1) / (steps.length - 1)) * (200 / 3)}%` }}
          />
          <div className="extend-rental-timeline-steps">
            {steps.map((label, index) => {
              const active = index + 1 === step;
              const completed = index + 1 < step;
              return (
                <div className="extend-rental-timeline-step" key={label}>
                  <span className={`extend-rental-timeline-node${active ? ' is-active' : ''}${completed ? ' is-completed' : ''}`}>
                    {completed ? <Check size={16} aria-hidden="true" /> : index + 1}
                  </span>
                  <span className={`extend-rental-timeline-label${active ? ' is-active' : ''}`}>
                    {label}
                  </span>
                </div>
              );
            })}
          </div>
        </div>

        <div className="extend-rental-item-summary">
          <img src={item.image} alt={item.title} />
          <div className="extend-rental-item-copy">
            <p className="extend-rental-item-title">{item.title}</p>
            <p className="extend-rental-item-location">
              <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                <path d="M21 10c0 7-9 13-9 13s-9-6-9-13a9 9 0 0 1 18 0z" />
                <circle cx="12" cy="10" r="3" />
              </svg>
              {item.location}
            </p>
            <p className="extend-rental-item-price">₱{item.price}<span>/day</span></p>
          </div>
        </div>

        <div className="extend-rental-current-period">
          <h2>Current rental period</h2>
          <div>
            <span>Rental start date</span>
            <strong>{formatDate(originalStartDate)}</strong>
          </div>
          <div>
            <span>Current return date</span>
            <strong>{formatDate(originalEndDate)}</strong>
          </div>
        </div>

        {step === 1 && (
          <section className="extend-rental-step-content" aria-labelledby="extend-rental-date-heading">
            <div className="extend-rental-step-heading">
              <h2 id="extend-rental-date-heading">Select a new return date</h2>
              <p>Choose a return date later than your current rental end date.</p>
            </div>

            <label className="extend-rental-new-date-field">
              <span>Requested new return date</span>
              <input
                type="date"
                value={requestedEndDate}
                min={addDays(originalEndDate, 1)}
                onChange={event => {
                  setRequestedEndDate(event.target.value);
                  setSubmissionError('');
                }}
              />
            </label>

            <DateRangePicker
              startDate={`${originalEndDate}T00:00:00`}
              endDate={requestedEndDate ? `${requestedEndDate}T00:00:00` : null}
              onSelect={handleCalendarSelect}
              minDate={fromDateInput(originalEndDate)}
              className="extend-rental-calendar"
            />

            {extensionDays > 0 && (
              <div className="extend-rental-selected-period">
                <div>
                  <span>Extension period</span>
                  <strong>{formatDate(originalEndDate)} – {formatDate(requestedEndDate)}</strong>
                </div>
                <div>
                  <span>Additional duration</span>
                  <strong>{extensionDays} day{extensionDays === 1 ? '' : 's'}</strong>
                </div>
                <div>
                  <span>Additional rental fee</span>
                  <strong>₱{extensionSubtotal.toFixed(2)}</strong>
                </div>
              </div>
            )}

            {submissionError && <p className="extend-rental-error" role="alert">{submissionError}</p>}
            <button
              className="btn-primary"
              onClick={() => setStep(2)}
              disabled={!requestedEndDate || extensionDays < 1}
            >
              Continue
            </button>
          </section>
        )}

        {step === 2 && (
          <section className="extend-rental-step-content" aria-labelledby="extend-rental-review-heading">
            <div className="extend-rental-step-heading">
              <h2 id="extend-rental-review-heading">Review &amp; Agree</h2>
              <p>Confirm the requested dates and extension charges before continuing.</p>
            </div>

            <div className="extend-rental-review-details">
              <div><span>Current return date</span><strong>{formatDate(originalEndDate)}</strong></div>
              <div><span>Requested new return date</span><strong>{formatDate(requestedEndDate)}</strong></div>
              <div><span>Additional rental duration</span><strong>{extensionDays} day{extensionDays === 1 ? '' : 's'}</strong></div>
              <div><span>Additional rental fee</span><strong>₱{extensionSubtotal.toFixed(2)}</strong></div>
            </div>

            <ExtensionPriceBreakdown
              itemPrice={item.price}
              days={extensionDays}
              paymentMethod={paymentMethod}
              details={paymentDetails}
            />

            <label className={`extend-rental-agreement${agreed ? ' is-checked' : ''}`}>
              <input
                type="checkbox"
                checked={agreed}
                onChange={event => setAgreed(event.target.checked)}
              />
              <span>I have reviewed and agree to the rental extension terms. The existing return date will only change after approval.</span>
            </label>

            <div className="extend-rental-step-actions">
              <button className="btn-outline" onClick={() => setStep(1)}>Back</button>
              <button className="btn-primary" onClick={() => setStep(3)} disabled={!agreed}>
                Continue to Payment
              </button>
            </div>
          </section>
        )}

        {step === 3 && (
          <section className="extend-rental-step-content" aria-labelledby="extend-rental-payment-heading">
            <div className="extend-rental-step-heading">
              <h2 id="extend-rental-payment-heading">Payment</h2>
              <p>Select a payment method for the requested extension.</p>
            </div>

            <ExtensionPriceBreakdown
              itemPrice={item.price}
              days={extensionDays}
              paymentMethod={paymentMethod}
              details={paymentDetails}
            />

            <h3 className="extend-rental-payment-title">Payment Method</h3>
            <div className="extend-rental-payment-methods">
              {PAYMENT_METHODS.map(method => {
                const Icon = paymentIcons[method.id];
                const selected = paymentMethod === method.id;
                return (
                  <button
                    className={`extend-rental-payment-method${selected ? ' is-selected' : ''}`}
                    key={method.id}
                    type="button"
                    onClick={() => setPaymentMethod(method.id)}
                    aria-pressed={selected}
                  >
                    <span className="extend-rental-payment-icon"><Icon size={20} aria-hidden="true" /></span>
                    <span className="extend-rental-payment-copy">
                      <strong>{method.label}</strong>
                      <span>{method.desc}</span>
                    </span>
                    {selected && <Check size={20} aria-hidden="true" />}
                  </button>
                );
              })}
            </div>

            <p className="extend-rental-payment-note">
              Your payment method and amount are saved with this request. No charge is collected before approval.
            </p>
            {submissionError && <p className="extend-rental-error" role="alert">{submissionError}</p>}
            <button className="btn-primary" onClick={handleSubmit} disabled={processing}>
              {processing ? 'Submitting request…' : `Submit Extension Request · ₱${paymentDetails.total.toFixed(2)}`}
            </button>
          </section>
        )}
      </div>

      {submittedRequest && (
        <RentifyModal
          title="Extension Request Submitted!"
          subtitle="Your request has been submitted for review."
          onClose={goToSubmittedRequests}
          closeLabel="Close extension confirmation"
          maxWidth="520px"
          className="extend-rental-confirmation-modal"
        >
          <div className="extend-rental-confirmation-icon" aria-hidden="true">
            <Check size={32} />
          </div>
          <div className="extend-rental-confirmation-item">
            <img src={item.image} alt="" />
            <div>
              <strong>{item.title}</strong>
              <span>{item.location}</span>
            </div>
          </div>
          <div className="extend-rental-confirmation-details">
            <div><span>Original return date</span><strong>{formatDate(submittedRequest.originalEndDate)}</strong></div>
            <div><span>Requested new return date</span><strong>{formatDate(submittedRequest.requestedEndDate)}</strong></div>
            <div><span>Additional duration</span><strong>{submittedRequest.extensionDays} day{submittedRequest.extensionDays === 1 ? '' : 's'}</strong></div>
            <div><span>Request reference</span><strong>{submittedRequest.id}</strong></div>
          </div>
          <div className="extend-rental-confirmation-actions">
            <button className="btn-primary" onClick={goToSubmittedRequests}>View My Rentals</button>
            <button className="btn-outline" onClick={() => navigate('/')}>Back to Home</button>
          </div>
        </RentifyModal>
      )}
    </div>
  );
}
