import { useParams, useSearchParams } from 'react-router'
import { PlayAttempt } from '../features/play/components/PlayAttempt'
import { PlayQuizStart } from '../features/play/components/PlayQuizStart'

export function PlayAttemptPage() {
  const { quizId = '' } = useParams()
  const [params] = useSearchParams()
  const attemptId = params.get('attemptId')

  return attemptId ? (
    <PlayAttempt key={attemptId} id={attemptId} quizId={quizId} />
  ) : (
    <PlayQuizStart key={quizId} quizId={quizId} />
  )
}
