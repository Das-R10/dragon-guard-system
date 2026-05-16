import { useEffect, useState } from 'react'
import { getDevices, getEvents } from '../api/client'
import { Activity, Filter, ChevronLeft, ChevronRight } from 'lucide-react'
import { format } from 'date-fns'

interface Event {
  id: number
  device_id: string
  event_type: string
  timestamp: string
  agent_version: string
}

interface Device { id: string; name: string }

const EVENT_LABELS: Record<string, { label: string; color: string; bg: string }> = {
  proximitylock:   { label: 'Proximity Lock',  color: '#c0392b', bg: '#fdf2f1' },
  ownerreturned:   { label: 'Owner Returned',  color: '#1a7f4b', bg: '#edfaf3' },
  ownerdeparted:   { label: 'Owner Departed',  color: '#b45309', bg: '#fffbeb' },
  device_frozen:   { label: 'Device Frozen',   color: '#c0392b', bg: '#fdf2f1' },
  device_unfrozen: { label: 'Device Unfrozen', color: '#1d4ed8', bg: '#eff6ff' },
}

export default function Events() {
  const [events, setEvents] = useState<Event[]>([])
  const [devices, setDevices] = useState<Device[]>([])
  const [total, setTotal] = useState(0)
  const [page, setPage] = useState(1)
  const [filterDevice, setFilterDevice] = useState('')
  const [filterType, setFilterType] = useState('')
  const [loading, setLoading] = useState(true)
  const PAGE_SIZE = 20

  const load = async () => {
    setLoading(true)
    try {
      const [evRes, devRes] = await Promise.all([
        getEvents({ device_id: filterDevice || undefined, event_type: filterType || undefined, page, page_size: PAGE_SIZE }),
        getDevices()
      ])
      setEvents(evRes.data.events)
      setTotal(evRes.data.total)
      setDevices(devRes.data)
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => { load() }, [page, filterDevice, filterType])

  const deviceName = (id: string) => devices.find((d) => d.id === id)?.name || id.slice(0, 12) + '…'
  const totalPages = Math.ceil(total / PAGE_SIZE)

  return (
    <div style={styles.root}>
      <div style={styles.header} className="fade-up">
        <div>
          <h1 style={styles.title}>Event Log</h1>
          <p style={styles.subtitle}>{total} total events</p>
        </div>
      </div>

      <div style={styles.filters} className="fade-up fade-up-1">
        <Filter size={14} color="#7c8190" />
        <select style={styles.select} value={filterDevice} onChange={(e) => { setFilterDevice(e.target.value); setPage(1) }}>
          <option value="">All devices</option>
          {devices.map((d) => <option key={d.id} value={d.id}>{d.name || d.id.slice(0, 12)}</option>)}
        </select>
        <select style={styles.select} value={filterType} onChange={(e) => { setFilterType(e.target.value); setPage(1) }}>
          <option value="">All event types</option>
          {Object.entries(EVENT_LABELS).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}
        </select>
        {(filterDevice || filterType) && (
          <button style={styles.clearBtn} onClick={() => { setFilterDevice(''); setFilterType(''); setPage(1) }}>
            Clear filters
          </button>
        )}
      </div>

      <div style={styles.tableWrap} className="fade-up fade-up-2">
        {loading ? (
          <div style={styles.loadingRow}>
            <div style={{ width: 20, height: 20, border: '2px solid #e4e6eb', borderTopColor: '#0f1117', borderRadius: '50%', animation: 'spin 0.7s linear infinite' }} />
          </div>
        ) : events.length === 0 ? (
          <div style={styles.empty}>
            <Activity size={28} strokeWidth={1} color="#c8ccd4" />
            <p style={{ fontSize: '0.9rem', color: '#7c8190', marginTop: 8 }}>No events found</p>
          </div>
        ) : (
          <table style={styles.table}>
            <thead>
              <tr>
                {['Event', 'Device', 'Timestamp', 'Agent'].map((h) => (
                  <th key={h} style={styles.th}>{h}</th>
                ))}
              </tr>
            </thead>
            <tbody>
              {events.map((ev, i) => {
                const meta = EVENT_LABELS[ev.event_type] || { label: ev.event_type, color: '#3d4149', bg: '#f7f8fa' }
                return (
                  <tr key={ev.id} style={{ background: i % 2 === 0 ? '#fff' : '#fafbfc' }}>
                    <td style={styles.td}>
                      <span style={{ ...styles.eventBadge, color: meta.color, background: meta.bg }}>
                        {meta.label}
                      </span>
                    </td>
                    <td style={{ ...styles.td, fontFamily: "'DM Mono', monospace", fontSize: '0.78rem', color: '#3d4149' }}>
                      {deviceName(ev.device_id)}
                    </td>
                    <td style={{ ...styles.td, color: '#7c8190', fontSize: '0.82rem' }}>
                      {format(new Date(ev.timestamp), 'MMM d, yyyy · HH:mm:ss')}
                    </td>
                    <td style={{ ...styles.td, color: '#7c8190', fontSize: '0.78rem', fontFamily: "'DM Mono', monospace" }}>
                      v{ev.agent_version}
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        )}
      </div>

      {totalPages > 1 && (
        <div style={styles.pagination} className="fade-up fade-up-3">
          <span style={styles.pageInfo}>
            Page {page} of {totalPages} · {total} events
          </span>
          <div style={styles.pageButtons}>
            <button style={styles.pageBtn} onClick={() => setPage((p) => Math.max(1, p - 1))} disabled={page === 1}>
              <ChevronLeft size={15} />
            </button>
            <button style={styles.pageBtn} onClick={() => setPage((p) => Math.min(totalPages, p + 1))} disabled={page === totalPages}>
              <ChevronRight size={15} />
            </button>
          </div>
        </div>
      )}
    </div>
  )
}

const styles: Record<string, React.CSSProperties> = {
  root: { display: 'flex', flexDirection: 'column', gap: 20 },
  header: { display: 'flex', alignItems: 'flex-start', justifyContent: 'space-between' },
  title: { fontSize: '1.5rem', fontWeight: 600, color: '#0f1117', letterSpacing: '-0.02em' },
  subtitle: { fontSize: '0.85rem', color: '#7c8190', marginTop: 2 },
  filters: {
    display: 'flex', alignItems: 'center', gap: 10,
    padding: '12px 16px', background: '#fff', borderRadius: 8, border: '1px solid #e4e6eb',
  },
  select: {
    padding: '6px 10px', border: '1px solid #e4e6eb', borderRadius: 6,
    fontSize: '0.82rem', color: '#3d4149', background: '#f7f8fa', cursor: 'pointer',
    fontFamily: "'DM Sans', sans-serif",
  },
  clearBtn: {
    padding: '5px 10px', background: 'none', border: 'none',
    fontSize: '0.8rem', color: '#c0392b', cursor: 'pointer', fontWeight: 500,
  },
  tableWrap: {
    background: '#fff', borderRadius: 8, border: '1px solid #e4e6eb',
    overflow: 'hidden', boxShadow: '0 1px 3px rgba(0,0,0,0.04)',
  },
  table: { width: '100%', borderCollapse: 'collapse' },
  th: {
    padding: '11px 16px', textAlign: 'left', fontSize: '0.75rem',
    fontWeight: 600, color: '#7c8190', letterSpacing: '0.05em',
    textTransform: 'uppercase', borderBottom: '1px solid #e4e6eb',
    background: '#f7f8fa',
  },
  td: { padding: '12px 16px', fontSize: '0.85rem', borderBottom: '1px solid #f0f1f5' },
  eventBadge: {
    display: 'inline-block', padding: '3px 10px', borderRadius: 20,
    fontSize: '0.75rem', fontWeight: 500,
  },
  loadingRow: {
    display: 'flex', alignItems: 'center', justifyContent: 'center',
    padding: '60px',
  },
  empty: {
    display: 'flex', flexDirection: 'column', alignItems: 'center',
    justifyContent: 'center', padding: '60px',
  },
  pagination: {
    display: 'flex', alignItems: 'center', justifyContent: 'space-between',
  },
  pageInfo: { fontSize: '0.82rem', color: '#7c8190' },
  pageButtons: { display: 'flex', gap: 6 },
  pageBtn: {
    display: 'flex', alignItems: 'center', justifyContent: 'center',
    width: 32, height: 32, background: '#fff', border: '1px solid #e4e6eb',
    borderRadius: 6, cursor: 'pointer', color: '#3d4149',
  },
}
