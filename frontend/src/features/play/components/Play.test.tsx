import {
  act,
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AppProviders } from '../../../app/AppProviders'
import { AppRoutes } from '../../../app/AppRoutes'
import {
  changeAttempt,
  getAttempt,
  getAttemptResult,
  listPlayQuizzes,
  PlayRequestError,
  startAttempt,
  type AnswerFeedback,
  type AttemptResult,
  type AttemptState,
  type PlayQuestion,
  type PlayQuiz,
} from '../api/play'

vi.mock(import('../../adaptation/api/adaptation'), () => ({
  getAdaptation: vi.fn(async () => ({
    startingDifficulty: 2,
    rules: { initial: 2, min: 1, max: 3, upPercent: 75, downPercent: 40 },
    events: [],
  })),
  resetAdaptation: vi.fn(),
}))

vi.mock(import('../api/play'), async (original) => ({
  ...(await original()),
  changeAttempt: vi.fn(),
  getAttempt: vi.fn(),
  getAttemptResult: vi.fn(),
  listPlayQuizzes: vi.fn(),
  startAttempt: vi.fn(),
}))

const quiz: PlayQuiz = {
  id: 'quiz',
  kind: 'PictureGuess',
  topicTitle: 'Spaceflight',
  questionCount: 6,
}

const first: PlayQuestion = {
  questionId: 'first',
  position: 1,
  text: 'Which spacecraft is pictured?',
  mechanic: 'ImageReveal',
  targetDifficulty: 2,
  servedDifficulty: 2,
  options: ['Voyager', 'Pioneer', 'Juno', 'Galileo'],
  revealCount: 0,
  imageUrl: 'https://example.test/spacecraft.png',
  imageAlt: 'Image to identify',
}

const second: PlayQuestion = {
  ...first,
  questionId: 'second',
  position: 2,
  text: 'Which probe visited Jupiter?',
  mechanic: 'MultipleChoice',
  servedDifficulty: 3,
  imageUrl: null,
  imageAlt: null,
}

const initial: AttemptState = {
  attemptId: 'attempt',
  quizId: quiz.id,
  score: 0,
  currentStreak: 0,
  answeredCount: 0,
  questionCount: 4,
  isCompleted: false,
  currentQuestion: first,
}

const next: AttemptState = {
  ...initial,
  score: 150,
  currentStreak: 1,
  answeredCount: 1,
  currentQuestion: second,
}

const finished: AttemptState = {
  ...next,
  score: 400,
  answeredCount: 4,
  isCompleted: true,
  currentQuestion: null,
}

const feedback: AnswerFeedback = {
  question: first,
  isCorrect: true,
  chosenOption: { optionIndex: 0, text: 'Voyager' },
  correctOption: { optionIndex: 0, text: 'Voyager' },
  points: 150,
  evidenceQuote: 'Voyager sent back these images.',
  fragment: {
    id: 'fragment',
    number: 1,
    text: 'Voyager sent back these images.',
  },
  sourceUrl: 'https://example.test/source',
  imageAttribution: {
    author: 'NASA',
    filePage: 'https://example.test/file',
    license: 'Public domain',
  },
}

const result: AttemptResult = {
  attemptId: initial.attemptId,
  quizId: quiz.id,
  score: 400,
  maximumScore: 500,
  bestStreak: 3,
  adaptation: null,
  questions: [
    {
      questionId: first.questionId,
      position: 1,
      text: first.text,
      chosenOption: feedback.chosenOption,
      correctOption: feedback.correctOption,
      isCorrect: feedback.isCorrect,
      points: feedback.points,
      targetDifficulty: first.targetDifficulty,
      servedDifficulty: first.servedDifficulty,
      evidenceQuote: feedback.evidenceQuote,
      sourceUrl: feedback.sourceUrl,
      imageAttribution: feedback.imageAttribution,
    },
  ],
}

const playUrl = '/play/quiz?attemptId=attempt'
const conflictNotice =
  'This question was already answered in another tab. Showing the current question.'

function renderRoute(url: string) {
  return render(
    <AppProviders>
      <MemoryRouter initialEntries={[url]}>
        <AppRoutes />
      </MemoryRouter>
    </AppProviders>,
  )
}

beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(listPlayQuizzes).mockResolvedValue([quiz])
  vi.mocked(getAttempt).mockResolvedValue(initial)
  vi.mocked(startAttempt).mockResolvedValue(initial)
  vi.mocked(getAttemptResult).mockResolvedValue(result)
})

