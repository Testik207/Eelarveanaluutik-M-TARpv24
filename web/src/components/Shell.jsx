import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext.js'
import './Workspace.css'

export default function Shell() {
  const { logout } = useAuth()
  return <div className="workspace">
    <header className="workspace-header"><NavLink className="brand" to="/">Eelarveanalüütik</NavLink>
      <button className="secondary" onClick={logout}>Logi välja</button></header>
    <nav className="navigation" aria-label="Põhimenüü">
      <NavLink to="/" end>Ülevaade</NavLink><NavLink to="/transactions">Tehingud</NavLink>
      <NavLink to="/categories">Kategooriad</NavLink><NavLink to="/rules">Reeglid</NavLink><NavLink to="/imports">CSV import</NavLink><NavLink to="/analytics">Analüüs</NavLink><NavLink to="/reports">Aruanded</NavLink><NavLink to="/account">Konto</NavLink>
    </nav>
    <main className="workspace-content"><Outlet /></main>
  </div>
}
