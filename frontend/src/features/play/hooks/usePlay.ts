import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { getPlayerIdentity } from '../../../shared/api/playerIdentity'
import {
  adaptationQueryKey,
  playResultQueryKey,
} from '../../../shared/api/playerQueries'
import {
  changeAttempt,
  getAttempt,
  getAttemptResult,
  listPlayQuizzes,
  PlayRequestError,
  startAttempt,
  type AttemptChange,
} from '../api/play'
import { playAttemptPath } from '../model/playPaths'

function attemptKey(id: string) {
  return ['play', 'attempt', id]
}

export function usePlayQuizzes() {
  return useQuery({
    queryKey: ['play', 'quizzes'],
    queryFn: ({ signal }) => listPlayQuizzes(signal),
    retry: false,
  })
}

export function useStartAttempt() {
  const cache = useQueryClient()
  const navigate = useNavigate()
  return useMutation({
    mutationFn: startAttempt,
    onSuccess: (state) => {
      cache.setQueryData(attemptKey(state.attemptId), state)
      void navigate(playAttemptPath(state.quizId, state.attemptId))
    },
  })
}

export function useAttempt(id: string) {
  const cache = useQueryClient()
  const queryKey = attemptKey(id)
  const state = useQuery({
    queryKey,
    queryFn: ({ signal }) => getAttempt(id, signal),
    retry: false,
  })
  const change = useMutation({
    mutationFn: (command: AttemptChange) => changeAttempt(id, command),
    retry: false,
    onMutate: () => cache.cancelQueries({ queryKey, exact: true }),
    onSuccess: (result) => {
      cache.setQueryData(queryKey, result.state)
      if (result.state.isCompleted) {
        void cache.invalidateQueries({
          queryKey: adaptationQueryKey(getPlayerIdentity().id),
          exact: true,
        })
      }
    },
    onError: () => cache.invalidateQueries({ queryKey, exact: true }),
  })
  const hasConflict =
    change.error instanceof PlayRequestError &&
    change.error.status === 409 &&
    change.error.code !== 'adaptation_version_conflict'

  async function retryChange() {
    const command = change.variables
    const latest = await state.refetch()
    if (hasConflict || !latest.isSuccess || !command) return

    const current = latest.data.currentQuestion
    change.reset()
    if (
      current?.questionId === command.body.questionId &&
      (command.kind === 'answer' ||
        Number(current.revealCount) ===
          Number(command.body.expectedRevealCount))
    ) {
      change.mutate(command)
    }
  }

  return { state, change, hasConflict, retryChange }
}

export function useAttemptResult(id: string) {
  return useQuery({
    queryKey: [...playResultQueryKey, id],
    queryFn: async ({ signal }) => {
      try {
        return { result: await getAttemptResult(id, signal) }
      } catch (error) {
        if (!(error instanceof PlayRequestError) || error.status !== 409)
          throw error
        const attempt = await getAttempt(id, signal)
        if (attempt.isCompleted)
          return { result: await getAttemptResult(id, signal) }
        return { resume: playAttemptPath(attempt.quizId, id) }
      }
    },
    retry: false,
  })
}
