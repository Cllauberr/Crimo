import { NavLink, Outlet } from 'react-router'
import { paths } from '../paths'

const pages = [
  { to: paths.today, label: 'Hoje' },
  { to: paths.contacts, label: 'Clientes' },
  { to: paths.properties, label: 'Imóveis' },
  { to: paths.faqs, label: 'Perguntas' },
]

export function AppLayout() {
  return (
    <div className="mx-auto max-w-xl pb-24">
      <Outlet />
      <nav
        aria-label="Principal"
        className="fixed inset-x-0 bottom-0 border-t border-stone-300 bg-white pb-[env(safe-area-inset-bottom)]"
      >
        <ul className="mx-auto flex max-w-xl">
          {pages.map((page) => (
            <li key={page.to} className="flex-1">
              <NavLink
                to={page.to}
                className="flex min-h-14 items-center justify-center font-medium text-stone-700 aria-[current=page]:font-bold aria-[current=page]:text-teal-700 aria-[current=page]:underline"
              >
                {page.label}
              </NavLink>
            </li>
          ))}
        </ul>
      </nav>
    </div>
  )
}
