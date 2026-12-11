import { NavLink, Outlet } from 'react-router'

export function AppLayout() {
  const linkClass =
    'rounded-md px-3 py-2 text-sm font-medium hover:bg-default aria-[current=page]:bg-accent-soft aria-[current=page]:text-accent-soft-foreground focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent'

  return (
    <>
      <header className="border-b border-separator bg-surface">
        <div className="mx-auto flex max-w-5xl flex-wrap items-center gap-x-6 gap-y-2 px-4 py-3">
          <span className="font-semibold">Фабрика викторин</span>
          <nav aria-label="Основное меню" className="flex items-center gap-1">
            <NavLink to="/editor" className={linkClass}>
              Редактор
            </NavLink>
            <NavLink to="/play" className={linkClass}>
              Игра
            </NavLink>
          </nav>
        </div>
      </header>
      <Outlet />
    </>
  )
}
