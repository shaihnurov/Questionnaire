import { Card, Chip, Link } from '@heroui/react'
import type { ReactNode } from 'react'
import { Link as RouterLink } from 'react-router'
import { SourceImage } from '../../../shared/ui/SourceImage'
import type { TopicDetails } from '../api/topics'
import { useTopic } from '../hooks/useTopics'
import { TopicsError, TopicsLoading } from './TopicsFeedback'

const date = new Intl.DateTimeFormat('en-US', {
  dateStyle: 'medium',
  timeStyle: 'short',
})

export function TopicMaterials({
  id,
  generation,
}: {
  id: string
  generation: (details: TopicDetails) => ReactNode
}) {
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
          {generation(details)}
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
                        <SourceImage key={image.id} image={image} />
                      ))}
                    </div>
                  ) : (
                    <p className="text-muted">
                      No freely licensed images in this snapshot.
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
        </>
      )}
    </section>
  )
}
