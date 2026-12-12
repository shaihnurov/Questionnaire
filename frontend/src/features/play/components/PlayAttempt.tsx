import { Chip, ProgressBar } from '@heroui/react'
import { Link, Navigate } from 'react-router'
import { useAttempt } from '../hooks/usePlay'
import { playAttemptPath, playResultPath } from '../model/playPaths'
import { PlayFeedback } from './PlayFeedback'
import { PlayQuestionCard } from './PlayQuestionCard'
import {
  PlayError,
  PlayLoading,
  PlayQuestionConflict,
} from './PlayRequestState'

export function PlayAttempt({ id, quizId }: { id: string; quizId: string }) {
  const { state, change, hasConflict, retryChange } = useAttempt(id)

  if (state.isPending) return <PlayLoading label="Loading attempt" />
  if (state.isError && !state.data) {
    return (
      <>
        <Link
          className="rounded-sm text-accent underline focus-visible:outline-2 focus-visible:outline-accent"
          to="/play"
        >
          Other quizzes
        </Link>
        <PlayError
          error={state.error}
          retry={() => void state.refetch()}
          pending={state.isFetching}
        />
      </>
    )
  }

  const attempt = state.data
  if (!attempt) return null
  if (attempt.quizId !== quizId) {
    return <Navigate to={playAttemptPath(attempt.quizId, id)} replace />
  }

  const feedback = change.data?.feedback
  if (attempt.isCompleted && !feedback && !change.isPending) {
    return (
      <Navigate
        to={playResultPath(id)}
        replace
        state={hasConflict ? 'question_conflict' : undefined}
      />
    )
  }

  const question = feedback?.question ?? attempt.currentQuestion
  if (!question) return <PlayLoading label="Loading results" />

  const busy = change.isPending || (change.isError && state.isFetching)
  return (
    <section className="grid min-w-0 gap-4">
      <header className="grid gap-3 rounded-lg bg-surface p-4">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h1 className="text-xl font-semibold">
            Question {question.position} of {attempt.questionCount}
          </h1>
          <Chip size="sm">Difficulty {question.servedDifficulty}</Chip>
        </div>
        <ProgressBar
          aria-label="Questions answered"
          maxValue={Number(attempt.questionCount)}
          value={Number(attempt.answeredCount)}
        >
          <ProgressBar.Track>
            <ProgressBar.Fill />
          </ProgressBar.Track>
        </ProgressBar>
        <div
          className="flex flex-wrap gap-x-6 gap-y-1 text-sm tabular-nums"
          aria-live="polite"
        >
          <span>Score: {attempt.score}</span>
          <span>Streak: {attempt.currentStreak}</span>
        </div>
      </header>
      {feedback ? (
        <PlayFeedback feedback={feedback} next={change.reset} />
      ) : (
        <PlayQuestionCard
          key={question.questionId}
          question={question}
          pending={busy}
          submitting={change.isPending && change.variables.kind === 'answer'}
          revealing={change.isPending && change.variables.kind === 'reveal'}
          onAnswer={(optionIndex) =>
            change.mutate({
              kind: 'answer',
              body: { questionId: question.questionId, optionIndex },
            })
          }
          onReveal={() =>
            change.mutate({
              kind: 'reveal',
              body: {
                questionId: question.questionId,
                expectedRevealCount: question.revealCount,
              },
            })
          }
        />
      )}
      {hasConflict ? (
        <PlayQuestionConflict
          retry={state.isError ? () => void state.refetch() : undefined}
          pending={state.isFetching}
        />
      ) : change.isError ? (
        <PlayError
          error={change.error}
          retry={() => void retryChange()}
          pending={busy}
        />
      ) : state.isError ? (
        <PlayError
          error={state.error}
          retry={() => void state.refetch()}
          pending={state.isFetching}
        />
      ) : null}
    </section>
  )
}
