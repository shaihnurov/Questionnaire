import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { getPlayerIdentity } from '../../../shared/api/playerIdentity'
import {
  adaptationQueryKey,
  playResultQueryKey,
} from '../../../shared/api/playerQueries'
import { getAdaptation, resetAdaptation } from '../api/adaptation'

export function useAdaptation() {
  const { id } = getPlayerIdentity()
  return useQuery({
    queryKey: adaptationQueryKey(id),
    queryFn: ({ signal }) => getAdaptation(id, signal),
    retry: false,
  })
}

export function useResetAdaptation() {
  const cache = useQueryClient()
  const { id } = getPlayerIdentity()
  const queryKey = adaptationQueryKey(id)
  return useMutation({
    mutationFn: () => resetAdaptation(id),
    retry: false,
    onMutate: () => cache.cancelQueries({ queryKey, exact: true }),
    onSuccess: (adaptation) => {
      cache.setQueryData(queryKey, adaptation)
      cache.removeQueries({ queryKey: playResultQueryKey, type: 'inactive' })
      void cache.invalidateQueries({ queryKey: playResultQueryKey })
    },
  })
}
