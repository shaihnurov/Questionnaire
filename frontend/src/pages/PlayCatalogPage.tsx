import { AdaptationNotice } from '../features/adaptation/components/AdaptationNotice'
import { StartingDifficulty } from '../features/adaptation/components/StartingDifficulty'
import { useAdaptation } from '../features/adaptation/hooks/useAdaptation'
import { PlayQuizCatalog } from '../features/play/components/PlayQuizCatalog'

export function PlayCatalogPage() {
  const adaptation = useAdaptation()
  return (
    <PlayQuizCatalog
      startingDifficulty={
        <StartingDifficulty
          value={adaptation.data?.startingDifficulty}
          loading={adaptation.isPending}
        />
      }
      startingDifficultyNotice={
        adaptation.isError && (
          <AdaptationNotice
            inline
            message={adaptation.error.message}
            pending={adaptation.isFetching}
            retry={() => void adaptation.refetch()}
            retryLabel="Retry loading starting difficulty"
          />
        )
      }
    />
  )
}
