import { useParams } from 'react-router'
import { TopicMaterials } from '../features/topics/components/TopicMaterials'

export function TopicDetailsPage() {
  const { id = '' } = useParams()
  return <TopicMaterials id={id} />
}
