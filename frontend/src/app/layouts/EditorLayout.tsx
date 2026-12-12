import { NavLink, Outlet } from 'react-router'

export function EditorLayout() {
  const linkClass =
    'rounded-md px-3 py-2 text-sm font-medium hover:bg-default aria-[current=page]:bg-default focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent'

  return (
    <div className="mx-auto grid max-w-5xl grid-cols-1 gap-4 px-4 py-6 sm:grid-cols-[10rem_minmax(0,1fr)]">
      <nav
        aria-label="Editor sections"
        className="flex flex-wrap gap-1 sm:flex-col"
      >
        <NavLink to="topics" className={linkClass}>
          Topics
        </NavLink>
        <NavLink to="adaptation" className={linkClass}>
          Adaptation
        </NavLink>
      </nav>
      <main className="min-w-0">
        <Outlet />
      </main>
    </div>
  )
}
