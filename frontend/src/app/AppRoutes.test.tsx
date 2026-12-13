import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { describe, expect, it, vi } from 'vitest'
import { AppProviders } from './AppProviders'
import { AppRoutes } from './AppRoutes'

vi.mock(import('../features/adaptation/api/adaptation'), () => ({
  getAdaptation: vi.fn().mockResolvedValue({
    startingDifficulty: 2,
    rules: { initial: 2, min: 1, max: 3, upPercent: 75, downPercent: 40 },
    events: [],
  }),
  resetAdaptation: vi.fn(),
}))

vi.mock(import('../features/play/api/play'), async (original) => ({
  ...(await original()),
  listPlayQuizzes: vi.fn().mockResolvedValue([
    {
      id: 'quiz-1',
      kind: 'QuickFacts',
      topicTitle: 'Spaceflight',
      questionCount: 6,
    },
  ]),
  getAttemptResult: vi.fn().mockResolvedValue({
    attemptId: 'attempt-1',
    quizId: 'quiz-1',
    score: 200,
    maximumScore: 400,
    bestStreak: 2,
    questions: [],
    adaptation: null,
  }),
}))

function renderRoute(path: string) {
  return render(
    <AppProviders>
      <MemoryRouter initialEntries={[path]}>
        <AppRoutes />
      </MemoryRouter>
    </AppProviders>,
  )
}

describe('Маршруты приложения', () => {
  it.each([
    ['/', 'Topics'],
    ['/editor', 'Topics'],
    ['/editor/topics/topic-1', 'Topic materials'],
    ['/editor/quizzes/quiz-1', 'Edit quiz'],
    ['/editor/adaptation', 'Adaptation'],
    ['/play', 'Play quizzes'],
    ['/play/quiz-1', 'Spaceflight'],
    ['/play/attempts/attempt-1', 'Quiz results'],
    ['/missing', 'Page not found'],
  ])('открывает %s', async (path, title) => {
    renderRoute(path)
    expect(
      await screen.findByRole('heading', { name: title, level: 1 }),
    ).toBeVisible()
  })

  it('переключается из редактора в игру', () => {
    renderRoute('/editor/topics')
    expect(
      screen.getByRole('navigation', { name: 'Editor sections' }),
    ).toBeVisible()

    fireEvent.click(screen.getByRole('link', { name: 'Play' }))

    expect(screen.getByRole('heading', { name: 'Play quizzes' })).toBeVisible()
    expect(
      screen.queryByRole('navigation', { name: 'Editor sections' }),
    ).not.toBeInTheDocument()
  })
})
