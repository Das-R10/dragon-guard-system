import { useEffect, useState } from 'react'
import { getDevices, freezeDevice, unfreezeDevice } from '../api/client'
import { Monitor, Wifi, WifiOff, Lock, Unlock, RefreshCw, AlertTriangle } from 'lucide-react'
import { formatDistanceToNow } from 'date-fns'

interface Device {
  id: string
  name: string
  agent_version: string
  last_heartbeat: string | null
  online: boolean
  is_frozen: boolean
  created_at: string
}

export default function Fleet() {
  const [devices, setDevices] = useState<Device[]>([])
  const [loading, setLoading] = useState(true)
  const [error, setError] = useState('')
  const [freezeModal, setFreezeModal] = useState<Device | null>(null)
  const [totpCode, setTotpCode] = useState('')
  const [freezeLoading, setFreezeLoading] = useState(false)
  const [freezeError, setFreezeError] = useState('')

  const load = async () => {
    try {
      const res = await getDevices()
      setDevices(res.data)
    } catch {
      setError('Failed to load devices')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { load() }, [])

  const handleFreeze = async () => {
    if (!freezeModal) return
    setFreezeLoading(true)
    setFreezeError('')
    try {
      await freezeDevice(freezeModal.id, totpCode)
      setFreezeModal(null)
      setTotpCode('')
      load()
    } catch (err: any) {
      setFreezeError(err.response?.data?.detail || 'Failed to freeze device')
    } finally {
      setFreezeLoading(false)
    }
  }

  const handleUnfreeze = async (device: Device) => {
    try {
      await unfreezeDevice(device.id)
      load()
    } catch {}
  }

  const online = devices.filter((d) => d.online).length
  const frozen = devices.filter((d) => d.is_frozen).length

  if (loading) return <PageLoader />

  return (
    <div style={styles.root}>
      <div style={styles.header} className="fade-up">
        <div>
          <h1 style={styles.title}>Fleet</h1>
          <p style={styles.subtitle}>
            {devices.length} device{devices.length !== 1 ? 's' : ''} registered
          </p>
        </div>
        <button style={styles.refreshBtn} onClick={load}>
          <RefreshCw size={14} />
          Refresh
        </button>
      </div>

      <div style={styles.summaryRow} className="fade-up fade-up-1">
        <SummaryCard label="Total Devices" value={devices.length} color="ink" />
        <SummaryCard label="Online" value={online} color="green" />
        <SummaryCard label="Offline" value={devices.length - online} color="amber" />
        <SummaryCard label="Frozen" value={frozen} color="red" />
      </div>

      {error && <ErrorBanner message={error} />}

      {devices.length === 0 ? (
        <EmptyState
          icon={<Monitor size={32} strokeWidth={1} />}
          title="No devices registered"
          desc="Deploy the DragonGuard agent to start monitoring your fleet."
        />
      ) : (
        <div style={styles.grid} className="fade-up fade-up-2">
          {devices.map((device) => (
            <DeviceCard
              key={device.id}
              device={device}
              onFreeze={() => { setFreezeModal(device); setFreezeError(''); setTotpCode('') }}
              onUnfreeze={() => handleUnfreeze(device)}
            />
          ))}
        </div>
      )}

      {freezeModal && (
        <Modal onClose={() => setFreezeModal(null)}>
          <div style={styles.modalIcon}>
            <AlertTriangle size={24} color="#c0392b" />
          </div>
          <h3 style={styles.modalTitle}>Freeze Device</h3>
          <p style={styles.modalDesc}>
            This will lock <strong>{freezeModal.name}</strong> on next heartbeat.
            Enter your authenticator code to confirm.
          </p>
          <input
            style={styles.modalInput}
            type="text"
            value={totpCode}
            onChange={(e) => setTotpCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
            placeholder="000000"
            maxLength={6}
            autoFocus
          />
          {freezeError && <p style={styles.modalError}>{freezeError}</p>}
          <div style={styles.modalActions}>
            <button style={styles.modalCancel} onClick={() => setFreezeModal(null)}>Cancel</button>
            <button
              style={{ ...styles.modalConfirm, opacity: freezeLoading ? 0.7 : 1 }}
              onClick={handleFreeze}
              disabled={freezeLoading || totpCode.length < 6}
            >
              {freezeLoading ? 'Freezing…' : 'Freeze Device'}
            </button>
          </div>
        </Modal>
      )}
    </div>
  )
}

function DeviceCard({ device, onFreeze, onUnfreeze }: {
  device: Device
  onFreeze: () => void
  onUnfreeze: () => void
}) {
  return (
    <div style={{
      ...styles.card,
      borderTop: device.is_frozen ? '3px solid #c0392b' : device.online ? '3px solid #1a7f4b' : '3px solid #e4e6eb',
    }}>
      <div style={styles.cardTop}>
        <div style={styles.cardLeft}>
          <div style={styles.deviceIcon}>
            <Monitor size={18} strokeWidth={1.5} color="#3d4149" />
          </div>
          <div>
            <div style={styles.deviceName}>{device.name || 'Unknown Device'}</div>
            <div style={styles.deviceId}>{device.id.slice(0, 16)}…</div>
          </div>
        </div>
        <StatusBadge online={device.online} frozen={device.is_frozen} />
      </div>

      <div style={styles.cardMeta}>
        <MetaItem label="Agent" value={`v${device.agent_version}`} />
        <MetaItem
          label="Last seen"
          value={device.last_heartbeat
            ? formatDistanceToNow(new Date(device.last_heartbeat), { addSuffix: true })
            : 'Never'}
        />
        <MetaItem
          label="Registered"
          value={formatDistanceToNow(new Date(device.created_at), { addSuffix: true })}
        />
      </div>

      <div style={styles.cardActions}>
        {device.is_frozen ? (
          <button style={styles.unfreezeBtn} onClick={onUnfreeze}>
            <Unlock size={13} />
            Unfreeze
          </button>
        ) : (
          <button style={styles.freezeBtn} onClick={onFreeze}>
            <Lock size={13} />
            Freeze Device
          </button>
        )}
      </div>
    </div>
  )
}

function StatusBadge({ online, frozen }: { online: boolean; frozen: boolean }) {
  if (frozen) return (
    <span style={{ ...styles.badge, background: '#fdf2f1', color: '#c0392b', border: '1px solid #fac5c0' }}>
      <span style={{ ...styles.dot, background: '#c0392b' }} />
      Frozen
    </span>
  )
  if (online) return (
    <span style={{ ...styles.badge, background: '#edfaf3', color: '#1a7f4b', border: '1px solid #a7f0c4' }}>
      <span style={{ ...styles.dot, background: '#1a7f4b', animation: 'pulse-dot 2s infinite' }} />
      Online
    </span>
  )
  return (
    <span style={{ ...styles.badge, background: '#f7f8fa', color: '#7c8190', border: '1px solid #e4e6eb' }}>
      <WifiOff size={11} />
      Offline
    </span>
  )
}

function MetaItem({ label, value }: { label: string; value: string }) {
  return (
    <div style={styles.metaItem}>
      <span style={styles.metaLabel}>{label}</span>
      <span style={styles.metaValue}>{value}</span>
    </div>
  )
}

function SummaryCard({ label, value, color }: { label: string; value: number; color: string }) {
  const colorMap: Record<string, { bg: string; text: string }> = {
    ink: { bg: '#0f1117', text: '#fff' },
    green: { bg: '#edfaf3', text: '#1a7f4b' },
    amber: { bg: '#fffbeb', text: '#b45309' },
    red: { bg: '#fdf2f1', text: '#c0392b' },
  }
  const c = colorMap[color]
  return (
    <div style={{ ...styles.summaryCard, background: c.bg }}>
      <div style={{ ...styles.summaryVal, color: c.text }}>{value}</div>
      <div style={{ ...styles.summaryLabel, color: color === 'ink' ? '#7c8190' : c.text, opacity: color === 'ink' ? 1 : 0.7 }}>{label}</div>
    </div>
  )
}

function Modal({ children, onClose }: { children: React.ReactNode; onClose: () => void }) {
  return (
    <div style={styles.overlay} onClick={onClose}>
      <div style={styles.modal} onClick={(e) => e.stopPropagation()}>
        {children}
      </div>
    </div>
  )
}

function PageLoader() {
  return (
    <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'center', height: '60vh' }}>
      <div style={{ width: 24, height: 24, border: '2px solid #e4e6eb', borderTopColor: '#0f1117', borderRadius: '50%', animation: 'spin 0.7s linear infinite' }} />
    </div>
  )
}

