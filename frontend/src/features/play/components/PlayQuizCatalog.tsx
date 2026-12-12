import { Card, Chip } from '@heroui/react'
import { Link } from 'react-router'
import { quizKindTitle } from '../../../shared/quizKind'
import { usePlayQuizzes } from '../hooks/usePlay'
import { PlayError, PlayLoading } from './PlayRequestState'

export function PlayQuizCatalog() {
  const quizzes = usePlayQuizzes()

  return (
    <section className="grid gap-5">
      <h1 className="text-2xl font-semibold">Play quizzes</h1>
      {quizzes.isPending ? (
        <PlayLoading label="Loading quizzes" />
      ) : quizzes.isError ? (
        <PlayError
          error={quizzes.error}
          retry={() => void quizzes.refetch()}
          pending={quizzes.isFetching}
        />
      ) : quizzes.data.length === 0 ? (
        <Card>
          <Card.Content>No quizzes are ready to play yet.</Card.Content>
        </Card>
      ) : (
        <ul className="grid min-w-0 gap-4 sm:grid-cols-2">
          {quizzes.data.map((quiz) => (
            <li key={quiz.id} className="min-w-0">
              <Card className="h-full">
                <Card.Header className="items-start gap-2">
                  <Chip size="sm">{quizKindTitle(quiz.kind)}</Chip>
                  <Card.Title className="wrap-anywhere">
                    {quiz.topicTitle}
                  </Card.Title>
                </Card.Header>
                <Card.Content className="text-sm text-muted">
                  Question pool: {quiz.questionCount}
                </Card.Content>
                <Card.Footer>
                  <Link
                    className="w-fit rounded-sm font-medium text-accent underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                    to={`/play/${quiz.id}`}
                    aria-label={`Play ${quizKindTitle(quiz.kind)}: ${quiz.topicTitle}`}
                  >
                    Play quiz
                  </Link>
                </Card.Footer>
              </Card>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}
