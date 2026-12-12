import { fireEvent, render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AppProviders } from '../../../app/AppProviders'
import { getQuiz, QuizRequestError, writeQuiz, type Quiz } from '../api/quizzes'
import { QuizEditor } from './QuizEditor'

vi.mock('../api/quizzes', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../api/quizzes')>()),
  getQuiz: vi.fn(),
  writeQuiz: vi.fn(),
}))

const quiz: Quiz = {
  id: 'quiz',
  kind: 'MixedChallenge',
  status: 'Draft',
  version: 0,
  topic: { id: 'topic', title: 'Topic title' },
  sourceSnapshot: {
    id: 'snapshot',
    url: 'https://en.wikipedia.org/wiki/Special:PermanentLink/123',
  },
  questions: [
    {
      id: 'text',
      text: 'Which fact is correct?',
      mechanic: 'MultipleChoice',
      difficulty: 1,
      isEnabled: true,
      fragment: {
        id: 'source',
        number: 2,
        text: 'Before. Exact quote. After.',
      },
      evidenceQuote: 'Exact quote.',
      options: [
        { text: 'Alpha', isCorrect: true },
        { text: 'Beta', isCorrect: false },
        { text: 'Gamma', isCorrect: false },
        { text: 'Delta', isCorrect: false },
      ],
      image: null,
    },
    {
      id: 'image',
      text: 'What is shown?',
      mechanic: 'ImageReveal',
      difficulty: 2,
      isEnabled: true,
      fragment: { id: 'source', number: 2, text: 'An article about insects.' },
      evidenceQuote: 'Photo of a butterfly.',
      options: [
        { text: 'Butterfly', isCorrect: true },
        { text: 'Dragonfly', isCorrect: false },
        { text: 'Wasp', isCorrect: false },
        { text: 'Ant', isCorrect: false },
      ],
      image: {
        id: 'photo',
        url: 'https://example.test/photo.jpg',
        description: 'Photo of a butterfly.',
        author: 'A. Photographer',
        license: 'CC BY 4.0',
        filePage: 'https://example.test/file',
      },
    },
  ],
}

function renderQuiz() {
  return render(
    <AppProviders>
      <MemoryRouter>
        <QuizEditor id={quiz.id} />
      </MemoryRouter>
    </AppProviders>,
  )
}

beforeEach(() => {
  vi.resetAllMocks()
})

