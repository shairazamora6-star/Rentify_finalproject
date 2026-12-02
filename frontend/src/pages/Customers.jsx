
import { useEffect, useState } from 'react'
import './Customers.css'
import {
  Users,
  UserCheck,
  UserX,
  Search,
  Eye,
} from 'lucide-react'

const formatDate = (isoString) => {
  if (!isoString) return '—';
  try {
    const date = new Date(isoString);
    return date.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' }) +
           ', ' + date.toLocaleTimeString('en-US', { hour: 'numeric', minute: '2-digit', hour12: true });
  } catch {
    return '—';
  }
};

export default function Customers() {
  const [searchTerm, setSearchTerm] = useState('')
  const [selectedCustomer, setSelectedCustomer] = useState(null)
  const [statusFilter, setStatusFilter] = useState('All')
  const [loginLog, setLoginLog] = useState(() => {
    try {
      const saved = localStorage.getItem('rentify_login_log');
      return saved ? JSON.parse(saved) : [];
    } catch {
      return [];
    }
  });

  useEffect(() => {
    try {
      const saved = localStorage.getItem('rentify_login_log');
      setLoginLog(saved ? JSON.parse(saved) : []);
    } catch {
      setLoginLog([]);
    }
  }, []);

  const getLoginEntry = (email) => {
    return loginLog.find(entry => entry.email === email) || {};
  };

const toggleCustomerStatus = (customerId) => {
  setCustomers((prevCustomers) =>
    prevCustomers.map((customer) =>
      customer.id === customerId
        ? {
            ...customer,
            status: customer.status === 'Active' ? 'Inactive' : 'Active',
          }
        : customer
    )
  )

  setSelectedCustomer((prevCustomer) =>
    prevCustomer
      ? {
          ...prevCustomer,
          status: prevCustomer.status === 'Active' ? 'Inactive' : 'Active',
        }
      : null
  )
}


  const [customers, setCustomers] = useState(() => {
  const savedCustomers = localStorage.getItem('rentify_customers')

  if (savedCustomers) {
    return JSON.parse(savedCustomers)
  }


  return [
    {
      id: 1,
      name: 'John Smith',
      email: 'johnsmith@email.com',
      phone: '+63 912 345 6789',
      joined: 'Nov 10, 2026',
      status: 'Active',
    },
    {
      id: 2,
      name: 'Maria Santos',
      email: 'mariasantos@email.com',
      phone: '+63 923 456 7890',
      joined: 'Nov 12, 2026',
      status: 'Active',
    },
    {
      id: 3,
      name: 'Alex Cruz',
      email: 'alexcruz@email.com',
      phone: '+63 934 567 8901',
      joined: 'Nov 15, 2026',
      status: 'Inactive',
    },
    {
      id: 4,
      name: 'Sofia Reyes',
      email: 'sofia.reyes@email.com',
      phone: '+63 945 678 9012',
      joined: 'Nov 18, 2026',
      status: 'Active',
    },
    {
      id: 5,
      name: 'Daniel Garcia',
      email: 'daniel.garcia@email.com',
      phone: '+63 956 789 0123',
      joined: 'Nov 20, 2026',
      status: 'Active',
    },
  ]
})
useEffect(() => {
  localStorage.setItem('rentify_customers', JSON.stringify(customers))
}, [customers])
  const filteredCustomers = customers.filter((customer) => {
  const matchesSearch =
    customer.name.toLowerCase().includes(searchTerm.toLowerCase()) ||
    customer.email.toLowerCase().includes(searchTerm.toLowerCase())

  const matchesStatus =
    statusFilter === 'All' || customer.status === statusFilter

  return matchesSearch && matchesStatus
})

  const activeCount = customers.filter(
    (customer) => customer.status === 'Active'
  ).length

  const inactiveCount = customers.filter(
    (customer) => customer.status === 'Inactive'
  ).length

  return (
    <div className="cu-page">
      <div className="cu-header">
        <div>
          <h1>Customers</h1>
          <p>View and manage customers registered on Rentify.</p>
        </div>
      </div>

      <div className="cu-summary">
        <div className="cu-summary-card">
          <div className="cu-summary-icon total">
            <Users size={20} />
          </div>
          <div>
            <p>Total Customers</p>
            <h2>{customers.length}</h2>
          </div>
        </div>

        <div className="cu-summary-card">
          <div className="cu-summary-icon active">
            <UserCheck size={20} />
          </div>
          <div>
            <p>Active Customers</p>
            <h2>{activeCount}</h2>
          </div>
        </div>

        <div className="cu-summary-card">
          <div className="cu-summary-icon inactive">
            <UserX size={20} />
          </div>
          <div>
            <p>Inactive Customers</p>
            <h2>{inactiveCount}</h2>
          </div>
        </div>
      </div>

      <div className="cu-content">
        <div className="cu-content-header">
          <div>
            <h2>Customer List</h2>
            <p>View registered customer information.</p>
          </div>
        </div>

        <div className="cu-toolbar">
  <div className="cu-search">
    <Search size={17} />
    <input
      type="text"
      placeholder="Search customer name or email..."
      value={searchTerm}
      onChange={(e) => setSearchTerm(e.target.value)}
    />
  </div>

  <div className="cu-filter">
    <select
      value={statusFilter}
      onChange={(e) => setStatusFilter(e.target.value)}
    >
      <option value="All">All Customers</option>
      <option value="Active">Active</option>
      <option value="Inactive">Inactive</option>
    </select>
  </div>
</div>
        <div className="cu-table-wrapper">
          <table className="cu-table">
            <thead>
              <tr>
                <th>Customer</th>
                <th>Email Address</th>
                <th>Phone Number</th>
                <th>Date Joined</th>
                <th>Last Login</th>
                <th>Last Logout</th>
                <th>Status</th>
                <th>Action</th>
              </tr>
            </thead>

            <tbody>
              {filteredCustomers.length > 0 ? (
                filteredCustomers.map((customer) => {
                  const loginEntry = getLoginEntry(customer.email);
                  return (
                    <tr key={customer.id}>
                      <td>{customer.name}</td>
                      <td>{customer.email}</td>
                      <td>{customer.phone}</td>
                      <td>{customer.joined}</td>
                      <td>{formatDate(loginEntry.lastLogin)}</td>
                      <td>{formatDate(loginEntry.lastLogout)}</td>
                      <td>
                        <span className={`cu-status ${customer.status.toLowerCase()}`}>
                          {customer.status}
                        </span>
                      </td>
                      <td>
                        <button
                          className="cu-view-btn"
                          aria-label={`View ${customer.name}`}
                          onClick={() => setSelectedCustomer(customer)}
                        >
                          <Eye size={16} />
                        </button>
                      </td>
                    </tr>
                  );
                })
              ) : (
                <tr>
                  <td colSpan="8" className="cu-empty">
                    No customers found.
                  </td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      </div>
          {selectedCustomer && (
        <div className="cu-modal-overlay" onClick={() => setSelectedCustomer(null)}>
          <div className="cu-modal" onClick={(e) => e.stopPropagation()}>
            <div className="cu-modal-header">
              <h2>Customer Details</h2>
              <button
                className="cu-modal-close"
                onClick={() => setSelectedCustomer(null)}
              >
                ×
              </button>
            </div>

            <div className="cu-modal-body">
              <p><strong>Name:</strong> {selectedCustomer.name}</p>
              <p><strong>Email:</strong> {selectedCustomer.email}</p>
              <p><strong>Phone:</strong> {selectedCustomer.phone}</p>
              <p><strong>Date Joined:</strong> {selectedCustomer.joined}</p>
              <p><strong>Last Login:</strong> {formatDate(getLoginEntry(selectedCustomer.email).lastLogin)}</p>
              <p><strong>Last Logout:</strong> {formatDate(getLoginEntry(selectedCustomer.email).lastLogout)}</p>
              <p>
                <strong>Status:</strong>{' '}
                <span className={`cu-status ${selectedCustomer.status.toLowerCase()}`}>
                  {selectedCustomer.status}
                </span>
              </p>
              <button
                className={`cu-toggle-btn ${
                    selectedCustomer.status === 'Active' ? 'deactivate' : 'activate'
                }`}
                onClick={() => toggleCustomerStatus(selectedCustomer.id)}
                >
                {selectedCustomer.status === 'Active'
                    ? 'Deactivate Account'
                    : 'Activate Account'}
                </button>
            </div>
          </div>
        </div>
      )}
    </div>
  )
}
