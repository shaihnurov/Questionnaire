import { Alert, Button } from '@heroui/react'

export function AdaptationNotice({
  message,
  retry,
  pending,
  inline = false,
  retryLabel,
}: {
  message: string
  retry?: () => void
  pending?: boolean
  inline?: boolean
  retryLabel?: string
}) {
  return (
    <Alert
      status={retry ? 'danger' : 'success'}
      className={
        inline
          ? 'shadow-overlay'
          : 'fixed right-4 bottom-4 z-20 w-96 max-w-[calc(100%-2rem)] shadow-overlay'
      }
    >
      <Alert.Indicator />
      <Alert.Content>
        <Alert.Title role={retry ? 'alert' : 'status'}>{message}</Alert.Title>
        {retry && (
          <Button
            aria-label={retryLabel}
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
