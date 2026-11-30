import { useEffect, useRef, useState } from 'react'
import { ChevronDown, Eye, EyeOff, LockKeyhole, LogIn, Mail, UserPlus, UserRound } from 'lucide-react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { useApp } from '../../contexts/AppContext'
import AuthLayout from '../../components/AuthLayout'

export default function AuthPage() {
  const location = useLocation()
  const navigate = useNavigate()
  const { login, register } = useApp()
  const isRegisterMode = location.pathname === '/register'
  const loginEmailRef = useRef(null)

  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [remember, setRemember] = useState(true)
  const [loginError, setLoginError] = useState('')
  const [isSubmitting, setIsSubmitting] = useState(false)

  const [name, setName] = useState('')
  const [regEmail, setRegEmail] = useState('')
  const [regPassword, setRegPassword] = useState('')
  const [showRegPassword, setShowRegPassword] = useState(false)
  const [agree, setAgree] = useState(false)
  const [regError, setRegError] = useState('')
  const [isRegistering, setIsRegistering] = useState(false)
  const [justRegistered, setJustRegistered] = useState(false)

  useEffect(() => {
    if (justRegistered && !isRegisterMode) loginEmailRef.current?.focus()
  }, [justRegistered, isRegisterMode])

  const handleToggle = () => {
    if (isRegisterMode) {
      setJustRegistered(false)
      navigate('/login', { replace: true })
    } else {
      navigate('/register')
    }
  }

  const handleLogin = async (event) => {
    event.preventDefault()
    setLoginError('')
    setIsSubmitting(true)
    try {
      await login({ email: email.trim(), password, remember })
      navigate('/home', { replace: true })
    } catch (submitError) {
      setLoginError(submitError.message || 'Unable to sign in. Please try again.')
    } finally {
      setIsSubmitting(false)
    }
  }

  const handleRegister = async (event) => {
    event.preventDefault()
    setRegError('')
    setIsRegistering(true)
    try {
      await register({ name: name.trim(), email: regEmail.trim(), password: regPassword })
      setJustRegistered(true)
      setName('')
      setRegEmail('')
      setRegPassword('')
      setAgree(false)
      setShowRegPassword(false)
      navigate('/login', { replace: true })
    } catch (submitError) {
      setRegError(submitError.message || 'Unable to create your account. Please try again.')
    } finally {
      setIsRegistering(false)
    }
  }

  return (
    <AuthLayout
      variant="register"
      title="Welcome to Rentify"
      description="Sign in, or create an account to rent the things you need, when you need them."
      footer={
        <span>
          {isRegisterMode ? 'Already have an account? ' : 'New to Rentify? '}
          <button
            type="button"
            className="auth-footer-toggle"
            onClick={handleToggle}
            aria-expanded={isRegisterMode}
            aria-controls={isRegisterMode ? 'login-pane' : 'register-pane'}
          >
            {isRegisterMode ? 'Sign in' : 'Create an account'}
            <ChevronDown size={15} aria-hidden="true" />
          </button>
        </span>
      }
    >
      <div
        id="login-pane"
        className={`auth-pane${isRegisterMode ? '' : ' is-active'}`}
        inert={isRegisterMode}
        aria-hidden={isRegisterMode}
      >
        <div className="auth-pane-inner">
          <form className="auth-form" onSubmit={handleLogin}>
            {justRegistered && !isRegisterMode && !loginError && (
              <div className="auth-success" role="status">Account created. Please sign in.</div>
            )}
            <div className="auth-field">
              <label htmlFor="login-email">Email address</label>
              <div className="auth-input-wrap">
                <Mail aria-hidden="true" />
                <input
                  ref={loginEmailRef}
                  className="auth-input"
                  id="login-email"
                  type="email"
                  autoComplete="email"
                  placeholder="you@example.com"
                  value={email}
                  onChange={(event) => { setEmail(event.target.value); setLoginError('') }}
                  required
                />
              </div>
            </div>

            <div className="auth-field">
              <label htmlFor="login-password">Password</label>
              <div className="auth-input-wrap">
                <LockKeyhole aria-hidden="true" />
                <input
                  className="auth-input"
                  id="login-password"
                  type={showPassword ? 'text' : 'password'}
                  autoComplete="current-password"
                  placeholder="Enter your password"
                  value={password}
                  onChange={(event) => { setPassword(event.target.value); setLoginError('') }}
                  required
                />
                <button
                  className="auth-password-toggle"
                  type="button"
                  aria-label={showPassword ? 'Hide password' : 'Show password'}
                  aria-pressed={showPassword}
                  onClick={() => setShowPassword((visible) => !visible)}
                >
                  {showPassword ? <EyeOff /> : <Eye />}
                </button>
              </div>
            </div>

            <div className="auth-options">
              <label className="auth-checkbox">
                <input type="checkbox" checked={remember} onChange={(event) => setRemember(event.target.checked)} />
                <span>Remember me</span>
              </label>
              <Link to="/forgot-password">Forgot password?</Link>
            </div>

            {loginError && <div className="auth-error" role="alert">{loginError}</div>}

            <button className="auth-submit" type="submit" disabled={isSubmitting}>
              <LogIn size={17} aria-hidden="true" />
              {isSubmitting ? 'Signing in…' : 'Sign in'}
            </button>

            <p className="auth-terms">By signing in, you agree to Rentify&apos;s terms and privacy policy.</p>
          </form>
        </div>
      </div>

      <div
        id="register-pane"
        className={`auth-pane${isRegisterMode ? ' is-active' : ''}`}
        inert={!isRegisterMode}
        aria-hidden={!isRegisterMode}
      >
        <div className="auth-pane-inner">
          <form className="auth-form" onSubmit={handleRegister}>
            <div className="auth-field">
              <label htmlFor="register-name">Full name</label>
              <div className="auth-input-wrap">
                <UserRound aria-hidden="true" />
                <input
                  className="auth-input"
                  id="register-name"
                  type="text"
                  autoComplete="name"
                  placeholder="Your name"
                  value={name}
                  onChange={(event) => { setName(event.target.value); setRegError('') }}
                  required
                />
              </div>
            </div>

            <div className="auth-field">
              <label htmlFor="register-email">Email address</label>
              <div className="auth-input-wrap">
                <Mail aria-hidden="true" />
                <input
                  className="auth-input"
                  id="register-email"
                  type="email"
                  autoComplete="email"
                  placeholder="you@example.com"
                  value={regEmail}
                  onChange={(event) => { setRegEmail(event.target.value); setRegError('') }}
                  required
                />
              </div>
            </div>

            <div className="auth-field">
              <label htmlFor="register-password">Password</label>
              <div className="auth-input-wrap">
                <LockKeyhole aria-hidden="true" />
                <input
                  className="auth-input"
                  id="register-password"
                  type={showRegPassword ? 'text' : 'password'}
                  autoComplete="new-password"
                  minLength={6}
                  placeholder="At least 6 characters"
                  value={regPassword}
                  onChange={(event) => { setRegPassword(event.target.value); setRegError('') }}
                  required
                />
                <button
                  className="auth-password-toggle"
                  type="button"
                  aria-label={showRegPassword ? 'Hide password' : 'Show password'}
                  aria-pressed={showRegPassword}
                  onClick={() => setShowRegPassword((visible) => !visible)}
                >
                  {showRegPassword ? <EyeOff /> : <Eye />}
                </button>
              </div>
            </div>

            <label className="auth-checkbox">
              <input type="checkbox" checked={agree} onChange={(event) => setAgree(event.target.checked)} required />
              <span>I agree to Rentify&apos;s terms of service and privacy policy.</span>
            </label>

            {regError && <div className="auth-error" role="alert">{regError}</div>}

            <button className="auth-submit" type="submit" disabled={isRegistering}>
              <UserPlus size={17} aria-hidden="true" />
              {isRegistering ? 'Creating account…' : 'Create account'}
            </button>
          </form>
        </div>
      </div>
    </AuthLayout>
  )
}
