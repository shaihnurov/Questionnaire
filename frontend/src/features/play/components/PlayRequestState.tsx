import { Alert, Button, Skeleton } from '@heroui/react'

const notificationClass =
  'fixed right-4 bottom-4 z-20 w-96 max-w-[calc(100%-2rem)] shadow-overlay'

export function PlayLoading({ label }: { label: string }) {
  return (
    <div role="status" aria-label={label} className="grid gap-3">
      <Skeleton className="h-7 w-40 rounded-md" />
      <Skeleton className="h-32 rounded-lg" />
    </div>
  )
}

export function PlayError({
  error,
  retry,
  pending = false,
  inline = false,
}: {
  error: Error
  retry: () => void
  pending?: boolean
  inline?: boolean
}) {
  return (
    <Alert
      status="danger"
      className={inline ? 'shadow-overlay' : notificationClass}
    >
      <Alert.Indicator />
      <Alert.Content>
        <Alert.Title role="alert">{error.message}</Alert.Title>
        <Button
          size="sm"
          variant="secondary"
          isPending={pending}
          onPress={retry}
        >
          Retry
        </Button>
      </Alert.Content>
    </Alert>
  )
}

export function PlayQuestionConflict({
  retry,
  pending = false,
}: {
  retry?: () => void
  pending?: boolean
}) {
  return (
    <Alert status="warning" className={notificationClass}>
      <Alert.Indicator />
      <Alert.Content>
        <Alert.Title role="alert">
          This question was already answered in another tab. Showing the current
          question.
        </Alert.Title>
        {retry && (
          <Button
            size="sm"
            variant="secondary"
            isPending={pending}
            onPress={retry}
          >
            Retry
          </Button>
        )}
      </Alert.Content>
    </Alert>
  )
}
