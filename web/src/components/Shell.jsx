import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { NavLink, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from '../auth/AuthContext.js'
import Icon from './Icon.jsx'
import './Workspace.css'

const pages = [
  ['/', 'Ülevaade', 'overview'], ['/transactions', 'Tehingud', 'transactions'],
  ['/categories', 'Kategooriad', 'categories'], ['/rules', 'Reeglid', 'rules'],
  ['/imports', 'CSV import', 'import'], ['/analytics', 'Analüüs', 'analytics'], ['/reports', 'Aruanded', 'reports'],
]

export default function Shell() {
  const { user, logout } = useAuth()
  const { pathname } = useLocation()
  const [open, setOpen] = useState(false)
  const menuButton = useRef(null)
  const firstLink = useRef(null)
  useLayoutEffect(() => { window.scrollTo(0, 0) }, [pathname])
  useEffect(() => { if (open) firstLink.current?.focus() }, [open])
  const title = pages.find(([path]) => path === '/' ? pathname === path : pathname.startsWith(path))?.[1] || 'Konto'
  function closeMenu() { setOpen(false); menuButton.current?.focus() }
  return <div className="workspace" onKeyDown={event => { if (event.key === 'Escape' && open) closeMenu() }}>
    <a className="skip-link" href="#main-content">Liigu sisuni</a>
    {open && <button className="sidebar-backdrop" aria-label="Sulge menüü" onClick={closeMenu} />}
    <aside className={`sidebar${open ? ' is-open' : ''}`} id="workspace-sidebar">
      <NavLink className="brand sidebar-brand" to="/" onClick={() => setOpen(false)}><Icon name="logo" />Eelarveanalüütik</NavLink>
      <p className="sidebar-caption">Töölaud</p>
      <nav className="navigation" aria-label="Põhimenüü">
        {pages.map(([path, label, icon], index) => <NavLink ref={index === 0 ? firstLink : undefined} to={path} end={path === '/'} key={path} onClick={() => setOpen(false)}><Icon name={icon} /><span>{label}</span></NavLink>)}
      </nav>
      <div className="sidebar-account">
        <NavLink to="/account" className="account-link" aria-label="Konto" onClick={() => setOpen(false)}>
          <span className="avatar">{user.displayName.trim().charAt(0).toUpperCase()}</span>
          <span className="account-copy"><strong>{user.displayName}</strong><small>{user.role === 'Admin' ? 'Administraator' : 'Isiklik konto'}</small></span>
        </NavLink>
        <button className="icon-button" onClick={logout} aria-label="Logi välja" title="Logi välja"><Icon name="logout" /></button>
      </div>
    </aside>
    <div className="workspace-main">
      <header className="workspace-header">
        <button ref={menuButton} className="icon-button menu-button" aria-label="Ava menüü" aria-expanded={open} aria-controls="workspace-sidebar" onClick={() => setOpen(value => !value)}><Icon name={open ? 'close' : 'menu'} /></button>
        <span className="breadcrumb">Minu eelarve <span aria-hidden="true">/</span> <span>{title}</span></span>
      </header>
      <main className="workspace-content" id="main-content" tabIndex="-1"><Outlet /></main>
    </div>
  </div>
}
