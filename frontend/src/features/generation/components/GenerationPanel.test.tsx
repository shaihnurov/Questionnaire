import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { AppProviders } from '../../../app/AppProviders'
import {
  enqueue,
  getGenerationStatus,
  getJob,
  type Job,
} from '../api/generation'
import { GenerationPanel } from './GenerationPanel'

vi.mock('../api/generation', () => ({
  enqueue: vi.fn(),
  getJob: vi.fn(),
  getGenerationStatus: vi.fn(),
}))

const running: Job = {
  id: 'job-1',
  topicId: 'topic-1',
  stage: 'Generating',
  state: 'Running',
  completedQuizzes: 2,
  totalQuizzes: 5,
  error: null,
  quizzes: [],
  failedQuizzes: [],
}
const failed: Job = {
  ...running,
  stage: 'Validating',
  state: 'Failed',
  error: 'One or more quizzes did not pass validation.',
  completedQuizzes: 5,
  quizzes: [{ id: 'quiz-facts', kind: 'QuickFacts' }],
  failedQuizzes: [
    {
      kind: 'DeepDive',
      reasons: [
        {
          slot: 2,
          code: 'duplicate_text',
          message: 'Duplicate question text.',
        },
      ],
    },
  ],
}
const completed: Job = {
  ...running,
  stage: 'Saving',
  state: 'Completed',
  completedQuizzes: 5,
  quizzes: [
    'QuickFacts',
    'TrueOrFalse',
    'PictureGuess',
    'DeepDive',
    'MixedChallenge',
  ].map((kind, i) => ({ kind, id: 'quiz-' + i })),
}

function show(latest?: Job) {
  return render(
    <AppProviders>
      <MemoryRouter>
        <GenerationPanel
          topicId="topic-1"
          eligible
          reason={null}
          latest={latest}
        />
      </MemoryRouter>
    </AppProviders>,
  )
}

beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(getGenerationStatus).mockResolvedValue({
    isConfigured: true,
    reason: null,
  })
  vi.mocked(enqueue).mockResolvedValue(running.id)
})

describe('Quiz generation', () => {
  it('disables generation and retry without a model', async () => {
    vi.mocked(getGenerationStatus).mockResolvedValue({
      isConfigured: false,
      reason: 'Configure Llm__Model.',
    })
    show(failed)
    expect(await screen.findByText('Configure Llm__Model.')).toBeVisible()
    expect(
      screen.getByRole('button', { name: 'Generate again' }),
    ).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Retry' })).toBeDisabled()
    expect(getJob).not.toHaveBeenCalled()
  })

  it('starts once, displays progress and stops polling after completion', async () => {
    vi.mocked(getJob)
      .mockResolvedValueOnce(running)
      .mockResolvedValue(completed)
    show()
    await screen.findByText('No quizzes generated yet.')
    const button = screen.getByRole('button', { name: 'Generate 5 quizzes' })
    fireEvent.click(button)
    fireEvent.click(button)
    expect(await screen.findByText(/Generating quiz 3 of 5/)).toBeVisible()
    expect(button).toBeDisabled()
    expect(enqueue).toHaveBeenCalledTimes(1)
    expect(screen.getByRole('progressbar')).toHaveAttribute(
      'aria-valuenow',
      '2',
    )
    await screen.findByText('5 quizzes saved', {}, { timeout: 3500 })
    await new Promise((resolve) => setTimeout(resolve, 2200))
    expect(getJob).toHaveBeenCalledTimes(2)
    expect(screen.getByRole('button', { name: 'Generate again' })).toBeEnabled()
  }, 8000)

  it('restores a running job without a sixth quiz', async () => {
    vi.mocked(getJob).mockResolvedValue({ ...running, completedQuizzes: 5 })
    show(running)
    expect(await screen.findByText(/All 5 quizzes generated/)).toBeVisible()
    expect(screen.queryByText(/quiz 6 of 5/)).not.toBeInTheDocument()
    expect(enqueue).not.toHaveBeenCalled()
  })

  it('retries the same job with progress from its saved quizzes', async () => {
    vi.mocked(getJob).mockResolvedValue({
      ...running,
      completedQuizzes: 1,
      quizzes: failed.quizzes,
    })
    show(failed)
    expect(screen.getByRole('alert')).toHaveTextContent(
      'Validating questions failed. One or more quizzes did not pass validation.',
    )
    expect(screen.getByText('Deep Dive')).toBeVisible()
    expect(
      screen.getByText('Question 2. Duplicate question text.'),
    ).toBeVisible()
    const retry = screen.getByRole('button', { name: 'Retry' })
    await waitFor(() => expect(retry).toBeEnabled())
    fireEvent.click(retry)
    expect(await screen.findByText(/Generating quiz 2 of 5/)).toBeVisible()
    expect(vi.mocked(enqueue).mock.calls[0][0]).toEqual({
      topicId: 'topic-1',
      retryId: 'job-1',
    })
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('retries the status request without enqueuing another job', async () => {
    vi.mocked(getJob)
      .mockRejectedValueOnce(new Error())
      .mockResolvedValue(completed)
    show(running)
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not load generation progress.',
    )
    fireEvent.click(screen.getByRole('button', { name: 'Retry request' }))
    expect(await screen.findByText('5 quizzes saved')).toBeVisible()
    expect(enqueue).not.toHaveBeenCalled()
  })

  it('recovers after a settings error', async () => {
    vi.mocked(getGenerationStatus).mockRejectedValueOnce(new Error())
    show()
    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not check model settings.',
    )
    fireEvent.click(screen.getByRole('button', { name: 'Retry request' }))
    expect(await screen.findByText('No quizzes generated yet.')).toBeVisible()
  })
})
