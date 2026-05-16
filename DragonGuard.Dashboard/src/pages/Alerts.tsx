import { useEffect, useState, useRef } from 'react'
import { getEvents, getDevices } from '../api/client'
import { Bell, Lock, UserCheck, UserX, Snowflake, ShieldOff } from 'lucide-react'
import { formatDistanceToNow, format } from 'date-fns'

interface Event {
  id: number
  device_id: string
  event_type: string
  timestamp: string
  agent_version: string
}
interface Device { id: string; name: string }

const ALERT_CONFIG: Record<string, { icon: React.ReactNode; label: string; severity: 'high' | 'medium' | 'low'; color: string; bg: string; border: string }> = {
  proximitylock: { icon: <Lock size={16} />, label: 'Workstation Locked', severity: 'high', color: '#c0392b', bg: '#fdf2f1', border: '#fac5c0' },
  ownerdeparted: { icon: <UserX size={16} />, label: 'Owner Departed', severity: 'medium', color: '#b45309', bg: '#fffbeb', border: '#fde68a' },
  ownerreturned: { icon: <UserCheck size={16} />, label: 'Owner Returned', severity: 'low', color: '#1a7f4b', bg: '#edfaf3', border: '#a7f0c4' },
  device_frozen: { icon: <Snowflake size={16} />, label: 'Device Frozen', severity: 'high', color: '#c0392b', bg: '#fdf2f1', border: '#fac5c0' },
  device_unfrozen: { icon: <ShieldOff size={16} />, label: 'Device Unfrozen', severity: 'low', color: '#1d4ed8', bg: '#eff6ff', border: '#bfdbfe' },
}

export default function Alerts() {
  const [events, setEvents] = useState<Event[]>([])
  const [devices, setDevices] = useState<Device[]>([])
  const [loading, setLoading] = useState(true)
  const [lastCheck, setLastCheck] = useState(new Date())
  const intervalRef = useRef<ReturnType<typeof setInterval>>()

  const load = async (silent = false) => {
    if (!silent) setLoading(true)
    try {
      const [evRes, devRes] = await Promise.all([
        getEvents({ page_size: 50 }),
        getDevices()
      ])
      setEvents(evRes.data.events)
      setDevices(devRes.data)
      setLastCheck(new Date())
    } finally {
      if (!silent) setLoading(false)
    }
  }

  useEffect(() => {
    load()
    intervalRef.current = setInterval(() => load(true), 15000)
    return () => clearInterval(intervalRef.current)
  }, [])

  const deviceName = (id: string) => devices.find((d) => d.id === id)?.name || id.slice(0, 14) + '…'

  const highSeverity = events.filter((e) => ALERT_CONFIG[e.event_type]?.severity === 'high')
  const recent24h = events.filter((e) => {
    const diff = Date.now() - new Date(e.timestamp).getTime()
    return diff < 24 * 60 * 60 * 1000
  })

  return (
    <div style={styles.root}>
      <div style={styles.header} className="fade-up">
        <div>
          <h1 style={styles.title}>Alert Inbox</h1>
          <p style={styles.subtitle}>
            Auto-refreshes every 15s · Last updated {formatDistanceToNow(lastCheck, { addSuffix: true })}
          </p>
        </div>
        <div style={styles.liveIndicator}>
          <span style={styles.liveDot} />
          Live
        </div>
      </div>

      <div style={styles.summaryRow} className="fade-up fade-up-1">
        <StatCard label="Critical alerts (24h)" value={highSeverity.filter(e => {
          const diff = Date.now() - new Date(e.timestamp).getTime()
          return diff < 24 * 60 * 60 * 1000
        }).length} accent="#c0392b" bg="#fdf2f1" />
        <StatCard label="Total events (24h)" value={recent24h.length} accent="#0f1117" bg="#f7f8fa" />
        <StatCard label="Lock events" value={events.filter(e => e.event_type === 'proximitylock').length} accent="#b45309" bg="#fffbeb" />
      </div>

      {loading ? (
        <div style={styles.loadingWrap}>
          <div style={{ width: 22, height: 22, border: '2px solid #e4e6eb', borderTopColor: '#0f1117', borderRadius: '50%', animation: 'spin 0.7s linear infinite' }} />
        </div>
      ) : events.length === 0 ? (
        <div style={styles.empty} className="fade-up fade-up-2">
          <Bell size={32} strokeWidth={1} color="#c8ccd4" />
          <p style={styles.emptyText}>No alerts yet</p>
          <p style={styles.emptySubText}>Security events will appear here in real time</p>
        </div>
      ) : (
        <div style={styles.feed} className="fade-up fade-up-2">
          {events.map((ev) => {
            const cfg = ALERT_CONFIG[ev.event_type] || {
              icon: <Bell size={16} />, label: ev.event_type, severity: 'low',
              color: '#3d4149', bg: '#f7f8fa', border: '#e4e6eb'
            }
            return (
              <div key={ev.id} style={{ ...styles.alertCard, borderLeft: `3px solid ${cfg.color}`, background: cfg.bg }}>
                <div style={{ ...styles.alertIcon, color: cfg.color }}>
                  {cfg.icon}
                </div>
                <div style={styles.alertBody}>
                  <div style={styles.alertTop}>
                    <span style={{ ...styles.alertLabel, color: cfg.color }}>{cfg.label}</span>
                    <SeverityBadge severity={cfg.severity} />
                  </div>
                  <div style={styles.alertDevice}>
                    Device: <strong>{deviceName(ev.device_id)}</strong>
                  </div>
                </div>
                <div style={styles.alertTime}>
                  <div style={styles.alertTimeMain}>{formatDistanceToNow(new Date(ev.timestamp), { addSuffix: true })}</div>
                  <div style={styles.alertTimeSub}>{format(new Date(ev.timestamp), 'HH:mm:ss')}</div>
                </div>
              </div>
            )
          })}
        </div>
      )}
    </div>
  )
}

