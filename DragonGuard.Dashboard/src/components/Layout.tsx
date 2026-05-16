import { Outlet, NavLink, useNavigate } from 'react-router-dom'
import { Shield, Monitor, Activity, Bell, LogOut } from 'lucide-react'

export default function Layout() {
  const navigate = useNavigate()

  const handleLogout = () => {
    localStorage.removeItem('dg_token')
    navigate('/login')
  }

  return (
    <div style={styles.root}>
      <aside style={styles.sidebar}>
        <div style={styles.sidebarTop}>
          <div style={styles.brand}>
            <Shield size={20} strokeWidth={1.5} color="#c0392b" />
            <span style={styles.brandName}>DragonGuard</span>
          </div>
          <nav style={styles.nav}>
            <NavItem to="/fleet" icon={<Monitor size={16} />} label="Fleet" />
            <NavItem to="/events" icon={<Activity size={16} />} label="Events" />
            <NavItem to="/alerts" icon={<Bell size={16} />} label="Alerts" />
          </nav>
        </div>
        <button style={styles.logout} onClick={handleLogout}>
          <LogOut size={15} />
          <span>Sign out</span>
        </button>
      </aside>

      <main style={styles.main}>
        <Outlet />
      </main>
    </div>
  )
}

function NavItem({ to, icon, label }: { to: string; icon: React.ReactNode; label: string }) {
  return (
    <NavLink
      to={to}
      style={({ isActive }) => ({
        ...styles.navItem,
        background: isActive ? '#f0f1f5' : 'transparent',
        color: isActive ? '#0f1117' : '#7c8190',
        fontWeight: isActive ? 500 : 400,
      })}
    >
      {icon}
      <span>{label}</span>
    </NavLink>
  )
}

const styles: Record<string, React.CSSProperties> = {
  root: {
    display: 'flex',
    minHeight: '100vh',
    background: '#f7f8fa',
  },
  sidebar: {
    width: 220,
    background: '#fff',
    borderRight: '1px solid #e4e6eb',
    display: 'flex',
    flexDirection: 'column',
    justifyContent: 'space-between',
    padding: '24px 0',
    position: 'fixed',
    top: 0,
    left: 0,
    bottom: 0,
    zIndex: 100,
  },
  sidebarTop: {
    display: 'flex',
    flexDirection: 'column',
    gap: 32,
  },
  brand: {
    display: 'flex',
    alignItems: 'center',
    gap: 10,
    padding: '0 20px',
  },
  brandName: {
    fontSize: '0.95rem',
    fontWeight: 600,
    color: '#0f1117',
    letterSpacing: '-0.01em',
  },
  nav: {
    display: 'flex',
    flexDirection: 'column',
    gap: 2,
    padding: '0 10px',
  },
  navItem: {
    display: 'flex',
    alignItems: 'center',
    gap: 10,
    padding: '9px 12px',
    borderRadius: 6,
    fontSize: '0.875rem',
    transition: 'all 150ms ease',
    cursor: 'pointer',
  },
  logout: {
    display: 'flex',
    alignItems: 'center',
    gap: 8,
    padding: '9px 22px',
    fontSize: '0.85rem',
    color: '#7c8190',
    background: 'none',
    border: 'none',
    cursor: 'pointer',
    transition: 'color 150ms ease',
  },
  main: {
    marginLeft: 220,
    flex: 1,
    padding: '36px 40px',
    minHeight: '100vh',
  },
}
