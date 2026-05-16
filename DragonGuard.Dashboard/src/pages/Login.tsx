import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { login } from '../api/client'
import { Shield, AlertCircle } from 'lucide-react'

export default function Login() {
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [totpCode, setTotpCode] = useState('')
  const [needsTotp, setNeedsTotp] = useState(false)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setLoading(true)
    setError('')
    try {
      const res = await login(email, password, needsTotp ? totpCode : undefined)
      const { access_token, totp_enabled } = res.data
      if (!needsTotp && totp_enabled) {
        setNeedsTotp(true)
        setLoading(false)
        return
      }
      localStorage.setItem('dg_token', access_token)
      navigate('/fleet')
    } catch (err: any) {
      const detail = err.response?.data?.detail || 'Authentication failed'
      if (detail === 'TOTP code required') {
        setNeedsTotp(true)
      } else {
        setError(detail)
      }
    } finally {
      setLoading(false)
    }
  }

  return (
    <div style={styles.root}>
      <div style={styles.left}>
        <div style={styles.leftInner}>
          <div style={styles.brand}>
            <Shield size={28} strokeWidth={1.5} color="#c0392b" />
            <span style={styles.brandName}>DragonGuard</span>
          </div>
          <div style={styles.heroText}>
            <h1 style={styles.heroH1}>
              Physical presence.<br />
              <span style={styles.heroAccent}>Enforced.</span>
            </h1>
            <p style={styles.heroSub}>
              Enterprise proximity security for Windows fleets. Auto-lock,
              audit-ready event logs, and remote freeze — all in one platform.
            </p>
          </div>
          <div style={styles.stats}>
            {[
              { val: '~10s', label: 'Departure detection' },
              { val: '60s', label: 'Heartbeat interval' },
              { val: 'SOC2', label: 'Compliance ready' },
            ].map((s) => (
              <div key={s.label} style={styles.stat}>
                <div style={styles.statVal}>{s.val}</div>
                <div style={styles.statLabel}>{s.label}</div>
              </div>
            ))}
          </div>
        </div>
      </div>

      <div style={styles.right}>
        <div style={styles.card}>
          <div style={styles.cardHeader}>
            <h2 style={styles.cardTitle}>Security Console</h2>
            <p style={styles.cardSub}>Sign in to manage your fleet</p>
          </div>

          <form onSubmit={handleSubmit} style={styles.form}>
            {!needsTotp ? (
              <>
                <Field label="Email address">
                  <input
                    style={styles.input}
                    type="email"
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    placeholder="admin@company.com"
                    required
                    autoFocus
                  />
                </Field>
                <Field label="Password">
                  <input
                    style={styles.input}
                    type="password"
                    value={password}
                    onChange={(e) => setPassword(e.target.value)}
                    placeholder="••••••••"
                    required
                  />
                </Field>
              </>
            ) : (
              <Field label="Authenticator code">
                <input
                  style={{ ...styles.input, letterSpacing: '0.2em', textAlign: 'center', fontSize: '1.2rem' }}
                  type="text"
                  value={totpCode}
                  onChange={(e) => setTotpCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
                  placeholder="000000"
                  maxLength={6}
                  autoFocus
                  required
                />
                <p style={styles.totpHint}>Enter the 6-digit code from your authenticator app</p>
              </Field>
            )}

            {error && (
              <div style={styles.errorBox}>
                <AlertCircle size={15} />
                <span>{error}</span>
              </div>
            )}

            <button style={{ ...styles.btn, opacity: loading ? 0.7 : 1 }} type="submit" disabled={loading}>
              {loading ? 'Authenticating…' : needsTotp ? 'Verify & Sign In' : 'Sign In'}
            </button>
          </form>

          <p style={styles.footer}>
            DragonGuard v1.0 · Enterprise Security Platform
          </p>
        </div>
      </div>
    </div>
  )
}

