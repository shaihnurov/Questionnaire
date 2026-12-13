const storageKey = 'quiz-factory.player-id'
const uuidPattern = /^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i

type PlayerIdentity = {
  id: string
  storage: 'localStorage' | 'sessionStorage' | 'memory'
}

let identity: PlayerIdentity | undefined

function generateId() {
  if (globalThis.crypto.randomUUID) return globalThis.crypto.randomUUID()

  const bytes = globalThis.crypto.getRandomValues(new Uint8Array(16))
  bytes[6] = (bytes[6] & 15) | 64
  bytes[8] = (bytes[8] & 63) | 128
  const hex = Array.from(bytes, (byte) =>
    byte.toString(16).padStart(2, '0'),
  ).join('')
  return [
    hex.slice(0, 8),
    hex.slice(8, 12),
    hex.slice(12, 16),
    hex.slice(16, 20),
    hex.slice(20),
  ].join('-')
}

export function getPlayerIdentity(): PlayerIdentity {
  if (identity) return identity

  for (const storage of ['localStorage', 'sessionStorage'] as const) {
    try {
      const area = window[storage]
      const saved = area.getItem(storageKey)
      if (
        saved &&
        uuidPattern.test(saved) &&
        saved !== '00000000-0000-0000-0000-000000000000'
      ) {
        return (identity = { id: saved, storage })
      }

      const id = generateId()
      area.setItem(storageKey, id)
      return (identity = { id, storage })
    } catch {
      // Доступ к хранилищу может быть ограничен настройками браузера
    }
  }

  return (identity = { id: generateId(), storage: 'memory' })
}

export function playerHeader(playerId = getPlayerIdentity().id) {
  return { 'X-Player-Id': playerId }
}
