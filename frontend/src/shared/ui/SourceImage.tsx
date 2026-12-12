import { Button, Link } from '@heroui/react'
import { useState } from 'react'
import type { components } from '../api/schema'

type ImageAttribution = Pick<
  components['schemas']['SourceImage'],
  'url' | 'description' | 'author' | 'license' | 'filePage'
>

export function SourceImage({ image }: { image: ImageAttribution }) {
  const [failed, setFailed] = useState(false)
  const [attempt, setAttempt] = useState(0)
  const url = new URL(image.url)
  if (attempt) url.searchParams.set('retry', String(attempt))

  return (
    <figure className="grid min-w-0 grid-cols-1 content-start gap-2 rounded-lg bg-surface-secondary p-3">
      {failed ? (
        <div className="grid min-h-32 place-items-center content-center gap-2 rounded-md border border-border p-3 text-center">
          <p role="status">Image failed to load.</p>
          <Button
            size="sm"
            variant="secondary"
            onPress={() => {
              setAttempt((value) => value + 1)
              setFailed(false)
            }}
          >
            Retry image
          </Button>
        </div>
      ) : (
        <img
          src={url.href}
          onError={() => setFailed(true)}
          alt={image.description}
          loading="lazy"
          className="max-h-64 w-full min-w-0 rounded-md object-contain"
        />
      )}
      <figcaption className="grid grid-cols-1 gap-1 text-sm wrap-anywhere">
        <span>
          {image.author} · {image.license}
        </span>
        <Link href={image.filePage}>File page</Link>
      </figcaption>
    </figure>
  )
}
