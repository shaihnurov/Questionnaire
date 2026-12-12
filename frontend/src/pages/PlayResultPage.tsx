import { useParams } from 'react-router'
import { PlayResult } from '../features/play/components/PlayResult'

export function PlayResultPage() {
  const { id = '' } = useParams()
  return <PlayResult key={id} id={id} />
}
