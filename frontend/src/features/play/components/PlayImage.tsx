import { Button, Link } from '@heroui/react'
import { useState } from 'react'
import type { ImageAttribution, PlayQuestion } from '../api/play'

const blurLevels = ['blur-2xl', 'blur-md', 'blur-xs']

export function PlayImage({
  question,
  answered = false,
  attribution,
}: {
  question: PlayQuestion
  answered?: boolean
  attribution?: ImageAttribution | null
}) {
  const [unavailable, setUnavailable] = useState(false)
  if (!question.imageUrl) return null

  const blur = answered
    ? ''
    : (blurLevels[Number(question.revealCount)] ?? blurLevels[2])

  return (
    <figure className="grid min-w-0 gap-2 rounded-lg bg-surface-secondary p-3">
      {unavailable ? (
        <div className="grid min-h-32 place-items-center content-center gap-2 rounded-md border border-border p-3 text-center">
          <p role="status">Image failed to load.</p>
          <Button
            size="sm"
            variant="secondary"
            onPress={() => setUnavailable(false)}
          >
            Retry image
          </Button>
        </div>
      ) : (
        <div className="overflow-hidden rounded-md">
          <img
            src={question.imageUrl}
            alt={question.imageAlt ?? 'Image to identify'}
            onError={() => setUnavailable(true)}
            className={`max-h-72 w-full object-contain ${blur}`}
          />
        </div>
      )}
      {attribution && (
        <figcaption className="text-sm wrap-anywhere">
          <PlayImageCredit attribution={attribution} />
        </figcaption>
      )}
    </figure>
  )
}

export function PlayImageCredit({
  attribution,
}: {
  attribution: ImageAttribution
}) {
  return (
    <span>
      {attribution.author} · {attribution.license} ·{' '}
      <Link href={attribution.filePage}>Image file page</Link>
    </span>
  )
}
