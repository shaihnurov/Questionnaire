import { AlertDialog, Button, Card, Skeleton, Table } from '@heroui/react'
import { useState } from 'react'
import { Link } from 'react-router'
import { quizKindTitle } from '../../../shared/quizKind'
import type { Adaptation } from '../api/adaptation'
import { useAdaptation, useResetAdaptation } from '../hooks/useAdaptation'
import { AdaptationNotice } from './AdaptationNotice'

const eventTime = new Intl.DateTimeFormat('en', {
  dateStyle: 'medium',
  timeStyle: 'short',
})
const eventScore = new Intl.NumberFormat('en', { maximumFractionDigits: 2 })

function AdaptationRules({ rules }: { rules: Adaptation['rules'] }) {
  const rows = [
    ['Increase by 1', `Score at least ${rules.upPercent}%`],
    ['Decrease by 1', `Score at most ${rules.downPercent}%`],
    [
      'Stay the same',
      `Score above ${rules.downPercent}% and below ${rules.upPercent}%, or reach a limit`,
    ],
    ['Difficulty limits', `${rules.min}–${rules.max}`],
  ]

  return (
    <section className="grid gap-2">
      <h2 className="text-xl font-semibold">Starting difficulty rules</h2>
      <Table>
        <Table.ScrollContainer>
          <Table.Content aria-label="Starting difficulty rules">
            <Table.Header>
              <Table.Column isRowHeader>Effect</Table.Column>
              <Table.Column>When it applies</Table.Column>
            </Table.Header>
            <Table.Body>
              {rows.map(([effect, description]) => (
                <Table.Row key={effect}>
                  <Table.Cell>{effect}</Table.Cell>
                  <Table.Cell>{description}</Table.Cell>
                </Table.Row>
              ))}
            </Table.Body>
          </Table.Content>
        </Table.ScrollContainer>
      </Table>
    </section>
  )
}

function AdaptationEvents({ events }: { events: Adaptation['events'] }) {
  return (
    <section className="grid gap-2">
      <h2 className="text-xl font-semibold">Event log</h2>
      {events.length === 0 ? (
        <Card>
          <Card.Content>No adaptation events yet</Card.Content>
        </Card>
      ) : (
        <ol className="grid min-w-0 gap-3">
          {events.map((event) => (
            <li key={event.id} className="min-w-0">
              <Card className="wrap-anywhere">
                <Card.Header className="items-start gap-1">
                  <h3 className="font-semibold">{event.topicTitle}</h3>
                  <p className="text-sm text-muted">
                    {quizKindTitle(event.quizKind)} ·{' '}
                    <time dateTime={event.occurredAt}>
                      {eventTime.format(new Date(event.occurredAt))}
                    </time>
                  </p>
                </Card.Header>
                <Card.Content className="grid gap-1">
                  <p className="tabular-nums">
                    Score {eventScore.format(Number(event.scorePercent))}% ·
                    Difficulty {event.oldValue} &rarr; {event.newValue}
                  </p>
                  <p className="first-letter:uppercase">{event.reason}.</p>
                </Card.Content>
                <Card.Footer>
                  <Link
                    className="rounded-sm text-accent underline focus-visible:outline-2 focus-visible:outline-accent"
                    to={`/play/attempts/${event.attemptId}`}
                  >
                    View attempt result
                  </Link>
                </Card.Footer>
              </Card>
            </li>
          ))}
        </ol>
      )}
    </section>
  )
}

export function AdaptationPanel() {
  const adaptation = useAdaptation()
  const reset = useResetAdaptation()
  const [confirmOpen, setConfirmOpen] = useState(false)

  function openConfirmation() {
    reset.reset()
    setConfirmOpen(true)
  }

  return (
    <section className="grid min-w-0 gap-5">
      <header className="grid gap-2">
        <h1 className="text-2xl font-semibold">Adaptation</h1>
        <p>
          Adaptation changes which questions are served, never their content.
        </p>
        <p className="text-sm text-muted">
          This history belongs to the player ID saved in this browser.
        </p>
      </header>
      {adaptation.isPending && (
        <div
          role="status"
          aria-label="Loading adaptation"
          className="grid gap-3"
        >
          <Skeleton className="h-24 rounded-lg" />
          <Skeleton className="h-40 rounded-lg" />
        </div>
      )}
      {adaptation.data && (
        <>
          <Card>
            <Card.Content className="flex flex-wrap items-end justify-between gap-4">
              <dl className="flex flex-wrap gap-5">
                <div>
                  <dt>Starting difficulty</dt>
                  <dd className="text-3xl font-semibold tabular-nums">
                    {adaptation.data.startingDifficulty}
                  </dd>
                </div>
                <div>
                  <dt className="text-muted">Initial difficulty</dt>
                  <dd className="text-3xl font-semibold tabular-nums">
                    {adaptation.data.rules.initial}
                  </dd>
                </div>
              </dl>
              <Button variant="danger-soft" onPress={openConfirmation}>
                Reset
              </Button>
            </Card.Content>
          </Card>
          <AdaptationRules rules={adaptation.data.rules} />
          <AdaptationEvents events={adaptation.data.events} />
          <AlertDialog.Backdrop
            isOpen={confirmOpen}
            isKeyboardDismissDisabled={reset.isPending}
            onOpenChange={setConfirmOpen}
          >
            <AlertDialog.Container>
              <AlertDialog.Dialog>
                <AlertDialog.Header>
                  <AlertDialog.Icon status="danger" />
                  <AlertDialog.Heading>Reset adaptation?</AlertDialog.Heading>
                </AlertDialog.Header>
                <AlertDialog.Body>
                  Your starting difficulty will return to{' '}
                  {adaptation.data.rules.initial} and your adaptation history
                  will be cleared.
                </AlertDialog.Body>
                <AlertDialog.Footer className="flex-wrap">
                  <Button
                    variant="tertiary"
                    autoFocus
                    isDisabled={reset.isPending}
                    onPress={() => setConfirmOpen(false)}
                  >
                    Cancel
                  </Button>
                  <Button
                    variant="danger"
                    isPending={reset.isPending}
                    onPress={() =>
                      reset.mutate(undefined, {
                        onSettled: () => setConfirmOpen(false),
                      })
                    }
                  >
                    Reset adaptation
                  </Button>
                </AlertDialog.Footer>
              </AlertDialog.Dialog>
            </AlertDialog.Container>
          </AlertDialog.Backdrop>
        </>
      )}
      {reset.isError ? (
        <AdaptationNotice
          message={reset.error.message}
          retry={openConfirmation}
        />
      ) : reset.isSuccess ? (
        <AdaptationNotice message="Adaptation reset." />
      ) : adaptation.isError ? (
        <AdaptationNotice
          message={adaptation.error.message}
          pending={adaptation.isFetching}
          retry={() => void adaptation.refetch()}
        />
      ) : null}
    </section>
  )
}
