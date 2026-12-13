import { Button, Card, Chip, Link } from '@heroui/react'
import { Link as RouterLink, Navigate, useLocation } from 'react-router'
import { useAttemptResult, useStartAttempt } from '../hooks/usePlay'
import { PlayImageCredit } from './PlayImage'
import {
  PlayError,
  PlayLoading,
  PlayQuestionConflict,
} from './PlayRequestState'

export function PlayResult({ id }: { id: string }) {
  const review = useAttemptResult(id)
  const start = useStartAttempt()
  const questionConflict = useLocation().state === 'question_conflict'

  if (review.isPending) return <PlayLoading label="Loading result" />
  if (review.isError) {
    return (
      <>
        <RouterLink
          className="rounded-sm text-accent underline focus-visible:outline-2 focus-visible:outline-accent"
          to="/play"
        >
          Other quizzes
        </RouterLink>
        <PlayError
          error={review.error}
          retry={() => void review.refetch()}
          pending={review.isFetching}
        />
      </>
    )
  }

  if (!review.data.result) return <Navigate to={review.data.resume} replace />

  const result = review.data.result
  const ratio = Number(result.score) / Number(result.maximumScore)
  const rank = ratio >= 0.8 ? 'Gold' : ratio >= 0.5 ? 'Silver' : 'Bronze'

  return (
    <section className="grid min-w-0 gap-5">
      <Card>
        <Card.Header className="items-start gap-2">
          <h1 className="text-2xl font-semibold">Quiz results</h1>
          <Chip color={rank === 'Gold' ? 'success' : 'default'}>{rank}</Chip>
        </Card.Header>
        <Card.Content className="grid gap-2">
          <p className="text-3xl font-semibold tabular-nums">
            {result.score} / {result.maximumScore}
          </p>
          <p>Best streak: {result.bestStreak}</p>
        </Card.Content>
        <Card.Footer className="flex flex-wrap items-center gap-4">
          <Button
            isPending={start.isPending}
            onPress={() => start.mutate(result.quizId)}
          >
            Play again
          </Button>
          <RouterLink
            className="rounded-sm text-accent underline focus-visible:outline-2 focus-visible:outline-accent"
            to="/play"
          >
            Other quizzes
          </RouterLink>
        </Card.Footer>
      </Card>
      {result.adaptation && (
        <Card>
          <Card.Header>
            <h2 className="text-xl font-semibold">Adaptation</h2>
          </Card.Header>
          <Card.Content className="wrap-anywhere">
            Starting difficulty {result.adaptation.oldValue} &rarr;{' '}
            {result.adaptation.newValue} because {result.adaptation.reason}.
          </Card.Content>
          <Card.Footer>
            <RouterLink
              className="rounded-sm text-accent underline focus-visible:outline-2 focus-visible:outline-accent"
              to="/editor/adaptation"
            >
              View adaptation
            </RouterLink>
          </Card.Footer>
        </Card>
      )}
      <h2 className="text-xl font-semibold">Question review</h2>
      <ol className="grid min-w-0 gap-3">
        {result.questions.map((question) => (
          <li key={question.questionId} className="min-w-0">
            <Card className="wrap-anywhere">
              <Card.Header className="gap-2">
                <h3 className="font-semibold">
                  {question.position}. {question.text}
                </h3>
                <Chip
                  size="sm"
                  color={question.isCorrect ? 'success' : 'danger'}
                >
                  {question.isCorrect ? 'Correct' : 'Incorrect'} ·{' '}
                  {question.points} points
                </Chip>
              </Card.Header>
              <Card.Content className="grid gap-2">
                <p>Your answer: {question.chosenOption.text}</p>
                <p>Correct answer: {question.correctOption.text}</p>
                <p className="text-sm text-muted">
                  Target difficulty: {question.targetDifficulty} · Served
                  difficulty: {question.servedDifficulty}
                </p>
                <blockquote className="border-s-2 border-border ps-3">
                  {question.evidenceQuote}
                </blockquote>
                <Link className="w-fit" href={question.sourceUrl}>
                  Read the source
                </Link>
                {question.imageAttribution && (
                  <PlayImageCredit attribution={question.imageAttribution} />
                )}
              </Card.Content>
            </Card>
          </li>
        ))}
      </ol>
      {start.isError && (
        <PlayError
          error={start.error}
          retry={() => start.mutate(result.quizId)}
          pending={start.isPending}
        />
      )}
      {questionConflict && start.isIdle && <PlayQuestionConflict />}
    </section>
  )
}
