import { Navigate, Route, Routes } from 'react-router'
import { AdaptationPage } from '../pages/AdaptationPage'
import { PlaceholderPage } from '../pages/PlaceholderPage'
import { PlayAttemptPage } from '../pages/PlayAttemptPage'
import { PlayCatalogPage } from '../pages/PlayCatalogPage'
import { PlayResultPage } from '../pages/PlayResultPage'
import { QuizEditorPage } from '../pages/QuizEditorPage'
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
          <Route path="quizzes/:id" element={<QuizEditorPage />} />
          <Route path="adaptation" element={<AdaptationPage />} />
        </Route>
        <Route path="play" element={<PlayLayout />}>
          <Route index element={<PlayCatalogPage />} />
          <Route path=":quizId" element={<PlayAttemptPage />} />
          <Route path="attempts/:id" element={<PlayResultPage />} />
        </Route>
        <Route
          path="*"
          element={
            <main className="mx-auto max-w-3xl px-4 py-8">
              <PlaceholderPage
                title="Page not found"
                description="Choose a section from the menu."
              />
            </main>
          }
        />
      </Route>
    </Routes>
  )
}
