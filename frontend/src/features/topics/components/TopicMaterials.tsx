import { Button, Card, Chip, Link } from '@heroui/react'
import { useState } from 'react'
import { Link as RouterLink } from 'react-router'
import type { TopicImage } from '../api/topics'
import { useTopic } from '../hooks/useTopics'
import { TopicsError, TopicsLoading } from './TopicsFeedback'

const date = new Intl.DateTimeFormat('en-US', {
  dateStyle: 'medium',
  timeStyle: 'short',
})

function MaterialImage({ image }: { image: TopicImage }) {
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

export function TopicMaterials({ id }: { id: string }) {
  const query = useTopic(id)
  const details = query.data
  const snapshot = details?.snapshot

  return (
    <section className="grid min-w-0 grid-cols-1 gap-4">
      <RouterLink className="w-fit text-accent underline" to="/editor/topics">
        Back to topics
      </RouterLink>
      <h1 className="text-2xl font-semibold">Topic materials</h1>
      {query.isPending && <TopicsLoading label="Loading materials" />}
      {query.isError && (
        <TopicsError
          message="Could not load topic materials."
          retry={() => void query.refetch()}
          retrying={query.isFetching}
        />
      )}
      {query.isSuccess && !details && (
        <p className="text-muted">Topic not found.</p>
      )}
      {details && (
        <>
          <div className="grid gap-2">
            <h2 className="text-xl font-semibold wrap-anywhere">
              {details.topic.title}
            </h2>
            {details.topic.isDemo && (
              <Chip size="sm" variant="soft">
                Demo
              </Chip>
            )}
          </div>
          {snapshot ? (
            <>
              <Card className="min-w-0">
                <Card.Header>
                  <Card.Title>Article text</Card.Title>
                  <Link href={snapshot.url}>Open source</Link>
                  <p className="text-sm text-muted">
                    Snapshot from{' '}
                    <time dateTime={snapshot.retrievedAt}>
                      {date.format(new Date(snapshot.retrievedAt))}
                    </time>
                  </p>
                </Card.Header>
                <Card.Content>
                  <ol className="list-decimal space-y-3 pl-6">
                    {snapshot.fragments.map((fragment) => (
                      <li
                        key={fragment.id}
                        value={Number(fragment.number)}
                        className="wrap-anywhere whitespace-pre-line"
                      >
                        {fragment.text}
                      </li>
                    ))}
                  </ol>
                </Card.Content>
              </Card>
              <Card className="min-w-0">
                <Card.Header>
                  <Card.Title>Images</Card.Title>
                </Card.Header>
                <Card.Content>
                  {snapshot.images.length > 0 ? (
                    <div className="grid grid-cols-1 gap-3 md:grid-cols-2">
                      {snapshot.images.map((image) => (
                        <MaterialImage key={image.id} image={image} />
                      ))}
                    </div>
                  ) : (
                    <p className="text-muted">
                      В снимке no images со свободной лицензией.
                    </p>
                  )}
                </Card.Content>
              </Card>
            </>
          ) : (
            <p className="text-muted">
              No materials available for this topic yet.
            </p>
          )}
          <div className="flex flex-wrap items-center gap-3">
            <Button isDisabled aria-describedby="generation-status">
              Generate 5 quizzes
            </Button>
            <p id="generation-status" className="text-sm text-muted">
              {details.ineligibilityReason ??
                'Generation is not available yet.'}
            </p>
          </div>
        </>
      )}
    </section>
  )
}