function EmptyState({ icon, title, desc }: { icon: React.ReactNode; title: string; desc: string }) {
  return (
    <div style={styles.empty}>
      <div style={styles.emptyIcon}>{icon}</div>
      <div style={styles.emptyTitle}>{title}</div>
      <div style={styles.emptyDesc}>{desc}</div>
    </div>
  )
}

function ErrorBanner({ message }: { message: string }) {
  return (
    <div style={{ padding: '12px 16px', background: '#fdf2f1', border: '1px solid #fac5c0', borderRadius: 6, color: '#c0392b', fontSize: '0.85rem', marginBottom: 20 }}>
      {message}
    </div>
  )
}

const styles: Record<string, React.CSSProperties> = {
  root: { display: 'flex', flexDirection: 'column', gap: 24 },
  header: { display: 'flex', alignItems: 'flex-start', justifyContent: 'space-between' },
  title: { fontSize: '1.5rem', fontWeight: 600, color: '#0f1117', letterSpacing: '-0.02em' },
  subtitle: { fontSize: '0.85rem', color: '#7c8190', marginTop: 2 },
  refreshBtn: {
    display: 'flex', alignItems: 'center', gap: 6,
    padding: '8px 14px', background: '#fff', border: '1px solid #e4e6eb',
    borderRadius: 6, fontSize: '0.82rem', color: '#3d4149', fontWeight: 500,
  },
  summaryRow: { display: 'grid', gridTemplateColumns: 'repeat(4, 1fr)', gap: 12 },
  summaryCard: { borderRadius: 8, padding: '20px 22px' },
  summaryVal: { fontSize: '1.8rem', fontWeight: 600, letterSpacing: '-0.03em' },
  summaryLabel: { fontSize: '0.78rem', marginTop: 2, fontWeight: 500, letterSpacing: '0.02em' },
  grid: { display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(300px, 1fr))', gap: 16 },
  card: {
    background: '#fff', borderRadius: 8, border: '1px solid #e4e6eb',
    padding: '20px', display: 'flex', flexDirection: 'column', gap: 16,
    boxShadow: '0 1px 3px rgba(0,0,0,0.04)',
  },
  cardTop: { display: 'flex', alignItems: 'flex-start', justifyContent: 'space-between' },
  cardLeft: { display: 'flex', alignItems: 'center', gap: 12 },
  deviceIcon: {
    width: 36, height: 36, background: '#f7f8fa', borderRadius: 8,
    display: 'flex', alignItems: 'center', justifyContent: 'center',
    border: '1px solid #e4e6eb',
  },
  deviceName: { fontSize: '0.9rem', fontWeight: 600, color: '#0f1117' },
  deviceId: { fontSize: '0.75rem', color: '#7c8190', fontFamily: "'DM Mono', monospace", marginTop: 2 },
  badge: {
    display: 'inline-flex', alignItems: 'center', gap: 5,
    padding: '4px 10px', borderRadius: 20, fontSize: '0.75rem', fontWeight: 500,
  },
  dot: { width: 6, height: 6, borderRadius: '50%', flexShrink: 0 },
  cardMeta: { display: 'flex', flexDirection: 'column', gap: 6, padding: '12px 0', borderTop: '1px solid #f0f1f5', borderBottom: '1px solid #f0f1f5' },
  metaItem: { display: 'flex', justifyContent: 'space-between', alignItems: 'center' },
  metaLabel: { fontSize: '0.78rem', color: '#7c8190' },
  metaValue: { fontSize: '0.78rem', color: '#3d4149', fontWeight: 500 },
  cardActions: { display: 'flex', justifyContent: 'flex-end' },
  freezeBtn: {
    display: 'flex', alignItems: 'center', gap: 6,
    padding: '7px 14px', background: '#fdf2f1', color: '#c0392b',
    border: '1px solid #fac5c0', borderRadius: 6, fontSize: '0.8rem', fontWeight: 500,
  },
  unfreezeBtn: {
    display: 'flex', alignItems: 'center', gap: 6,
    padding: '7px 14px', background: '#edfaf3', color: '#1a7f4b',
    border: '1px solid #a7f0c4', borderRadius: 6, fontSize: '0.8rem', fontWeight: 500,
  },
  overlay: {
    position: 'fixed', inset: 0, background: 'rgba(0,0,0,0.4)',
    display: 'flex', alignItems: 'center', justifyContent: 'center', zIndex: 1000,
    animation: 'fadeIn 0.15s ease',
  },
  modal: {
    background: '#fff', borderRadius: 12, padding: '32px',
    width: 400, boxShadow: '0 20px 60px rgba(0,0,0,0.15)',
    display: 'flex', flexDirection: 'column', gap: 16,
    animation: 'fadeUp 0.2s ease',
  },
  modalIcon: { display: 'flex', justifyContent: 'center' },
  modalTitle: { fontSize: '1.1rem', fontWeight: 600, color: '#0f1117', textAlign: 'center' },
  modalDesc: { fontSize: '0.85rem', color: '#7c8190', textAlign: 'center', lineHeight: 1.6 },
  modalInput: {
    padding: '10px', border: '1px solid #e4e6eb', borderRadius: 6,
    fontSize: '1.2rem', textAlign: 'center', letterSpacing: '0.25em', fontFamily: "'DM Mono', monospace",
  },
  modalError: { fontSize: '0.82rem', color: '#c0392b', textAlign: 'center' },
  modalActions: { display: 'flex', gap: 10 },
  modalCancel: {
    flex: 1, padding: '10px', background: '#f7f8fa', border: '1px solid #e4e6eb',
    borderRadius: 6, fontSize: '0.875rem', color: '#3d4149', fontWeight: 500,
  },
  modalConfirm: {
    flex: 1, padding: '10px', background: '#c0392b', border: 'none',
    borderRadius: 6, fontSize: '0.875rem', color: '#fff', fontWeight: 500,
  },
  empty: {
    display: 'flex', flexDirection: 'column', alignItems: 'center',
    justifyContent: 'center', padding: '80px 40px', gap: 12,
    background: '#fff', borderRadius: 8, border: '1px solid #e4e6eb',
  },
  emptyIcon: { color: '#c8ccd4' },
  emptyTitle: { fontSize: '1rem', fontWeight: 600, color: '#0f1117' },
  emptyDesc: { fontSize: '0.85rem', color: '#7c8190', textAlign: 'center', maxWidth: 320 },
}
