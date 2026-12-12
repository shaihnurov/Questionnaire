import { Alert, Button, Card, Chip, Skeleton } from '@heroui/react'
import { useState } from 'react'
import { Link } from 'react-router'
import {
  QuizRequestError,
  type QuizQuestion,
  type QuizVersion,
} from '../api/quizzes'
import { useQuizEditor } from '../hooks/useQuizEditor'
import { quizKindTitle } from '../../../shared/quizKind'
import { QuestionForm } from './QuestionForm'
import { QuestionSource } from './QuestionSource'
import { QuizStatusBadge } from './QuizStatusBadge'

const mechanics: Record<string, string> = {
  MultipleChoice: 'Multiple Choice',
  TrueFalse: 'True or False',
  ImageReveal: 'Image Reveal',
}

const notification = 'fixed inset-x-4 bottom-4 z-10 ml-auto max-w-sm'

function QuestionPreview({ question }: { question: QuizQuestion }) {
  return (
    <>
      <p className="font-medium wrap-anywhere">{question.text}</p>
      <ol className="grid gap-2">
        {question.options.map((option, index) => (
          <li
            key={index}
            className="flex flex-wrap items-baseline gap-x-2 gap-y-1 rounded-md bg-surface-secondary px-3 py-2 text-sm wrap-anywhere"
          >
            <span>{option.text}</span>
            {option.isCorrect && (
              <Chip size="sm" color="success" variant="soft">
                Correct
              </Chip>
            )}
          </li>
        ))}
      </ol>
    </>
  )
}

