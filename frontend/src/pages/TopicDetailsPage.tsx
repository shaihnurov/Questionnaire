import { useParams } from 'react-router'
import { TopicQuizList } from '../features/editor/components/TopicQuizList'
import { GenerationPanel } from '../features/generation/components/GenerationPanel'
import { TopicMaterials } from '../features/topics/components/TopicMaterials'

export function TopicDetailsPage() {
  const { id = '' } = useParams()
  return (
    <TopicMaterials
      id={id}
      generation={(details) => (
        <>
          <GenerationPanel
            key={id}
            topicId={id}
            eligible={details.isEligible}
            reason={details.ineligibilityReason}
            latest={details.latestGenerationJob}
            hasQuizzes={details.quizzes.length > 0}
          />
          <TopicQuizList quizzes={details.quizzes} />
        </>
      )}
    />
  )
}
