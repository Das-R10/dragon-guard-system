import { Routes, Route, Navigate } from 'react-router-dom'
import Login from './pages/Login'
import Layout from './components/Layout'
import Fleet from './pages/Fleet'
import Events from './pages/Events'
import Alerts from './pages/Alerts'

function PrivateRoute({ children }: { children: React.ReactNode }) {
  const token = localStorage.getItem('dg_token')
  return token ? <>{children}</> : <Navigate to="/login" replace />
}

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<Login />} />
      <Route
        path="/"
        element={
          <PrivateRoute>
            <Layout />
          </PrivateRoute>
        }
      >
        <Route index element={<Navigate to="/fleet" replace />} />
        <Route path="fleet" element={<Fleet />} />
        <Route path="events" element={<Events />} />
        <Route path="alerts" element={<Alerts />} />
      </Route>
      <Route path="*" element={<Navigate to="/" replace />} />
    </Routes>
  )
}