export function QuizEditor({ id }: { id: string }) {
  const { query, write } = useQuizEditor(id)
  const [editing, setEditing] = useState<{
    questionId: string
    version: QuizVersion
  } | null>(null)
  const [reloadingConflict, setReloadingConflict] = useState(false)
  const error = write.error
  const requestError = error instanceof QuizRequestError ? error : null
  const conflict = requestError?.status === 409
  const readiness = requestError?.readiness
  const quiz = query.data
  const blocked = write.isPending || conflict || query.isError
  const canRetryWrite = error && (!requestError || requestError.status >= 500)

  async function reloadConflict() {
    setReloadingConflict(true)
    const result = await query.refetch()
    setReloadingConflict(false)
    if (result.isSuccess) {
      setEditing(null)
      write.reset()
    }
  }

  return (
    <section className="grid min-w-0 gap-4">
      <Link
        className="w-fit text-accent underline focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-accent"
        to={quiz ? `/editor/topics/${quiz.topic.id}` : '/editor/topics'}
      >
        {quiz ? `Back to ${quiz.topic.title}` : 'Back to topics'}
      </Link>
      {!quiz && <h1 className="text-2xl font-semibold">Edit quiz</h1>}
      {query.isPending && (
        <div role="status" aria-label="Loading quiz" className="grid gap-3">
          <Skeleton className="h-20 rounded-lg" />
          <Skeleton className="h-40 rounded-lg" />
        </div>
      )}
      {query.isSuccess && (!quiz || quiz.questions.length === 0) && (
        <p className="text-muted">
          {quiz ? 'This quiz has no questions.' : 'Quiz not found.'}
        </p>
      )}
      {quiz && (
        <>
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div className="grid gap-1">
              <div className="flex flex-wrap items-center gap-2">
                <h1 className="text-2xl font-semibold">
                  {quizKindTitle(quiz.kind)}
                </h1>
                <QuizStatusBadge status={quiz.status} />
              </div>
              <p className="text-sm text-muted">
                {quiz.questions.filter((question) => question.isEnabled).length}{' '}
                of {quiz.questions.length} questions enabled
              </p>
            </div>
            <Button
              isDisabled={
                blocked || !!editing || quiz.status === 'ReadyForPublication'
              }
              isPending={write.isPending && write.variables?.action === 'ready'}
              onPress={() =>
                write.mutate({
                  action: 'ready',
                  body: { version: quiz.version },
                })
              }
            >
              Mark ready
            </Button>
          </div>
          {quiz.questions.map((question, index) => {
            const active = editing?.questionId === question.id
            const toggling =
              write.isPending &&
              write.variables?.action !== 'ready' &&
              write.variables?.action !== 'update' &&
              write.variables?.questionId === question.id
            return (
              <Card key={question.id} className="min-w-0">
                <Card.Header className="flex flex-wrap items-center gap-2">
                  <Card.Title>Question {index + 1}</Card.Title>
                  <Chip size="sm" variant="soft">
                    {mechanics[question.mechanic] ?? question.mechanic}
                  </Chip>
                  <span className="text-sm text-muted">
                    Difficulty {question.difficulty}
                  </span>
                  {!question.isEnabled && (
                    <Chip size="sm" variant="soft" color="warning">
                      Disabled
                    </Chip>
                  )}
                </Card.Header>
                <Card.Content className="grid min-w-0 grid-cols-1 gap-4 lg:grid-cols-2">
                  <div className="grid min-w-0 content-start gap-3">
                    {active ? (
                      <QuestionForm
                        question={question}
                        pending={
                          write.isPending &&
                          write.variables?.action === 'update'
                        }
                        disabled={blocked}
                        onCancel={() => {
                          setEditing(null)
                          if (!conflict) write.reset()
                        }}
                        onSave={(content) =>
                          write.mutate(
                            {
                              action: 'update',
                              questionId: question.id,
                              body: { ...content, version: editing.version },
                            },
                            { onSuccess: () => setEditing(null) },
                          )
                        }
                      />
                    ) : (
                      <QuestionPreview question={question} />
                    )}
                    <div className="flex flex-wrap gap-2">
                      {!active && (
                        <Button
                          size="sm"
                          variant="secondary"
                          isDisabled={blocked || !!editing}
                          onPress={() => {
                            write.reset()
                            setEditing({
                              questionId: question.id,
                              version: quiz.version,
                            })
                          }}
                        >
                          Edit question
                        </Button>
                      )}
                      <Button
                        size="sm"
                        variant="outline"
                        isDisabled={blocked || !!editing}
                        isPending={toggling}
                        onPress={() =>
                          write.mutate({
                            action: question.isEnabled ? 'disable' : 'enable',
                            questionId: question.id,
                            body: { version: quiz.version },
                          })
                        }
                      >
                        {question.isEnabled ? 'Disable' : 'Enable'}
                      </Button>
                    </div>
                  </div>
                  <QuestionSource
                    question={question}
                    url={quiz.sourceSnapshot.url}
                  />
                </Card.Content>
              </Card>
            )
          })}
        </>
      )}
      {(query.isError || error) && (
        <Alert status="danger" className={notification}>
          <Alert.Indicator />
          <Alert.Content>
            <Alert.Title role="alert">
              {conflict
                ? 'This quiz changed after you opened it. Reload to continue.'
                : query.isError
                  ? write.isSuccess
                    ? 'Saved successfully. Could not reload the quiz.'
                    : 'Could not load the quiz.'
                  : readiness
                    ? `At least ${readiness.requiredEnabledQuestions} enabled questions are required. This quiz has ${readiness.enabledQuestions} enabled ${Number(readiness.enabledQuestions) === 1 ? 'question' : 'questions'}.`
                    : (requestError?.message ?? 'Could not save the quiz.')}
            </Alert.Title>
            {readiness && quiz?.kind === 'PictureGuess' && (
              <Alert.Description>
                Disabling image questions can make Picture Guess unpublishable
                because it needs at least {readiness.requiredEnabledQuestions}{' '}
                enabled questions.
              </Alert.Description>
            )}
            {conflict ? (
              <Button
                size="sm"
                variant="tertiary"
                onPress={reloadConflict}
                isPending={reloadingConflict}
              >
                {editing ? 'Reload and discard draft' : 'Reload quiz'}
              </Button>
            ) : query.isError || canRetryWrite ? (
              <Button
                size="sm"
                variant="tertiary"
                isPending={query.isFetching || write.isPending}
                onPress={() => {
                  if (query.isError) void query.refetch()
                  else if (write.variables)
                    write.mutate(write.variables, {
                      onSuccess: () => setEditing(null),
                    })
                }}
              >
                Retry
              </Button>
            ) : null}
          </Alert.Content>
        </Alert>
      )}
      {write.isSuccess && !query.isError && (
        <Alert status="success" className={notification}>
          <Alert.Indicator />
          <Alert.Content>
            <Alert.Title role="status">Saved successfully.</Alert.Title>
            <Button size="sm" variant="tertiary" onPress={() => write.reset()}>
              Dismiss
            </Button>
          </Alert.Content>
        </Alert>
      )}
    </section>
  )
}
