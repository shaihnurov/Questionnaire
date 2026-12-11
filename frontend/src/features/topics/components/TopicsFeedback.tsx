import { Alert, Button, Skeleton } from '@heroui/react'

export function TopicsLoading({ label }: { label: string }) {
  return (
    <div role="status" aria-label={label} className="grid gap-3">
      <Skeleton className="h-20 rounded-lg" />
      <Skeleton className="h-32 rounded-lg" />
    </div>
  )
}

export function TopicsError({
  message,
  retry,
  retrying = false,
}: {
  message: string
  retry: () => void
  retrying?: boolean
}) {
  return (
    <Alert
      status="danger"
      className="fixed right-4 bottom-4 left-4 z-10 ml-auto max-w-sm"
    >
      <Alert.Indicator />
      <Alert.Content>
        <Alert.Title role="alert">{message}</Alert.Title>
        <Button
          size="sm"
          variant="tertiary"
          onPress={retry}
          isPending={retrying}
        >
          {retrying ? 'Загрузка…' : 'Повторить'}
        </Button>
      </Alert.Content>
    </Alert>
  )
}
