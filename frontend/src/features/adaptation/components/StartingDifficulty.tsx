import { Skeleton } from '@heroui/react'
import type { Adaptation } from '../api/adaptation'

export function StartingDifficulty({
  value,
  loading,
}: {
  value?: Adaptation['startingDifficulty']
  loading: boolean
}) {
  return (
    <>
      {value !== undefined && <p>Your starting difficulty: {value}</p>}
      {loading && (
        <div role="status" aria-label="Loading starting difficulty">
          <Skeleton className="h-5 w-48 rounded-md" />
        </div>
      )}
    </>
  )
}
