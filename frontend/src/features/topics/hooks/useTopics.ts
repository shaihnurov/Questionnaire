import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { getTopic, listTopics, refreshTopics } from '../api/topics'

const topicsKey = ['topics'] as const

export function useTopics() {
  const cache = useQueryClient()
  const query = useQuery({
    queryKey: topicsKey,
    queryFn: ({ signal }) => listTopics(signal),
    retry: false,
  })
  const refresh = useMutation({
    mutationFn: refreshTopics,
    onSuccess: async (topics) => {
      await cache.cancelQueries({ queryKey: topicsKey, exact: true })
      cache.setQueryData(topicsKey, topics)
    },
  })
  return { query, refresh }
}

export function useTopic(id: string) {
  return useQuery({
    queryKey: [...topicsKey, id],
    queryFn: ({ signal }) => getTopic(id, signal),
    retry: false,
  })
}