function SeverityBadge({ severity }: { severity: 'high' | 'medium' | 'low' }) {
  const map = {
    high: { label: 'High', color: '#c0392b', bg: '#fbe9e7' },
    medium: { label: 'Medium', color: '#b45309', bg: '#fef3c7' },
    low: { label: 'Low', color: '#1a7f4b', bg: '#d1fae5' },
  }
  const s = map[severity]
  return (
    <span style={{ padding: '2px 8px', borderRadius: 20, fontSize: '0.7rem', fontWeight: 600, color: s.color, background: s.bg, letterSpacing: '0.04em' }}>
      {s.label}
    </span>
  )
}

function StatCard({ label, value, accent, bg }: { label: string; value: number; accent: string; bg: string }) {
  return (
    <div style={{ background: bg, borderRadius: 8, padding: '18px 22px', border: '1px solid #e4e6eb' }}>
      <div style={{ fontSize: '1.8rem', fontWeight: 600, color: accent, letterSpacing: '-0.03em' }}>{value}</div>
      <div style={{ fontSize: '0.78rem', color: '#7c8190', marginTop: 2, fontWeight: 500 }}>{label}</div>
    </div>
  )
}

const styles: Record<string, React.CSSProperties> = {
  root: { display: 'flex', flexDirection: 'column', gap: 20 },
  header: { display: 'flex', alignItems: 'flex-start', justifyContent: 'space-between' },
  title: { fontSize: '1.5rem', fontWeight: 600, color: '#0f1117', letterSpacing: '-0.02em' },
  subtitle: { fontSize: '0.82rem', color: '#7c8190', marginTop: 2 },
  liveIndicator: {
    display: 'flex', alignItems: 'center', gap: 7,
    padding: '6px 14px', background: '#edfaf3', border: '1px solid #a7f0c4',
    borderRadius: 20, fontSize: '0.8rem', fontWeight: 500, color: '#1a7f4b',
  },
  liveDot: {
    width: 7, height: 7, borderRadius: '50%', background: '#1a7f4b',
    display: 'inline-block', animation: 'pulse-dot 1.5s infinite',
  },
  summaryRow: { display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: 12 },
  loadingWrap: { display: 'flex', alignItems: 'center', justifyContent: 'center', padding: '80px' },
  empty: {
    display: 'flex', flexDirection: 'column', alignItems: 'center',
    padding: '80px', background: '#fff', borderRadius: 8, border: '1px solid #e4e6eb', gap: 8,
  },
  emptyText: { fontSize: '0.95rem', fontWeight: 600, color: '#0f1117', marginTop: 4 },
  emptySubText: { fontSize: '0.82rem', color: '#7c8190' },
  feed: { display: 'flex', flexDirection: 'column', gap: 8 },
  alertCard: {
    display: 'flex', alignItems: 'center', gap: 16,
    padding: '14px 18px', borderRadius: 8, border: '1px solid #e4e6eb',
    transition: 'box-shadow 150ms ease',
  },
  alertIcon: { flexShrink: 0 },
  alertBody: { flex: 1, display: 'flex', flexDirection: 'column', gap: 4 },
  alertTop: { display: 'flex', alignItems: 'center', gap: 10 },
  alertLabel: { fontSize: '0.875rem', fontWeight: 600 },
  alertDevice: { fontSize: '0.8rem', color: '#7c8190' },
  alertTime: { textAlign: 'right', flexShrink: 0 },
  alertTimeMain: { fontSize: '0.8rem', color: '#3d4149', fontWeight: 500 },
  alertTimeSub: { fontSize: '0.75rem', color: '#7c8190', fontFamily: "'DM Mono', monospace", marginTop: 2 },
}
