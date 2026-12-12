import { useEffect } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  enqueue,
  getGenerationStatus,
  getJob,
  type Job,
} from '../api/generation'

function active(job?: Job | null) {
  return job?.state === 'Pending' || job?.state === 'Running'
}

export function useGeneration(topicId: string, latest?: Job | null) {
  const cache = useQueryClient()
  const status = useQuery({
    queryKey: ['generation', 'status'],
    queryFn: ({ signal }) => getGenerationStatus(signal),
    retry: false,
  })
  const mutationKey = ['enqueue', topicId]
  const start = useMutation({
    mutationKey,
    mutationFn: enqueue,
    onError: () => {
      void cache.invalidateQueries({ queryKey: ['topics', topicId] })
      void status.refetch()
    },
  })
  const id = start.data ?? latest?.id
  const polling = useQuery({
    queryKey: ['generation', 'job', id, start.data ? start.submittedAt : 0],
    queryFn: ({ signal }) => getJob(id!, signal),
    enabled: !!id && (!!start.data || active(latest)),
    initialData: !start.data ? (latest ?? undefined) : undefined,
    retry: false,
    refetchInterval: (query) =>
      query.state.status !== 'error' && active(query.state.data) ? 2000 : false,
    refetchOnWindowFocus: (query) => active(query.state.data),
    refetchOnReconnect: (query) => active(query.state.data),
  })
  const job = start.data || active(latest) ? polling.data : latest
  const finished = polling.isFetchedAfterMount && !!job && !active(job)
  useEffect(() => {
    if (finished)
      void cache.invalidateQueries({ queryKey: ['topics', topicId] })
  }, [cache, finished, topicId, id])

  const busy = start.isPending || (!!id && polling.isPending) || active(job)
  function submit(retryId?: string) {
    if (busy || cache.isMutating({ mutationKey }) > 0) return
    start.mutate({ topicId, retryId })
  }
  return { job, status, start, polling, busy, submit }
}
