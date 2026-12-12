import { Button, Card, Link } from '@heroui/react'
import { useEffect, useRef } from 'react'
import type { AnswerFeedback } from '../api/play'
import { PlayImage } from './PlayImage'

export function PlayFeedback({
  feedback,
  next,
}: {
  feedback: AnswerFeedback
  next: () => void
}) {
  const heading = useRef<HTMLHeadingElement>(null)
  useEffect(() => heading.current?.focus(), [])

  return (
    <Card>
      <Card.Header>
        <h2 ref={heading} tabIndex={-1} className="text-xl font-semibold">
          {feedback.isCorrect ? 'Correct' : 'Incorrect'}
        </h2>
        <p className="text-muted">{feedback.points} points</p>
      </Card.Header>
      <Card.Content className="grid gap-4 wrap-anywhere">
        <p className="font-medium">{feedback.question.text}</p>
        <p>
          Your answer: {feedback.chosenOption.text}
          <br />
          Correct answer: {feedback.correctOption.text}
        </p>
        <PlayImage
          question={feedback.question}
          answered
          attribution={feedback.imageAttribution}
        />
        <blockquote className="border-s-2 border-border ps-3">
          {feedback.evidenceQuote}
        </blockquote>
        <Link className="w-fit" href={feedback.sourceUrl}>
          Read the source
        </Link>
      </Card.Content>
      <Card.Footer>
        <Button onPress={next}>Next</Button>
      </Card.Footer>
    </Card>
  )
}
