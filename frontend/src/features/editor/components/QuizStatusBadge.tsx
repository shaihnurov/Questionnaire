import { Chip } from '@heroui/react'

export function QuizStatusBadge({ status }: { status: string }) {
  const ready = status === 'ReadyForPublication'
  return (
    <Chip
      size="sm"
      variant="soft"
      color={ready ? 'success' : status === 'Editing' ? 'accent' : 'default'}
    >
      {ready ? 'Ready' : status}
    </Chip>
  )
}
