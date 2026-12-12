import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { describe, expect, it } from 'vitest'
import { AppProviders } from './AppProviders'
import { AppRoutes } from './AppRoutes'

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
    ['/play', 'Quizzes'],
    ['/play/quiz-1', 'Play quiz'],
    ['/play/attempts/attempt-1', 'Attempt results'],
    ['/missing', 'Page not found'],
  ])('открывает %s', (path, title) => {
    renderRoute(path)
    expect(screen.getByRole('heading', { name: title, level: 1 })).toBeVisible()
  })

  it('переключается из редактора в игру', () => {
    renderRoute('/editor/topics')
    expect(
      screen.getByRole('navigation', { name: 'Editor sections' }),
    ).toBeVisible()

    fireEvent.click(screen.getByRole('link', { name: 'Play' }))

    expect(screen.getByRole('heading', { name: 'Quizzes' })).toBeVisible()
    expect(
      screen.queryByRole('navigation', { name: 'Editor sections' }),
    ).not.toBeInTheDocument()
  })
})
