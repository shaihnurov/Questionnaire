import {
  fireEvent,
  render,
  screen,
  waitFor,
  within,
} from '@testing-library/react'
import { Link, MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AppProviders } from '../../../app/AppProviders'
import { AppRoutes } from '../../../app/AppRoutes'
import {
  getAttemptResult,
  listPlayQuizzes,
  type AttemptResult,
} from '../../play/api/play'
import {
  getAdaptation,
  resetAdaptation,
  type Adaptation,
} from '../api/adaptation'

vi.mock(import('../api/adaptation'), () => ({
  getAdaptation: vi.fn(),
  resetAdaptation: vi.fn(),
}))

vi.mock(import('../../play/api/play'), async (original) => ({
  ...(await original()),
  getAttemptResult: vi.fn(),
  listPlayQuizzes: vi.fn(),
}))

const empty: Adaptation = {
  startingDifficulty: 2,
  rules: { initial: 2, min: 1, max: 3, upPercent: 75, downPercent: 40 },
  events: [],
}
const adapted: Adaptation = {
  ...empty,
  startingDifficulty: 3,
  events: [
    {
      id: 'event',
      occurredAt: '2026-12-12T12:00:00Z',
      signal: 'HighScore',
      attemptId: 'attempt',
      quizKind: 'QuickFacts',
      topicTitle: 'Spaceflight',
      scorePercent: 75,
      oldValue: 2,
      newValue: 3,
      reason: 'you scored 75%',
    },
  ],
}
const resultPath = '/play/attempts/attempt'
const result: AttemptResult = {
  attemptId: 'attempt',
  quizId: 'quiz',
  score: 300,
  maximumScore: 400,
  bestStreak: 3,
  questions: [],
  adaptation: { oldValue: 2, newValue: 3, reason: 'you scored 75%' },
}

function renderRoute(path = '/editor/adaptation') {
  return render(
    <AppProviders>
      <MemoryRouter initialEntries={[path]}>
        <Link to={resultPath}>Open test result</Link>
        <AppRoutes />
      </MemoryRouter>
    </AppProviders>,
  )
}

async function openResetDialog() {
  const reset = await screen.findByRole('button', { name: 'Reset' })
  reset.focus()
  fireEvent.click(reset)
  return screen.findByRole('alertdialog', { name: 'Reset adaptation?' })
}

beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(getAdaptation).mockResolvedValue(adapted)
  vi.mocked(resetAdaptation).mockResolvedValue(empty)
  vi.mocked(getAttemptResult).mockResolvedValue(result)
  vi.mocked(listPlayQuizzes).mockResolvedValue([])
})

describe('Player adaptation', () => {
  it('shows a loading state while the player history is requested', async () => {
    vi.mocked(getAdaptation).mockImplementation(() => new Promise(() => {}))
    renderRoute()
    expect(
      await screen.findByRole('status', { name: 'Loading adaptation' }),
    ).toBeVisible()
  })

  it('retries a failed query and shows empty history with the difficulty rules', async () => {
    vi.mocked(getAdaptation)
      .mockRejectedValueOnce(new Error('Could not load adaptation.'))
      .mockResolvedValue(empty)
    renderRoute()

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not load adaptation.',
    )
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText('No adaptation events yet')).toBeVisible()
    expect(screen.getByText('Score at least 75%')).toBeVisible()
    expect(screen.getByText('Score at most 40%')).toBeVisible()
  })

  it('offers a separate retry when both catalog requests fail', async () => {
    vi.mocked(getAdaptation)
      .mockRejectedValueOnce(new Error('Could not load adaptation.'))
      .mockResolvedValue(empty)
    vi.mocked(listPlayQuizzes).mockRejectedValue(
      new Error('Could not load quizzes.'),
    )
    renderRoute('/play')

    expect(await screen.findByText('Could not load quizzes.')).toBeVisible()
    fireEvent.click(
      await screen.findByRole('button', {
        name: 'Retry loading starting difficulty',
      }),
    )
    expect(await screen.findByText('Your starting difficulty: 2')).toBeVisible()
    expect(screen.getByRole('button', { name: 'Retry' })).toBeVisible()
  })

  it('renders the event and closes confirmation without making a reset request', async () => {
    renderRoute()
    expect(
      await screen.findByRole('link', { name: 'View attempt result' }),
    ).toHaveAttribute('href', resultPath)
    expect(screen.getByText('Spaceflight')).toBeVisible()
    expect(screen.getByText(/Quick Facts/)).toBeVisible()
    expect(screen.getByText(/Score 75%/)).toBeVisible()
    expect(screen.getByText('you scored 75%.')).toBeVisible()

    const dialog = await openResetDialog()
    const cancel = within(dialog).getByRole('button', { name: 'Cancel' })
    await waitFor(() => expect(cancel).toHaveFocus())
    fireEvent.click(cancel)

    await waitFor(() =>
      expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument(),
    )
    await waitFor(() =>
      expect(screen.getByRole('button', { name: 'Reset' })).toHaveFocus(),
    )
    expect(resetAdaptation).not.toHaveBeenCalled()
  })

  it('keeps history on a reset error and asks for confirmation again on Retry', async () => {
    vi.mocked(resetAdaptation).mockRejectedValueOnce(
      new Error('Could not reset adaptation.'),
    )
    renderRoute()

    const dialog = await openResetDialog()
    fireEvent.click(
      within(dialog).getByRole('button', { name: 'Reset adaptation' }),
    )
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not reset adaptation.',
    )
    expect(screen.getByText('Spaceflight')).toBeVisible()

    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByRole('alertdialog')).toBeVisible()
    expect(resetAdaptation).toHaveBeenCalledTimes(1)
  })

  it('refreshes the catalog and hides the adaptation card on a previously viewed result after reset', async () => {
    renderRoute(resultPath)
    expect(
      await screen.findByText(
        'Starting difficulty 2 → 3 because you scored 75%.',
      ),
    ).toBeVisible()
    fireEvent.click(screen.getByRole('link', { name: 'View adaptation' }))
    const dialog = await openResetDialog()
    vi.mocked(resetAdaptation).mockImplementationOnce(async () => {
      vi.mocked(getAdaptation).mockResolvedValue(empty)
      vi.mocked(getAttemptResult).mockResolvedValue({
        ...result,
        adaptation: null,
      })
      return empty
    })
    fireEvent.click(
      within(dialog).getByRole('button', { name: 'Reset adaptation' }),
    )

    expect(await screen.findByText('Adaptation reset.')).toBeVisible()
    expect(screen.getByText('No adaptation events yet')).toBeVisible()
    expect(resetAdaptation).toHaveBeenCalledTimes(1)

    fireEvent.click(screen.getByRole('link', { name: 'Play' }))
    expect(await screen.findByText('Your starting difficulty: 2')).toBeVisible()
    fireEvent.click(screen.getByRole('link', { name: 'Open test result' }))
    expect(
      await screen.findByRole('heading', { name: 'Question review' }),
    ).toBeVisible()
    expect(
      screen.queryByRole('heading', { name: 'Adaptation' }),
    ).not.toBeInTheDocument()
  })
})
