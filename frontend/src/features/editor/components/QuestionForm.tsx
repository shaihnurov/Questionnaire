import {
  Button,
  Input,
  Label,
  Radio,
  RadioGroup,
  TextArea,
  TextField,
} from '@heroui/react'
import { useState } from 'react'
import type { QuizQuestion, QuizUpdate } from '../api/quizzes'

export function QuestionForm({
  question,
  pending,
  disabled,
  onSave,
  onCancel,
}: {
  question: QuizQuestion
  pending: boolean
  disabled: boolean
  onSave: (content: Pick<QuizUpdate, 'text' | 'options'>) => void
  onCancel: () => void
}) {
  const [text, setText] = useState(question.text)
  const [options, setOptions] = useState(() =>
    question.options.map((option) => option.text),
  )
  const [correct, setCorrect] = useState(() =>
    String(question.options.findIndex((option) => option.isCorrect)),
  )
  const isTrueFalse = question.mechanic === 'TrueFalse'

  return (
    <form
      className="grid gap-3"
      onSubmit={(event) => {
        event.preventDefault()
        if (disabled) return
        onSave({
          text,
          options: options.map((option, index) => ({
            text: option,
            isCorrect: String(index) === correct,
          })),
        })
      }}
    >
      <TextField
        value={text}
        onChange={setText}
        isRequired
        isDisabled={disabled}
      >
        <Label>Question text</Label>
        <TextArea autoFocus rows={3} />
      </TextField>
      {!isTrueFalse &&
        options.map((option, index) => (
          <TextField
            key={index}
            value={option}
            onChange={(value) =>
              setOptions((current) =>
                current.map((item, position) =>
                  position === index ? value : item,
                ),
              )
            }
            isRequired
            isDisabled={disabled}
          >
            <Label>Option {index + 1} text</Label>
            <Input />
          </TextField>
        ))}
      <RadioGroup
        value={correct}
        onChange={setCorrect}
        isRequired
        isDisabled={disabled}
      >
        <Label>Correct answer</Label>
        {options.map((option, index) => (
          <Radio key={index} value={String(index)}>
            <Radio.Content>
              <Radio.Control>
                <Radio.Indicator />
              </Radio.Control>
              {isTrueFalse ? option : `Option ${index + 1}`}
            </Radio.Content>
          </Radio>
        ))}
      </RadioGroup>
      <div className="flex flex-wrap gap-2">
        <Button type="submit" isPending={pending} isDisabled={disabled}>
          Save question
        </Button>
        <Button variant="tertiary" onPress={onCancel} isDisabled={pending}>
          Cancel
        </Button>
      </div>
    </form>
  )
}
