import { apiClient } from '../../../shared/api/client'
import type { components } from '../../../shared/api/schema'
import { playerHeader } from '../../../shared/api/playerIdentity'

type Schemas = components['schemas']

export type PlayQuestion = Schemas['PlayQuestionDto']
export type AnswerFeedback = Schemas['AnswerFeedbackDto']
export type ImageAttribution = Schemas['PlayImageAttributionDto']
export type PlayQuiz = Schemas['PlayQuizDto']
export type AttemptState = Schemas['AttemptStateDto']
export type AttemptResult = Schemas['AttemptResultDto']

export type AttemptChange =
  | { kind: 'answer'; body: Schemas['AnswerRequest'] }
  | { kind: 'reveal'; body: Schemas['RevealRequest'] }

export class PlayRequestError extends Error {
  readonly status: number

  readonly code?: string

  constructor(status: number, message: string, code?: string) {
    super(message)
    this.status = status
    this.code = code
  }
}

function unwrap<T>(
  {
    data,
    error,
    response,
  }: {
    data?: T
    error?: { title?: string | null; code?: unknown }
    response: Response
  },
  message: string,
): T {
  if (data !== undefined) return data
  throw new PlayRequestError(
    response.status,
    error?.title ?? message,
    typeof error?.code === 'string' ? error.code : undefined,
  )
}

export async function listPlayQuizzes(signal: AbortSignal) {
  return unwrap(
    await apiClient.GET('/play/quizzes', {
      params: { header: playerHeader() },
      signal,
    }),
    'Could not load quizzes.',
  )
}

export async function startAttempt(id: string) {
  return unwrap(
    await apiClient.POST('/play/quizzes/{id}/attempts', {
      params: { path: { id }, header: playerHeader() },
    }),
    'Could not start the quiz.',
  )
}

export async function getAttempt(id: string, signal: AbortSignal) {
  return unwrap(
    await apiClient.GET('/attempts/{id}', {
      params: { path: { id }, header: playerHeader() },
      signal,
    }),
    'Could not load the attempt.',
  )
}

export async function changeAttempt(
  id: string,
  change: AttemptChange,
): Promise<{ state: AttemptState; feedback?: AnswerFeedback }> {
  const params = { path: { id }, header: playerHeader() }
  if (change.kind === 'answer') {
    return unwrap(
      await apiClient.POST('/attempts/{id}/answer', {
        params,
        body: change.body,
      }),
      'Could not submit the answer.',
    )
  }

  const state = unwrap(
    await apiClient.POST('/attempts/{id}/reveal', {
      params,
      body: change.body,
    }),
    'Could not reveal the image.',
  )
  return { state }
}

export async function getAttemptResult(id: string, signal: AbortSignal) {
  return unwrap(
    await apiClient.GET('/attempts/{id}/result', {
      params: { path: { id }, header: playerHeader() },
      signal,
    }),
    'Could not load the result.',
  )
}
