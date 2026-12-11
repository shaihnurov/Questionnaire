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
    ['/', 'Темы'],
    ['/editor', 'Темы'],
    ['/editor/topics/topic-1', 'Материалы по теме'],
    ['/editor/quizzes/quiz-1', 'Редактирование викторины'],
    ['/editor/adaptation', 'Адаптация'],
    ['/play', 'Викторины'],
    ['/play/quiz-1', 'Прохождение викторины'],
    ['/play/attempts/attempt-1', 'Результаты попытки'],
    ['/missing', 'Страница не найдена'],
  ])('открывает %s', (path, title) => {
    renderRoute(path)
    expect(screen.getByRole('heading', { name: title, level: 1 })).toBeVisible()
  })

  it('переключается из редактора в игру', () => {
    renderRoute('/editor/topics')
    expect(
      screen.getByRole('navigation', { name: 'Разделы редактора' }),
    ).toBeVisible()

    fireEvent.click(screen.getByRole('link', { name: 'Игра' }))

    expect(screen.getByRole('heading', { name: 'Викторины' })).toBeVisible()
    expect(
      screen.queryByRole('navigation', { name: 'Разделы редактора' }),
    ).not.toBeInTheDocument()
  })
})
