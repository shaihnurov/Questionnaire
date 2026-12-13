import { apiClient } from '../../../shared/api/client'
import { playerHeader } from '../../../shared/api/playerIdentity'
import type { components } from '../../../shared/api/schema'

export type Adaptation = components['schemas']['AdaptationDto']

export async function getAdaptation(playerId: string, signal: AbortSignal) {
  const { data, error } = await apiClient.GET('/adaptation', {
    params: { header: playerHeader(playerId) },
    signal,
  })
  if (data) return data
  throw new Error(error?.title ?? 'Could not load adaptation.')
}

export async function resetAdaptation(playerId: string) {
  const { data, error } = await apiClient.DELETE('/adaptation', {
    params: { header: playerHeader(playerId) },
  })
  if (data) return data
  throw new Error(error?.title ?? 'Could not reset adaptation.')
}
