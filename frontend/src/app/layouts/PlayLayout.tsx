import { Outlet } from 'react-router'

export function PlayLayout() {
  return (
    <main className="mx-auto max-w-3xl px-4 py-8">
      <Outlet />
    </main>
  )
}