function Field({ label, children }: { label: string; children: React.ReactNode }) {
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
      <label style={{ fontSize: '0.8rem', fontWeight: 500, color: '#3d4149', letterSpacing: '0.02em' }}>
        {label}
      </label>
      {children}
    </div>
  )
}

const styles: Record<string, React.CSSProperties> = {
  root: {
    display: 'flex',
    minHeight: '100vh',
    background: '#fff',
  },
  left: {
    flex: 1,
    background: '#0f1117',
    display: 'flex',
    alignItems: 'center',
    padding: '60px',
    position: 'relative',
    overflow: 'hidden',
  },
  leftInner: {
    display: 'flex',
    flexDirection: 'column',
    gap: 48,
    maxWidth: 480,
    position: 'relative',
    zIndex: 1,
  },
  brand: {
    display: 'flex',
    alignItems: 'center',
    gap: 10,
  },
  brandName: {
    fontSize: '1.1rem',
    fontWeight: 600,
    color: '#fff',
    letterSpacing: '-0.01em',
  },
  heroText: {
    display: 'flex',
    flexDirection: 'column',
    gap: 16,
  },
  heroH1: {
    fontSize: '3rem',
    fontFamily: "'Instrument Serif', serif",
    fontWeight: 400,
    color: '#fff',
    lineHeight: 1.15,
    letterSpacing: '-0.02em',
  },
  heroAccent: {
    color: '#c0392b',
    fontStyle: 'italic',
  },
  heroSub: {
    fontSize: '0.95rem',
    color: '#7c8190',
    lineHeight: 1.7,
  },
  stats: {
    display: 'flex',
    gap: 32,
    borderTop: '1px solid #1e2028',
    paddingTop: 32,
  },
  stat: {
    display: 'flex',
    flexDirection: 'column',
    gap: 4,
  },
  statVal: {
    fontSize: '1.4rem',
    fontWeight: 600,
    color: '#fff',
    letterSpacing: '-0.02em',
  },
  statLabel: {
    fontSize: '0.75rem',
    color: '#7c8190',
    letterSpacing: '0.03em',
  },
  right: {
    width: 480,
    display: 'flex',
    alignItems: 'center',
    justifyContent: 'center',
    padding: '40px',
    background: '#f7f8fa',
  },
  card: {
    width: '100%',
    maxWidth: 380,
    background: '#fff',
    borderRadius: 12,
    padding: '40px 36px',
    boxShadow: '0 4px 24px rgba(0,0,0,0.08)',
    border: '1px solid #e4e6eb',
  },
  cardHeader: {
    marginBottom: 28,
  },
  cardTitle: {
    fontSize: '1.3rem',
    fontWeight: 600,
    color: '#0f1117',
    letterSpacing: '-0.02em',
  },
  cardSub: {
    fontSize: '0.85rem',
    color: '#7c8190',
    marginTop: 4,
  },
  form: {
    display: 'flex',
    flexDirection: 'column',
    gap: 18,
  },
  input: {
    width: '100%',
    padding: '10px 14px',
    border: '1px solid #e4e6eb',
    borderRadius: 6,
    fontSize: '0.9rem',
    color: '#0f1117',
    background: '#fff',
  },
  btn: {
    width: '100%',
    padding: '11px',
    background: '#0f1117',
    color: '#fff',
    borderRadius: 6,
    fontSize: '0.9rem',
    fontWeight: 500,
    marginTop: 4,
    letterSpacing: '0.01em',
  },
  errorBox: {
    display: 'flex',
    alignItems: 'center',
    gap: 8,
    padding: '10px 14px',
    background: '#fdf2f1',
    border: '1px solid #fac5c0',
    borderRadius: 6,
    fontSize: '0.85rem',
    color: '#c0392b',
  },
  totpHint: {
    fontSize: '0.78rem',
    color: '#7c8190',
    marginTop: 4,
  },
  footer: {
    textAlign: 'center',
    fontSize: '0.75rem',
    color: '#c8ccd4',
    marginTop: 28,
  },
}
