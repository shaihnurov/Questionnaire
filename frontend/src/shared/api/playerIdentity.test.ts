import { afterEach, beforeEach, expect, it, vi } from 'vitest'

const storageKey = 'quiz-factory.player-id'
const uuid = /^[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}$/i

beforeEach(() => {
  vi.resetModules()
  localStorage.clear()
  sessionStorage.clear()
})

afterEach(() => vi.restoreAllMocks())

it('reuses the player GUID from localStorage on reload', async () => {
  const first = (await import('./playerIdentity')).getPlayerIdentity()
  expect(first).toEqual({
    id: expect.stringMatching(uuid),
    storage: 'localStorage',
  })
  expect(localStorage.getItem(storageKey)).toBe(first.id)

  vi.resetModules()
  expect((await import('./playerIdentity')).getPlayerIdentity()).toEqual(first)
})

it('resumes with sessionStorage if localStorage is unavailable', async () => {
  vi.spyOn(window, 'localStorage', 'get').mockImplementation(() => {
    throw new DOMException('Access denied', 'SecurityError')
  })

  const first = (await import('./playerIdentity')).getPlayerIdentity()
  expect(first).toEqual({
    id: expect.stringMatching(uuid),
    storage: 'sessionStorage',
  })
  expect(sessionStorage.getItem(storageKey)).toBe(first.id)

  vi.resetModules()
  expect((await import('./playerIdentity')).getPlayerIdentity()).toEqual(first)
})

it('keeps a stable in-memory GUID when both storage areas reject writes', async () => {
  vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
    throw new DOMException('Access denied', 'SecurityError')
  })

  const { getPlayerIdentity } = await import('./playerIdentity')
  const first = getPlayerIdentity()
  expect(first).toEqual({ id: expect.stringMatching(uuid), storage: 'memory' })
  expect(getPlayerIdentity()).toEqual(first)
})
