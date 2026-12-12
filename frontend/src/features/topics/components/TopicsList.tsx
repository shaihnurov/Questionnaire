import { Button, Card, Chip, Link } from '@heroui/react'
import { Link as RouterLink } from 'react-router'
import type { TopicSummary } from '../api/topics'
import { useTopics } from '../hooks/useTopics'
import { TopicsError, TopicsLoading } from './TopicsFeedback'

const number = new Intl.NumberFormat('en-US')
const day = new Intl.DateTimeFormat('en-US', {
  day: 'numeric',
  month: 'short',
  timeZone: 'UTC',
})

function Views({ topic }: { topic: TopicSummary }) {
  const history = topic.viewHistory ?? []
  const latest = history.at(-1)
  const previous = history.at(-2)
  const difference =
    latest && previous ? Number(latest.views) - Number(previous.views) : null

  return (
    <div className="grid gap-2 text-sm">
      {topic.rank != null && topic.views != null && (
        <p className="font-medium tabular-nums">
          #{topic.rank} · {number.format(Number(topic.views))} daily views
        </p>
      )}
      {latest && (
        <div className="grid gap-1">
          <p className="text-muted">
            {difference === null || !previous
              ? 'Only one day of views is available.'
              : difference === 0
                ? 'Views are unchanged since the previous observation.'
                : `${number.format(Math.abs(difference))} ${difference > 0 ? 'more views' : 'fewer views'} compared with ${day.format(new Date(previous.day))}.`}
          </p>
          <details>
            <summary className="cursor-pointer">Views by date</summary>
            <dl className="mt-2 grid max-h-48 gap-1 overflow-auto tabular-nums">
              {history.map((item) => (
                <div key={item.day} className="flex flex-wrap gap-x-3">
                  <dt>{day.format(new Date(item.day))}</dt>
                  <dd>{number.format(Number(item.views))}</dd>
                </div>
              ))}
            </dl>
          </details>
        </div>
      )}
    </div>
  )
}

function TopicCard({ topic }: { topic: TopicSummary }) {
  return (
    <Card>
      <Card.Header>
        <Card.Title>
          <RouterLink
            className="break-words text-accent underline-offset-4 hover:underline"
            to={topic.id}
          >
            {topic.title}
          </RouterLink>
        </Card.Title>
        {topic.isDemo ? (
          <Chip size="sm" variant="soft">
            Demo
          </Chip>
        ) : topic.sourceUrl ? (
          <Link href={topic.sourceUrl}>{topic.source}</Link>
        ) : (
          <p className="text-sm text-muted">{topic.source}</p>
        )}
      </Card.Header>
      {!topic.isDemo && (
        <Card.Content className="grid gap-3">
          {topic.summary && <p className="line-clamp-3">{topic.summary}</p>}
          <Views topic={topic} />
        </Card.Content>
      )}
    </Card>
  )
}

export function TopicsList() {
  const { query, refresh } = useTopics()
  const topics = query.data ?? []
  const ranked = topics.filter((topic) => !topic.isDemo)
  const demo = topics.filter((topic) => topic.isDemo)

  return (
    <section className="grid min-w-0 gap-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="text-2xl font-semibold">Topics</h1>
        <Button
          onPress={() => refresh.mutate()}
          isPending={refresh.isPending}
          isDisabled={query.isPending}
        >
          {refresh.isPending ? 'Refreshing…' : 'Refresh'}
        </Button>
      </div>
      {refresh.isSuccess && (
        <p role="status" className="text-sm text-muted">
          Ranking updated.
        </p>
      )}
      {query.isPending && <TopicsLoading label="Loading topics" />}
      {refresh.isError ? (
        <TopicsError
          message="Could not refresh Wikipedia topics."
          retry={() => refresh.mutate()}
        />
      ) : query.isError && !refresh.isPending ? (
        <TopicsError
          message="Could not load topics."
          retry={() => void query.refetch()}
          retrying={query.isFetching}
        />
      ) : null}
      {query.isSuccess && ranked.length === 0 && (
        <p className="text-muted">No ranked topics yet. Select Refresh.</p>
      )}
      <div className="grid gap-3">
        {ranked.map((topic) => (
          <TopicCard key={topic.id} topic={topic} />
        ))}
      </div>
      {demo.length > 0 && (
        <section className="grid gap-3" aria-labelledby="demo-topics">
          <h2 id="demo-topics" className="text-lg font-semibold">
            Demo topics
          </h2>
          {demo.map((topic) => (
            <TopicCard key={topic.id} topic={topic} />
          ))}
        </section>
      )}
    </section>
  )
}
