import { Button, Card } from '@heroui/react'
import { Link } from 'react-router'
import { quizKindTitle } from '../../../shared/quizKind'
import { usePlayQuizzes, useStartAttempt } from '../hooks/usePlay'
import { PlayError, PlayLoading } from './PlayRequestState'

export function PlayQuizStart({ quizId }: { quizId: string }) {
  const quizzes = usePlayQuizzes()
  const start = useStartAttempt()

  if (quizzes.isPending) return <PlayLoading label="Loading quiz" />
  if (quizzes.isError) {
    return (
      <PlayError
        error={quizzes.error}
        retry={() => void quizzes.refetch()}
        pending={quizzes.isFetching}
      />
    )
  }

  const quiz = quizzes.data.find((item) => item.id === quizId)
  return (
    <Card>
      <Card.Header>
        <h1 className="text-2xl font-semibold wrap-anywhere">
          {quiz?.topicTitle ?? 'Quiz unavailable'}
        </h1>
      </Card.Header>
      <Card.Content>
        {quiz ? (
          <p>
            {quizKindTitle(quiz.kind)} · Question pool: {quiz.questionCount}
          </p>
        ) : (
          <p>This quiz is currently unavailable.</p>
        )}
      </Card.Content>
      <Card.Footer className="flex flex-wrap items-center gap-4">
        {quiz && (
          <Button
            isPending={start.isPending}
            onPress={() => start.mutate(quizId)}
          >
            Start quiz
          </Button>
        )}
        <Link
          className="rounded-sm text-accent underline focus-visible:outline-2 focus-visible:outline-accent"
          to="/play"
        >
          Other quizzes
        </Link>
      </Card.Footer>
      {start.isError && (
        <PlayError
          error={start.error}
          retry={() => start.mutate(quizId)}
          pending={start.isPending}
        />
      )}
    </Card>
  )
}
