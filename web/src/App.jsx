import { lazy, Suspense } from 'react'
import { Navigate, Route, Routes, useLocation } from 'react-router-dom'
import AuthProvider from './auth/AuthProvider.jsx'
import AuthForm from './auth/AuthForm.jsx'
import { useAuth } from './auth/AuthContext.js'
import Shell from './components/Shell.jsx'
import Dashboard from './pages/Dashboard.jsx'
import Transactions from './pages/Transactions.jsx'
import Categories from './pages/Categories.jsx'
import Rules from './pages/Rules.jsx'
import Imports from './pages/Imports.jsx'
import Reports from './pages/Reports.jsx'
import Icon from './components/Icon.jsx'
import './App.css'

const Analytics = lazy(() => import('./pages/Analytics.jsx'))

function Account() {
  const { user } = useAuth()
  return <section className="panel">
    <p className="eyebrow">Minu konto</p><h1>Tere, {user.displayName}!</h1>
    <dl><div><dt>E-post</dt><dd>{user.email}</dd></div>
      <div><dt>Roll</dt><dd>{user.role}</dd></div></dl>
  </section>
}

function AuthRoutes() {
  const { user, status, retrySession, logout } = useAuth()
  const location = useLocation()
  if (status === 'checking') return <main className="page"><div className="card" role="status">Kontrollin seanssi...</div></main>
  if (status === 'error') return <main className="page"><section className="card">
    <h1>Ühendus puudub</h1>
    <p className="error" role="alert">Kontot ei saanud kontrollida. Proovi uuesti.</p>
    <div className="actions"><button type="button" onClick={retrySession}>Proovi uuesti</button>
      <button type="button" className="secondary" onClick={logout}>Logi välja</button></div>
  </section></main>
  const authPage = mode => user ? <Navigate to={location.state?.from || '/'} replace /> :
    <main className="page"><header className="brand auth-brand"><Icon name="logo" />Eelarveanalüütik</header>
      <AuthForm key={mode} mode={mode} /></main>
  return <Routes>
    <Route path="/login" element={authPage('login')} />
    <Route path="/register" element={authPage('register')} />
    <Route element={user ? <Shell /> : <Navigate to="/login" state={{ from: location.pathname }} replace />}>
      <Route path="/" element={<Dashboard />} />
      <Route path="/transactions" element={<Transactions />} />
      <Route path="/categories" element={<Categories />} />
      <Route path="/rules" element={<Rules />} />
      <Route path="/imports" element={<Imports />} />
      <Route path="/imports/:importId" element={<Imports />} />
      <Route path="/analytics" element={<Suspense fallback={<p role="status">Laadin analüüsi...</p>}><Analytics /></Suspense>} />
      <Route path="/reports" element={<Reports />} />
      <Route path="/account" element={<Account />} />
    </Route>
    <Route path="*" element={<Navigate to="/" replace />} />
  </Routes>
}

export default function App() {
  return <AuthProvider><AuthRoutes /></AuthProvider>
}
