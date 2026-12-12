import { apiClient } from '../../../shared/api/client'
import type { components } from '../../../shared/api/schema'

export type Job = components['schemas']['GenerationJobDto']

export async function getGenerationStatus(signal: AbortSignal) {
  const { data } = await apiClient.GET('/generation/status', { signal })
  if (!data) throw new Error('Could not check model settings.')
  return data
}

export async function getJob(id: string, signal: AbortSignal) {
  const { data } = await apiClient.GET('/jobs/{id}', {
    params: { path: { id } },
    signal,
  })
  if (!data) throw new Error('Could not load generation progress.')
  return data
}

export async function enqueue({
  topicId,
  retryId,
}: {
  topicId: string
  retryId?: string
}) {
  const { data, error, response } = retryId
    ? await apiClient.POST('/jobs/{id}/retry', {
        params: { path: { id: retryId } },
      })
    : await apiClient.POST('/topics/{id}/generate', {
        params: { path: { id: topicId } },
      })
  if (data) return data.jobId
  if (
    response.status === 409 &&
    error &&
    'jobId' in error &&
    typeof error.jobId === 'string'
  )
    return error.jobId
  throw new Error(error?.title ?? 'Could not start generation.')
}
