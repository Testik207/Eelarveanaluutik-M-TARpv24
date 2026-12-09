const paths = {
  logo: <><path d="m3 16 6-7 5 4 7-9M3 21h18" /><circle cx="9" cy="9" r="1" /><circle cx="21" cy="4" r="1" /></>,
  overview: <><rect x="3" y="3" width="7" height="7" rx="1" /><rect x="14" y="3" width="7" height="7" rx="1" /><rect x="3" y="14" width="7" height="7" rx="1" /><rect x="14" y="14" width="7" height="7" rx="1" /></>,
  transactions: <path d="M3 7h17m-4-4 4 4-4 4M21 17H4m4-4-4 4 4 4" />,
  categories: <><path d="M3 3h7l11 11-7 7L3 10Z" /><circle cx="7" cy="7" r="1" /></>,
  rules: <><path d="M3 6h18M3 12h18M3 18h18" /><circle cx="8" cy="6" r="2" /><circle cx="16" cy="12" r="2" /><circle cx="10" cy="18" r="2" /></>,
  import: <path d="M12 3v12m-5-5 5 5 5-5M4 15v6h16v-6" />,
  analytics: <path d="M3 3v18h18M7 17v-6m5 6V7m5 10V4" />,
  reports: <path d="M14 2H5v20h14V7ZM14 2v5h5M8 12h8M8 16h6" />,
  logout: <path d="M10 4H4v16h6M9 12h12m-4-4 4 4-4 4" />,
  menu: <path d="M4 6h16M4 12h16M4 18h16" />,
  close: <path d="m6 6 12 12M6 18 18 6" />,
  plus: <path d="M12 4v16M4 12h16" />,
  arrow: <path d="M4 12h16m-6-6 6 6-6 6" />,
}

export default function Icon({ name, className = '' }) {
  return <svg className={`icon ${className}`} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{paths[name]}</svg>
}
