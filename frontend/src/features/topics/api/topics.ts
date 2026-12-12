import type { components } from '../../../shared/api/schema'
import { apiClient } from '../../../shared/api/client'

export type TopicSummary = components['schemas']['TopicSummaryDto']
export type TopicDetails = components['schemas']['TopicDetailsDto']
export type TopicImage = components['schemas']['SourceImage']

export async function listTopics(signal: AbortSignal) {
  const { data } = await apiClient.GET('/topics', { signal })
  if (!data) throw new Error('Could not load topics.')
  return data
}

export async function refreshTopics() {
  const { data } = await apiClient.POST('/topics/refresh')
  if (!data) throw new Error('Could not refresh Wikipedia topics.')
  return data
}

export async function getTopic(id: string, signal: AbortSignal) {
  const { data, response } = await apiClient.GET('/topics/{id}', {
    params: { path: { id } },
    signal,
  })
  if (response.status === 404) return null
  if (!data) throw new Error('Could not load topic materials.')
  return data
}
