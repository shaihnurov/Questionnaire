import { useState } from 'react'
import { Outlet } from 'react-router'
import { getPlayerIdentity } from '../../shared/api/playerIdentity'

export function PlayLayout() {
  const [{ storage }] = useState(getPlayerIdentity)
  return (
    <main className="mx-auto grid max-w-3xl gap-4 px-4 py-8">
      {storage !== 'localStorage' && (
        <p className="rounded-lg bg-warning-soft p-3 text-sm text-warning-soft-foreground">
          {storage === 'sessionStorage'
            ? 'Your attempts can only be resumed in this tab while it stays open.'
            : 'Browser storage is unavailable. Reloading will end access to this attempt.'}
        </p>
      )}
      <Outlet />
    </main>
  )
}
