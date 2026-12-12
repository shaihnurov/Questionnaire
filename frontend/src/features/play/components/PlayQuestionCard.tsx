import { Button, Card, Radio, RadioGroup } from '@heroui/react'
import { useEffect, useRef, useState } from 'react'
import type { PlayQuestion } from '../api/play'
import { PlayImage } from './PlayImage'

export function PlayQuestionCard({
  question,
  pending,
  submitting,
  revealing,
  onAnswer,
  onReveal,
}: {
  question: PlayQuestion
  pending: boolean
  submitting: boolean
  revealing: boolean
  onAnswer: (optionIndex: number) => void
  onReveal: () => void
}) {
  const [selected, setSelected] = useState('')
  const heading = useRef<HTMLHeadingElement>(null)
  useEffect(() => heading.current?.focus(), [])

  return (
    <Card>
      <Card.Header>
        <h2
          ref={heading}
          tabIndex={-1}
          className="text-xl font-semibold wrap-anywhere"
        >
          {question.text}
        </h2>
      </Card.Header>
      <Card.Content className="grid gap-4">
        <PlayImage question={question} />
        {question.mechanic === 'ImageReveal' && (
          <div className="flex flex-wrap items-center gap-3">
            <Button
              variant="secondary"
              isDisabled={pending || Number(question.revealCount) >= 2}
              isPending={revealing}
              onPress={onReveal}
            >
              Reveal more (-50)
            </Button>
            <span className="text-sm text-muted" role="status">
              {question.revealCount} of 2 reveals used
            </span>
          </div>
        )}
        <form
          className="grid gap-4"
          onSubmit={(event) => {
            event.preventDefault()
            if (selected !== '' && !pending) onAnswer(Number(selected))
          }}
        >
          <RadioGroup
            aria-label="Answer options"
            isDisabled={pending}
            value={selected}
            onChange={setSelected}
          >
            {question.options.map((option, index) => (
              <Radio key={option} value={String(index)}>
                <Radio.Content className="min-w-0 wrap-anywhere">
                  <Radio.Control>
                    <Radio.Indicator />
                  </Radio.Control>
                  {option}
                </Radio.Content>
              </Radio>
            ))}
          </RadioGroup>
          <Button
            className="justify-self-start"
            type="submit"
            isDisabled={selected === '' || pending}
            isPending={submitting}
          >
            Submit answer
          </Button>
        </form>
      </Card.Content>
    </Card>
  )
}
