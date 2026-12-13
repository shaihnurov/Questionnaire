export function adaptationQueryKey(playerId: string) {
  return ['adaptation', playerId] as const
}

export const playResultQueryKey = ['play', 'result'] as const
