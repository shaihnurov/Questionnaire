import { Alert, Button, ProgressBar, Skeleton } from '@heroui/react'
import { quizKindTitle } from '../../../shared/quizKind'
import type { Job } from '../api/generation'
import { useGeneration } from '../hooks/useGeneration'

const stages = [
  ['FetchingSources', 'Preparing sources'],
  ['Generating', 'Generating questions'],
  ['Validating', 'Validating questions'],
  ['Saving', 'Saving quizzes'],
] as const

function Progress({ job }: { job: Job }) {
  const current = stages.findIndex(([key]) => key === job.stage)
  const done = Number(job.completedQuizzes)
  const total = Number(job.totalQuizzes)
  const generating =
    done >= total
      ? `All ${total} quizzes generated`
      : `Generating quiz ${Math.min(done + 1, total)} of ${total}`
  return (
    <div role="status" className="grid gap-3">
      <ol className="grid gap-2 text-sm sm:grid-cols-2 lg:grid-cols-4">
        {stages.map(([key, label], index) => (
          <li
            key={key}
            aria-current={index === current ? 'step' : undefined}
            className={
              index === current ? 'font-semibold text-accent' : 'text-muted'
            }
          >
            <span aria-hidden="true">
              {index < current ? '✓ ' : index === current ? '● ' : '○ '}
            </span>
            {index === current && key === 'Generating' ? generating : label}
          </li>
        ))}
      </ol>
      {job.stage === 'Generating' && (
        <ProgressBar
          aria-label="Generated quizzes"
          value={done}
          maxValue={total}
        >
          <ProgressBar.Track>
            <ProgressBar.Fill />
          </ProgressBar.Track>
          <span className="text-sm text-muted tabular-nums">
            {done} / {total} completed
          </span>
        </ProgressBar>
      )}
    </div>
  )
}

type Props = {
  topicId: string
  eligible: boolean
  reason: string | null
  latest?: Job | null
  hasQuizzes?: boolean
}

export function GenerationPanel({
  topicId,
  eligible,
  reason,
  latest,
  hasQuizzes = false,
}: Props) {
  const { job, status, start, polling, busy, submit } = useGeneration(
    topicId,
    latest,
  )
  const failed = job?.state === 'Failed'
  const completed = job?.state === 'Completed'
  const unavailable = !status.data?.isConfigured || !eligible || status.isError
  const retryUnavailable =
    job?.quizzes.length !== Number(job?.totalQuizzes) &&
    (!status.data?.isConfigured || (!eligible && !job?.quizzes.length))
  const requestError = polling.isError || status.isError || start.isError
  const retryRequest = () => {
    if (polling.isError) void polling.refetch()
    else if (status.isError) void status.refetch()
    else if (start.variables) submit(start.variables.retryId)
  }
  return (
    <section
      aria-label="Quiz generation"
      className="grid min-w-0 gap-3 rounded-xl border border-border bg-surface p-4"
    >
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="font-semibold">Quiz generation</h2>
        <Button
          isDisabled={busy || unavailable || polling.isError}
          isPending={start.isPending}
          aria-describedby="generation-status"
          onPress={() => submit()}
        >
          {completed || failed ? 'Generate again' : 'Generate 5 quizzes'}
        </Button>
      </div>
      <div
        id="generation-status"
        className="grid gap-1 text-sm text-muted wrap-anywhere"
      >
        {status.isPending && <Skeleton className="h-4 w-48 rounded" />}
        {!eligible && (
          <p>{reason ?? 'This topic is not eligible for generation.'}</p>
        )}
        {status.data?.reason && <p>{status.data.reason}</p>}
        {start.isPending && <p role="status">Starting generation…</p>}
        {!start.isPending && (job?.state === 'Pending' || (busy && !job)) && (
          <p role="status">Queued</p>
        )}
        {hasQuizzes && !job && !busy && !start.data && (
          <p>Demo quizzes loaded from the bundled seed</p>
        )}
        {!hasQuizzes && !job && !busy && !unavailable && !requestError && (
          <p>No quizzes generated yet.</p>
        )}
      </div>
      {job?.state === 'Running' && <Progress job={job} />}
      {failed && !start.isPending && (
        <div className="grid justify-items-start gap-2">
          <div role="alert" className="grid gap-1 text-danger wrap-anywhere">
            <p>
              {stages.find(([key]) => key === job.stage)?.[1] ?? job.stage}{' '}
              failed. {job.error}
            </p>
            {job.failedQuizzes.length > 0 && (
              <ul className="grid gap-1">
                {job.failedQuizzes.map(({ kind, reasons }) => (
                  <li key={kind}>
                    <strong>{quizKindTitle(kind)}</strong>
                    <ul className="list-disc ps-5">
                      {reasons.map(({ slot, code, message }) => (
                        <li key={`${slot ?? 'quiz'}-${code}`}>
                          {slot != null && `Question ${slot}. `}
                          {message}
                        </li>
                      ))}
                    </ul>
                  </li>
                ))}
              </ul>
            )}
          </div>
          <Button
            variant="secondary"
            isDisabled={busy || retryUnavailable || polling.isError}
            onPress={() => submit(job.id)}
          >
            Retry
          </Button>
        </div>
      )}
      {completed && <p role="status">5 quizzes saved</p>}
      {requestError && (
        <Alert
          status="danger"
          className="fixed right-4 bottom-4 left-4 z-10 ml-auto max-w-sm"
        >
          <Alert.Indicator />
          <Alert.Content>
            <Alert.Title role="alert">
              {polling.isError
                ? 'Could not load generation progress.'
                : status.isError
                  ? 'Could not check model settings.'
                  : start.error?.message}
            </Alert.Title>
            <Button
              size="sm"
              variant="tertiary"
              onPress={retryRequest}
              isPending={polling.isFetching || status.isFetching}
              isDisabled={
                start.isError &&
                !polling.isError &&
                !status.isError &&
                ((start.variables?.retryId ? retryUnavailable : unavailable) ||
                  busy)
              }
            >
              Retry request
            </Button>
          </Alert.Content>
        </Alert>
      )}
    </section>
  )
}
