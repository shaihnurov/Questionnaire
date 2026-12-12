import { apiClient } from '../../../shared/api/client'
import type { components } from '../../../shared/api/schema'

type Schemas = components['schemas']

export type Quiz = Schemas['QuizDetailsDto']
export type QuizQuestion = Schemas['QuizQuestionDto']
export type QuizSummary = Schemas['QuizSummaryDto']
export type QuizVersion = Schemas['QuizVersionRequest']['version']
export type QuizUpdate = Schemas['UpdateQuizQuestionRequest']

export type QuizWrite =
  | { action: 'update'; questionId: string; body: QuizUpdate }
  | {
      action: 'enable' | 'disable'
      questionId: string
      body: Schemas['QuizVersionRequest']
    }
  | { action: 'ready'; body: Schemas['QuizVersionRequest'] }

export class QuizRequestError extends Error {
  readonly status: number
  readonly readiness?: Schemas['QuizReadinessProblemDetails']

  constructor(
    status: number,
    message: string,
    readiness?: Schemas['QuizReadinessProblemDetails'],
  ) {
    super(message)
    this.status = status
    this.readiness = readiness
  }
}

export async function getQuiz(id: string, signal: AbortSignal) {
  const { data, response } = await apiClient.GET('/quizzes/{id}', {
    params: { path: { id } },
    signal,
  })
  if (response.status === 404) return null
  if (!data) throw new Error('Could not load the quiz.')
  return data
}

export async function writeQuiz(id: string, write: QuizWrite) {
  const { action, body } = write
  const result =
    write.action === 'ready'
      ? await apiClient.POST('/quizzes/{id}/ready', {
          params: { path: { id } },
          body,
        })
      : write.action === 'update'
        ? await apiClient.PUT('/quizzes/{id}/questions/{questionId}', {
            params: { path: { id, questionId: write.questionId } },
            body: write.body,
          })
        : await apiClient.POST(
            action === 'enable'
              ? '/quizzes/{id}/questions/{questionId}/enable'
              : '/quizzes/{id}/questions/{questionId}/disable',
            {
              params: { path: { id, questionId: write.questionId } },
              body,
            },
          )
  const { data, error, response } = result
  if (data) return data
  const readiness =
    response.status === 422 &&
    error &&
    'code' in error &&
    error.code === 'insufficient_enabled_questions' &&
    'requiredEnabledQuestions' in error &&
    'enabledQuestions' in error
      ? error
      : undefined
  throw new QuizRequestError(
    response.status,
    error?.title ?? 'Could not save the quiz.',
    readiness,
  )
}
