import { Navigate, Route, Routes } from 'react-router-dom'
import AuthProvider from './auth/AuthProvider.jsx'
import AuthForm from './auth/AuthForm.jsx'
import { useAuth } from './auth/AuthContext.js'
import './App.css'

function Account() {
  const { user, logout } = useAuth()
  return <section className="card account-card">
    <p className="eyebrow">Minu konto</p>
    <h1>Tere, {user.displayName}!</h1>
    <dl><div><dt>E-post</dt><dd>{user.email}</dd></div>
      <div><dt>Roll</dt><dd>{user.role}</dd></div></dl>
    <button type="button" onClick={logout}>Logi välja</button>
  </section>
}

function AuthRoutes() {
  const { user, status, retrySession, logout } = useAuth()
  if (status === 'checking') return <div className="card" role="status">Kontrollin seanssi...</div>
  if (status === 'error') return <section className="card">
    <h1>Ühendus puudub</h1>
    <p className="error" role="alert">Kontot ei saanud kontrollida. Proovi uuesti.</p>
    <div className="actions"><button type="button" onClick={retrySession}>Proovi uuesti</button>
      <button type="button" className="secondary" onClick={logout}>Logi välja</button></div>
  </section>
  return <Routes>
    <Route path="/login" element={user ? <Navigate to="/" replace /> : <AuthForm key="login" mode="login" />} />
    <Route path="/register" element={user ? <Navigate to="/" replace /> : <AuthForm key="register" mode="register" />} />
    <Route path="/" element={user ? <Account /> : <Navigate to="/login" replace />} />
    <Route path="*" element={<Navigate to="/" replace />} />
  </Routes>
}

export default function App() {
  return <AuthProvider><main className="page">
    <header className="brand">Eelarveanalüütik<span>Tulud. Kulud. Selge ülevaade.</span></header>
    <AuthRoutes />
  </main></AuthProvider>
}
