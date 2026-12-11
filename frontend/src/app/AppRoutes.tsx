import { Navigate, Route, Routes } from 'react-router'
import { PlaceholderPage } from '../pages/PlaceholderPage'
import { TopicDetailsPage } from '../pages/TopicDetailsPage'
import { TopicsPage } from '../pages/TopicsPage'
import { AppLayout } from './layouts/AppLayout'
import { EditorLayout } from './layouts/EditorLayout'
import { PlayLayout } from './layouts/PlayLayout'

export function AppRoutes() {
  return (
    <Routes>
      <Route element={<AppLayout />}>
        <Route index element={<Navigate to="/editor/topics" replace />} />
        <Route path="editor" element={<EditorLayout />}>
          <Route index element={<Navigate to="topics" replace />} />
          <Route path="topics" element={<TopicsPage />} />
          <Route path="topics/:id" element={<TopicDetailsPage />} />
          <Route
            path="quizzes/:id"
            element={<PlaceholderPage title="Редактирование викторины" />}
          />
          <Route
            path="adaptation"
            element={<PlaceholderPage title="Адаптация" />}
          />
        </Route>
        <Route path="play" element={<PlayLayout />}>
          <Route index element={<PlaceholderPage title="Викторины" />} />
          <Route
            path=":quizId"
            element={<PlaceholderPage title="Прохождение викторины" />}
          />
          <Route
            path="attempts/:id"
            element={<PlaceholderPage title="Результаты попытки" />}
          />
        </Route>
        <Route
          path="*"
          element={
            <main className="mx-auto max-w-3xl px-4 py-8">
              <PlaceholderPage
                title="Страница не найдена"
                description="Выберите раздел в меню."
              />
            </main>
          }
        />
      </Route>
    </Routes>
  )
}
