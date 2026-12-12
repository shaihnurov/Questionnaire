import { Card } from '@heroui/react'

type PlaceholderPageProps = {
  title: string
  description?: string
}

export function PlaceholderPage({
  title,
  description = 'This section is under development.',
}: PlaceholderPageProps) {
  return (
    <Card>
      <Card.Header>
        <h1 className="text-xl font-semibold">{title}</h1>
        <Card.Description>{description}</Card.Description>
      </Card.Header>
    </Card>
  )
}
