import { useParams } from 'react-router'
import { QuizEditor } from '../features/editor/components/QuizEditor'

export function QuizEditorPage() {
  const { id = '' } = useParams()
  return <QuizEditor key={id} id={id} />
}
