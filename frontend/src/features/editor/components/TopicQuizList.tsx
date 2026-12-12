import { Card } from '@heroui/react'
import { Link } from 'react-router'
import type { QuizSummary } from '../api/quizzes'
import { quizKindTitle } from '../../../shared/quizKind'
import { QuizStatusBadge } from './QuizStatusBadge'

const date = new Intl.DateTimeFormat('en-US', {
  dateStyle: 'medium',
  timeStyle: 'short',
})

export function TopicQuizList({ quizzes }: { quizzes: QuizSummary[] }) {
  return (
    <Card>
      <Card.Header>
        <Card.Title>Quizzes</Card.Title>
      </Card.Header>
      <Card.Content>
        {quizzes.length === 0 ? (
          <p className="text-sm text-muted">No quizzes for this topic yet.</p>
        ) : (
          <ul className="divide-y divide-separator">
            {quizzes.map((quiz) => (
              <li
                key={quiz.id}
                className="flex flex-wrap items-center gap-x-3 gap-y-1 py-2"
              >
                <Link
                  className="font-medium text-accent underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
                  to={`/editor/quizzes/${quiz.id}`}
                >
                  {quizKindTitle(quiz.kind)}
                </Link>
                <QuizStatusBadge status={quiz.status} />
                {quiz.generationQueuedAt && (
                  <time
                    className="text-sm text-muted"
                    dateTime={quiz.generationQueuedAt}
                  >
                    {date.format(new Date(quiz.generationQueuedAt))}
                  </time>
                )}
              </li>
            ))}
          </ul>
        )}
      </Card.Content>
    </Card>
  )
}