describe('Play mode', () => {
  it('shows a loading state followed by an empty catalog', async () => {
    let finish!: (quizzes: PlayQuiz[]) => void
    vi.mocked(listPlayQuizzes).mockReturnValue(
      new Promise((resolve) => {
        finish = resolve
      }),
    )
    renderRoute('/play')

    expect(
      screen.getByRole('status', { name: 'Loading quizzes' }),
    ).toBeVisible()
    await act(() => finish([]))
    expect(
      await screen.findByText('No quizzes are ready to play yet.'),
    ).toBeVisible()
  })

  it('retries a failed catalog request and starts on explicit action', async () => {
    vi.mocked(listPlayQuizzes).mockRejectedValueOnce(
      new Error('Catalog unavailable.'),
    )
    renderRoute('/play')

    expect(await screen.findByText('Catalog unavailable.')).toBeVisible()
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    const link = await screen.findByRole('link', {
      name: 'Play Picture Guess: Spaceflight',
    })
    expect(screen.getByText('Question pool: 6')).toBeVisible()
    fireEvent.click(link)

    const start = await screen.findByRole('button', { name: 'Start quiz' })
    expect(startAttempt).not.toHaveBeenCalled()
    fireEvent.click(start)
    expect(await screen.findByText('Question 1 of 4')).toBeVisible()
    expect(startAttempt).toHaveBeenCalledOnce()
  })

  it('keeps feedback visible before Next and resumes at the next question after reload', async () => {
    vi.mocked(changeAttempt).mockResolvedValue({ state: next, feedback })
    const mounted = renderRoute(playUrl)

    const radioGroup = await screen.findByRole('radiogroup', {
      name: 'Answer options',
    })
    const choice = within(radioGroup).getByRole('radio', { name: 'Voyager' })
    expect(screen.getByRole('button', { name: 'Submit answer' })).toBeDisabled()
    choice.focus()
    expect(choice).toHaveFocus()
    fireEvent.click(choice)
    expect(choice).toBeChecked()
    fireEvent.click(screen.getByRole('button', { name: 'Submit answer' }))

    expect(
      await screen.findByRole('heading', { name: 'Correct' }),
    ).toBeVisible()
    expect(screen.getByText(feedback.evidenceQuote)).toBeVisible()
    expect(
      screen.getByRole('link', { name: 'Read the source' }),
    ).toHaveAttribute('href', feedback.sourceUrl)
    expect(screen.getByText('Score: 150')).toBeVisible()
    expect(screen.getByText('Streak: 1')).toBeVisible()
    expect(screen.getByRole('progressbar')).toHaveAttribute(
      'aria-valuenow',
      '1',
    )
    expect(screen.queryByText(second.text)).not.toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Next' }))
    expect(await screen.findByText('Question 2 of 4')).toBeVisible()

    mounted.unmount()
    vi.mocked(getAttempt).mockResolvedValue(next)
    renderRoute(playUrl)
    expect(await screen.findByText(second.text)).toBeVisible()
    expect(screen.queryByText(feedback.evidenceQuote)).not.toBeInTheDocument()
    expect(changeAttempt).toHaveBeenCalledOnce()
  })

  it('resumes saved reveals, retries a broken image, and caps the reveal control', async () => {
    const onceRevealed = { ...first, revealCount: 1 }
    const twiceRevealed = { ...first, revealCount: 2 }
    vi.mocked(getAttempt).mockResolvedValue({
      ...initial,
      currentQuestion: onceRevealed,
    })
    vi.mocked(changeAttempt).mockResolvedValueOnce({
      state: { ...initial, currentQuestion: twiceRevealed },
    })
    renderRoute(playUrl)

    const image = await screen.findByRole('img', { name: 'Image to identify' })
    expect(image).toHaveAttribute('src', first.imageUrl)
    expect(image).not.toHaveAttribute('title')
    expect(screen.queryByRole('tooltip')).not.toBeInTheDocument()
    expect(screen.queryByText('NASA', { exact: false })).not.toBeInTheDocument()
    expect(image).toHaveClass('blur-md')
    fireEvent.error(image)
    expect(screen.getByText('Image failed to load.')).toBeVisible()
    fireEvent.click(screen.getByRole('button', { name: 'Retry image' }))
    expect(
      screen.getByRole('img', { name: 'Image to identify' }),
    ).toHaveAttribute('src', first.imageUrl)

    const reveal = screen.getByRole('button', { name: 'Reveal more (-50)' })
    fireEvent.click(reveal)
    expect(await screen.findByText('2 of 2 reveals used')).toBeVisible()
    expect(reveal).toBeDisabled()
    expect(screen.getByRole('img', { name: 'Image to identify' })).toHaveClass(
      'blur-xs',
    )
    expect(changeAttempt).toHaveBeenCalledWith(initial.attemptId, {
      kind: 'reveal',
      body: { questionId: first.questionId, expectedRevealCount: 1 },
    })

    vi.mocked(changeAttempt).mockResolvedValueOnce({ state: next, feedback })
    fireEvent.click(screen.getByRole('radio', { name: 'Voyager' }))
    fireEvent.click(screen.getByRole('button', { name: 'Submit answer' }))
    expect(
      await screen.findByRole('link', { name: 'Image file page' }),
    ).toHaveAttribute('href', feedback.imageAttribution?.filePage)
  })

  it.each(['answer', 'reveal'])(
    'reloads state after a conflicting %s without resending it',
    async (kind) => {
      vi.mocked(getAttempt)
        .mockResolvedValueOnce(initial)
        .mockResolvedValue(next)
      vi.mocked(changeAttempt).mockRejectedValue(
        new PlayRequestError(409, 'This question is not current.'),
      )
      renderRoute(playUrl)

      if (kind === 'answer') {
        fireEvent.click(await screen.findByRole('radio', { name: 'Voyager' }))
        fireEvent.click(screen.getByRole('button', { name: 'Submit answer' }))
      } else {
        fireEvent.click(
          await screen.findByRole('button', { name: 'Reveal more (-50)' }),
        )
      }

      expect(await screen.findByText(second.text)).toBeVisible()
      expect(await screen.findByText(conflictNotice)).toBeVisible()
      expect(
        screen.queryByRole('button', { name: 'Retry' }),
      ).not.toBeInTheDocument()
      expect(getAttempt).toHaveBeenCalledTimes(2)
      expect(changeAttempt).toHaveBeenCalledWith(
        initial.attemptId,
        expect.objectContaining({
          kind,
          body: expect.objectContaining({ questionId: first.questionId }),
        }),
      )
      expect(changeAttempt).toHaveBeenCalledOnce()
    },
  )

  it('retries only the state request when a conflict is followed by a failed refresh', async () => {
    vi.mocked(getAttempt)
      .mockResolvedValueOnce(initial)
      .mockRejectedValueOnce(new Error('Could not load the attempt.'))
      .mockResolvedValue(initial)
    vi.mocked(changeAttempt).mockRejectedValue(
      new PlayRequestError(409, 'Conflict.'),
    )
    renderRoute(playUrl)

    fireEvent.click(
      await screen.findByRole('button', { name: 'Reveal more (-50)' }),
    )
    expect(await screen.findByText(conflictNotice)).toBeVisible()
    fireEvent.click(await screen.findByRole('button', { name: 'Retry' }))

    expect(
      await screen.findByRole('heading', { name: first.text }),
    ).toBeVisible()
    await waitFor(() =>
      expect(
        screen.queryByRole('button', { name: 'Retry' }),
      ).not.toBeInTheDocument(),
    )
    expect(getAttempt).toHaveBeenCalledTimes(3)
    expect(changeAttempt).toHaveBeenCalledOnce()
  })

  it('lets the player retry a final answer after an adaptation conflict', async () => {
    vi.mocked(getAttempt).mockResolvedValue({
      ...initial,
      answeredCount: 3,
      currentQuestion: { ...first, position: 4 },
    })
    vi.mocked(changeAttempt)
      .mockRejectedValueOnce(
        new PlayRequestError(
          409,
          'Starting difficulty changed. Try again.',
          'adaptation_version_conflict',
        ),
      )
      .mockResolvedValueOnce({ state: finished, feedback })
    renderRoute(playUrl)

    fireEvent.click(await screen.findByRole('radio', { name: 'Voyager' }))
    fireEvent.click(screen.getByRole('button', { name: 'Submit answer' }))
    expect(await screen.findByText('Starting difficulty changed. Try again.')).toBeVisible()
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    await waitFor(() => expect(changeAttempt).toHaveBeenCalledTimes(2))
    expect(changeAttempt).toHaveBeenLastCalledWith(initial.attemptId, {
      kind: 'answer',
      body: { questionId: first.questionId, optionIndex: 0 },
    })
    expect(screen.queryByText(conflictNotice)).not.toBeInTheDocument()
  })

  it('keeps the conflict message when the other tab completed the attempt', async () => {
    vi.mocked(getAttempt)
      .mockResolvedValueOnce(initial)
      .mockResolvedValue(finished)
    vi.mocked(changeAttempt).mockRejectedValue(
      new PlayRequestError(409, 'This question is not current.'),
    )
    renderRoute(playUrl)

    fireEvent.click(await screen.findByRole('radio', { name: 'Voyager' }))
    fireEvent.click(screen.getByRole('button', { name: 'Submit answer' }))
    expect(
      await screen.findByRole('heading', { name: 'Quiz results' }),
    ).toBeVisible()
    expect(screen.getByText(conflictNotice)).toBeVisible()
    expect(changeAttempt).toHaveBeenCalledOnce()
  })

  it('opens the completed result on reload and starts a fresh attempt with Play again', async () => {
    vi.mocked(getAttempt).mockResolvedValue(finished)
    const fresh = { ...initial, attemptId: 'fresh-attempt' }
    vi.mocked(startAttempt).mockResolvedValue(fresh)
    renderRoute(playUrl)

    expect(
      await screen.findByRole('heading', { name: 'Quiz results' }),
    ).toBeVisible()
    expect(screen.getByText('400 / 500')).toBeVisible()
    expect(screen.getByText('Gold')).toBeVisible()
    expect(screen.getByText('Best streak: 3')).toBeVisible()
    expect(
      screen.getByText('Target difficulty: 2 · Served difficulty: 2'),
    ).toBeVisible()
    expect(screen.getByRole('link', { name: 'Other quizzes' })).toHaveAttribute(
      'href',
      '/play',
    )

    vi.mocked(getAttempt).mockResolvedValue(fresh)
    fireEvent.click(screen.getByRole('button', { name: 'Play again' }))
    expect(await screen.findByText('Question 1 of 4')).toBeVisible()
    expect(startAttempt).toHaveBeenCalledWith(quiz.id, expect.anything())
  })
})
