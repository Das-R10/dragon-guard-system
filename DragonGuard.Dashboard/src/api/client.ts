import axios from 'axios'

// Use relative URL - backend serves dashboard and API from same origin
const api = axios.create({ baseURL: '' })

api.interceptors.request.use((config) => {
  const token = localStorage.getItem('dg_token')
  if (token) config.headers.Authorization = `Bearer ${token}`
  return config
})

api.interceptors.response.use(
  (r) => r,
  (err) => {
    if (err.response?.status === 401) {
      localStorage.removeItem('dg_token')
      window.location.href = '/login'
    }
    return Promise.reject(err)
  }
)

export default api

// Auth
export const login = (email: string, password: string, totp_code?: string) =>
  api.post('/auth/login', { email, password, totp_code })

export const setupTOTP = () => api.post('/auth/totp/setup')
export const verifyTOTP = (code: string) =>
  api.post(`/auth/totp/verify?code=${code}`)

// Dashboard
export const getDevices = () => api.get('/dashboard/devices')
export const getEvents = (params?: {
  device_id?: string
  event_type?: string
  page?: number
  page_size?: number
}) => api.get('/dashboard/events', { params })

// Device actions
export const freezeDevice = (device_id: string, totp_code: string) =>
  api.post(`/dashboard/device/${device_id}/freeze?totp_code=${totp_code}`)
export const unfreezeDevice = (device_id: string) =>
  api.post(`/dashboard/device/${device_id}/unfreeze`)