describe('Редактор викторины', () => {
  it('показывает загрузку, ошибку и пустое состояние после повтора', async () => {
    vi.mocked(getQuiz)
      .mockRejectedValueOnce(new Error())
      .mockResolvedValue(null)
    renderQuiz()

    expect(screen.getByRole('status', { name: 'Loading quiz' })).toBeVisible()
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not load the quiz.',
    )
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByText('Quiz not found.')).toBeVisible()
  })

  it('показывает пустой пул открытой викторины', async () => {
    vi.mocked(getQuiz).mockResolvedValue({ ...quiz, questions: [] })
    renderQuiz()

    expect(await screen.findByText('This quiz has no questions.')).toBeVisible()
  })

  it('сохраняет правку с версией формы, затем показывает сохранённый результат', async () => {
    const [question, imageQuestion] = quiz.questions
    const options = question.options.map((option, index) => ({
      text: index === 1 ? 'New option' : option.text,
      isCorrect: index === 1,
    }))
    vi.mocked(getQuiz)
      .mockResolvedValueOnce(quiz)
      .mockResolvedValue({
        ...quiz,
        status: 'Editing',
        version: 1,
        questions: [{ ...question, text: 'New text', options }, imageQuestion],
      })
    vi.mocked(writeQuiz).mockResolvedValue({
      id: quiz.id,
      status: 'Editing',
      version: 1,
    })
    renderQuiz()

    expect(await screen.findByText('Draft')).toBeVisible()
    expect(screen.getByText('Exact quote.').tagName).toBe('MARK')
    expect(
      screen.getAllByRole('link', { name: 'Article revision' })[0],
    ).toHaveAttribute('href', quiz.sourceSnapshot.url)
    fireEvent.click(screen.getAllByRole('button', { name: 'Edit question' })[0])
    fireEvent.change(screen.getByRole('textbox', { name: 'Question text' }), {
      target: { value: 'New text' },
    })
    fireEvent.change(screen.getByRole('textbox', { name: 'Option 2 text' }), {
      target: { value: 'New option' },
    })
    const correct = screen.getByRole('radiogroup', { name: 'Correct answer' })
    fireEvent.click(within(correct).getByRole('radio', { name: 'Option 2' }))
    fireEvent.click(screen.getByRole('button', { name: 'Save question' }))

    expect(await screen.findByText('Saved successfully.')).toBeVisible()
    expect(screen.getByText('Editing')).toBeVisible()
    expect(screen.getByText('New text')).toBeVisible()
    expect(screen.getByText('New option').parentElement).toHaveTextContent(
      'Correct',
    )
    expect(writeQuiz).toHaveBeenCalledWith(quiz.id, {
      action: 'update',
      questionId: question.id,
      body: { version: 0, text: 'New text', options },
    })
  })

  it('предлагает загрузить свежую версию после конфликта и сохраняет черновик до выбора', async () => {
    vi.mocked(getQuiz)
      .mockResolvedValueOnce(quiz)
      .mockResolvedValue({
        ...quiz,
        status: 'ReadyForPublication',
        version: 1,
      })
    vi.mocked(writeQuiz).mockRejectedValueOnce(
      new QuizRequestError(409, 'Version conflict'),
    )
    renderQuiz()

    fireEvent.click(
      (await screen.findAllByRole('button', { name: 'Edit question' }))[0],
    )
    const text = screen.getByRole('textbox', { name: 'Question text' })
    expect(text).toHaveFocus()
    fireEvent.change(text, { target: { value: 'Unsaved text' } })
    fireEvent.click(screen.getByRole('button', { name: 'Save question' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'changed after you opened it',
    )
    expect(text).toHaveValue('Unsaved text')
    fireEvent.click(
      screen.getByRole('button', { name: 'Reload and discard draft' }),
    )
    expect(await screen.findByText('Ready')).toBeVisible()
    expect(screen.queryByRole('textbox', { name: 'Question text' })).toBeNull()
    expect(writeQuiz).toHaveBeenCalledTimes(1)
  })

  it('показывает исходное описание, атрибуцию и повторяет загрузку изображения', async () => {
    vi.mocked(getQuiz).mockResolvedValue(quiz)
    renderQuiz()

    const image = await screen.findByRole('img', {
      name: 'Photo of a butterfly.',
    })
    expect(screen.getByText('Photo of a butterfly.').tagName).toBe('BLOCKQUOTE')
    expect(screen.getByText('A. Photographer · CC BY 4.0')).toBeVisible()
    expect(screen.getByRole('link', { name: 'File page' })).toHaveAttribute(
      'href',
      'https://example.test/file',
    )
    fireEvent.error(image)
    expect(screen.getByText('Image failed to load.')).toBeVisible()
    fireEvent.click(screen.getByRole('button', { name: 'Retry image' }))
    expect(screen.getByRole('img')).toHaveAttribute(
      'src',
      'https://example.test/photo.jpg?retry=1',
    )
  })

  it('показывает оба счётчика при отказе в готовности и поясняет порог Picture Guess', async () => {
    vi.mocked(getQuiz).mockResolvedValue({ ...quiz, kind: 'PictureGuess' })
    vi.mocked(writeQuiz).mockRejectedValue(
      new QuizRequestError(422, 'Too few questions', {
        code: 'insufficient_enabled_questions',
        requiredEnabledQuestions: 4,
        enabledQuestions: 2,
      }),
    )
    renderQuiz()

    fireEvent.click(await screen.findByRole('button', { name: 'Mark ready' }))
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'At least 4 enabled questions are required. This quiz has 2 enabled questions.',
    )
    expect(
      screen.getByText(
        /Disabling image questions can make Picture Guess unpublishable/,
      ),
    ).toBeVisible()
    expect(writeQuiz).toHaveBeenCalledWith(quiz.id, {
      action: 'ready',
      body: { version: 0 },
    })
  })

  it('отключает и включает вопрос с последней полученной версией', async () => {
    const [question, imageQuestion] = quiz.questions
    vi.mocked(getQuiz)
      .mockResolvedValueOnce(quiz)
      .mockResolvedValueOnce({
        ...quiz,
        status: 'Editing',
        version: 1,
        questions: [{ ...question, isEnabled: false }, imageQuestion],
      })
      .mockResolvedValue({ ...quiz, status: 'Editing', version: 2 })
    vi.mocked(writeQuiz)
      .mockResolvedValueOnce({ id: quiz.id, status: 'Editing', version: 1 })
      .mockResolvedValueOnce({ id: quiz.id, status: 'Editing', version: 2 })
    renderQuiz()

    fireEvent.click(
      (await screen.findAllByRole('button', { name: 'Disable' }))[0],
    )
    expect(await screen.findByText('Saved successfully.')).toBeVisible()
    fireEvent.click(screen.getByRole('button', { name: 'Enable' }))
    expect(await screen.findByText('2 of 2 questions enabled')).toBeVisible()
    expect(writeQuiz).toHaveBeenNthCalledWith(1, quiz.id, {
      action: 'disable',
      questionId: question.id,
      body: { version: 0 },
    })
    expect(writeQuiz).toHaveBeenNthCalledWith(2, quiz.id, {
      action: 'enable',
      questionId: question.id,
      body: { version: 1 },
    })
  })

  it('показывает фиксированные True и False в доступной радиогруппе', async () => {
    vi.mocked(getQuiz).mockResolvedValue({
      ...quiz,
      questions: [
        {
          ...quiz.questions[0],
          mechanic: 'TrueFalse',
          options: [
            { text: 'True', isCorrect: true },
            { text: 'False', isCorrect: false },
          ],
        },
      ],
    })
    renderQuiz()

    fireEvent.click(
      await screen.findByRole('button', { name: 'Edit question' }),
    )
    expect(screen.queryByRole('textbox', { name: 'Option 1 text' })).toBeNull()
    const group = screen.getByRole('radiogroup', { name: 'Correct answer' })
    expect(within(group).getByRole('radio', { name: 'True' })).toBeChecked()
    expect(within(group).getByRole('radio', { name: 'False' })).toBeEnabled()
  })
})
