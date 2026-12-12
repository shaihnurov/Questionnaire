import {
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
  enqueue,
  getGenerationStatus,
  getJob,
  type Job,
} from '../../generation/api/generation'
import {
  getTopic,
  listTopics,
  refreshTopics,
  type TopicDetails,
  type TopicSummary,
} from '../api/topics'

vi.mock('../../generation/api/generation', () => ({
  getGenerationStatus: vi.fn(),
  enqueue: vi.fn(),
  getJob: vi.fn(),
}))

vi.mock('../api/topics', () => ({
  getTopic: vi.fn(),
  listTopics: vi.fn(),
  refreshTopics: vi.fn(),
}))

const topic: TopicSummary = {
  id: '32bc3fee-7f6a-4a56-989f-f340c0698ea4',
  title: 'Земля',
  source: 'Wikipedia',
  sourceUrl: 'https://en.wikipedia.org/wiki/Earth',
  isDemo: false,
  rank: 4,
  views: 100,
  summary: 'Описание темы',
  viewHistory: [
    { day: '2026-12-08', rank: null, views: 75 },
    { day: '2026-12-09', rank: 4, views: 100 },
  ],
}

const demo: TopicSummary = {
  ...topic,
  id: 'aa5b32e2-b586-4e51-94a2-16decae831c4',
  title: 'Демонстрационная викторина',
  source: 'Demo',
  sourceUrl: null,
  isDemo: true,
  rank: null,
  views: null,
  viewHistory: [],
}

const details: TopicDetails = {
  topic,
  isEligible: false,
  ineligibilityReason: 'Not enough freely licensed images: 1 of 4.',
  latestGenerationJob: null,
  quizzes: [
    {
      id: 'quiz-picture',
      kind: 'PictureGuess',
      status: 'Editing',
      generationQueuedAt: null,
    },
    {
      id: 'quiz-facts',
      kind: 'QuickFacts',
      status: 'ReadyForPublication',
      generationQueuedAt: null,
    },
  ],
  snapshot: {
    id: '2bb3ce20-4f07-4348-b6e8-bd211ff6eb25',
    url: 'https://en.wikipedia.org/wiki/Special:PermanentLink/123',
    retrievedAt: '2026-12-09T12:00:00Z',
    fragments: [
      {
        id: '86640995-60f6-44dc-bc3e-51869d4ec50e',
        number: 1,
        text: 'Полный текст статьи',
      },
    ],
    images: [
      {
        id: '79c486e0-c64c-45c6-8240-1436ce862d2d',
        url: 'https://upload.wikimedia.org/picture.jpg',
        author: 'NASA',
        description: 'Восточное полушарие Земли',
        license: 'Public domain',
        filePage: 'https://commons.wikimedia.org/wiki/File:Picture.jpg',
      },
    ],
  },
}

function renderRoute(id?: string) {
  const url = id ? `/editor/topics/${id}` : '/editor/topics'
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
  vi.mocked(getGenerationStatus).mockResolvedValue({
    isConfigured: true,
    reason: null,
  })
})

describe('Рейтинг тем', () => {
  it('показывает скелетон и пустое состояние', async () => {
    vi.mocked(listTopics).mockResolvedValue([])
    renderRoute()
    expect(screen.getByRole('status', { name: 'Loading topics' })).toBeVisible()
    expect(
      await screen.findByText('No ranked topics yet. Select Refresh.'),
    ).toBeVisible()
  })

  it('повторяет загрузку списка после ошибки', async () => {
    vi.mocked(listTopics)
      .mockRejectedValueOnce(new Error())
      .mockResolvedValue([topic])
    renderRoute()
    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Could not load topics.')
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByRole('link', { name: topic.title })).toBeVisible()
    expect(screen.getByText('#4 · 100 daily views')).toBeVisible()
    expect(screen.getByText(/25 more views/)).toBeVisible()
  })

  it('повторяет обновление и оставляет Demo доступным при сбое', async () => {
    vi.mocked(listTopics).mockResolvedValue([demo])
    vi.mocked(refreshTopics)
      .mockRejectedValueOnce(new Error())
      .mockResolvedValue([topic, demo])
    renderRoute()

    expect(await screen.findByRole('link', { name: demo.title })).toBeVisible()
    fireEvent.click(screen.getByRole('button', { name: 'Refresh' }))
    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Could not refresh Wikipedia topics.')
    expect(screen.getByRole('link', { name: demo.title })).toBeVisible()

    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    expect(
      await screen.findByRole('link', { name: topic.title }),
    ).toHaveAttribute('href', `/editor/topics/${topic.id}`)
    expect(await screen.findByText('Ranking updated.')).toBeVisible()
    expect(refreshTopics).toHaveBeenCalledTimes(2)
    expect(listTopics).toHaveBeenCalledTimes(1)
  })
})

describe('Материалы темы', () => {
  it.each([
    { isConfigured: true, reason: null },
    { isConfigured: false, reason: 'Configure Llm__Model.' },
  ])(
    'показывает список демо-квизов при isConfigured=$isConfigured',
    async (status) => {
      vi.mocked(getTopic).mockResolvedValue({
        ...details,
        topic: demo,
        isEligible: true,
        ineligibilityReason: null,
      })
      vi.mocked(getGenerationStatus).mockResolvedValue(status)
      renderRoute(demo.id)

      const generation = within(
        await screen.findByRole('region', { name: 'Quiz generation' }),
      )
      const button = generation.getByRole('button', {
        name: 'Generate 5 quizzes',
      })
      if (status.reason) {
        expect(await generation.findByText(status.reason)).toBeVisible()
        expect(button).toBeDisabled()
      } else {
        await waitFor(() => expect(button).toBeEnabled())
      }
      expect(
        generation.getByText('Demo quizzes loaded from the bundled seed'),
      ).toBeVisible()
      expect(
        generation.queryByText('No quizzes generated yet.'),
      ).not.toBeInTheDocument()
      expect(
        screen.getByRole('link', { name: 'Picture Guess' }),
      ).toHaveAttribute('href', '/editor/quizzes/quiz-picture')
    },
  )

  it('обновляет ссылки после частичной записи и после Retry', async () => {
    const quizzes = [
      'QuickFacts',
      'TrueOrFalse',
      'PictureGuess',
      'DeepDive',
      'MixedChallenge',
    ].map((kind, index) => ({
      id: 'generated-' + index,
      kind,
      status: 'Draft',
      generationQueuedAt: '2026-12-12T10:00:00Z',
    }))
    const job: Job = {
      id: 'job-generation',
      topicId: topic.id,
      state: 'Completed',
      stage: 'Saving',
      completedQuizzes: 5,
      totalQuizzes: 5,
      error: null,
      quizzes: quizzes.map(({ id, kind }) => ({ id, kind })),
      failedQuizzes: [],
    }
    const saved = quizzes.filter(({ kind }) => kind !== 'DeepDive')
    const failed: Job = {
      ...job,
      state: 'Failed',
      stage: 'Validating',
      error: 'One or more quizzes did not pass validation.',
      quizzes: saved.map(({ id, kind }) => ({ id, kind })),
      failedQuizzes: [
        {
          kind: 'DeepDive',
          reasons: [
            { slot: 2, code: 'duplicate_text', message: 'Duplicate question.' },
          ],
        },
      ],
    }
    const eligible = { ...details, isEligible: true, ineligibilityReason: null }
    vi.mocked(getTopic)
      .mockResolvedValueOnce({ ...eligible, quizzes: [] })
      .mockResolvedValueOnce({
        ...eligible,
        latestGenerationJob: failed,
        quizzes: saved,
      })
      .mockResolvedValue({ ...eligible, latestGenerationJob: job, quizzes })
    vi.mocked(enqueue).mockResolvedValue(job.id)
    vi.mocked(getJob).mockResolvedValueOnce(failed).mockResolvedValue(job)
    renderRoute(topic.id)

    await screen.findByText('No quizzes for this topic yet.')
    await screen.findByText('No quizzes generated yet.')
    fireEvent.click(screen.getByRole('button', { name: 'Generate 5 quizzes' }))
    expect(
      await screen.findByRole('link', { name: 'Mixed Challenge' }),
    ).toHaveAttribute('href', '/editor/quizzes/generated-4')
    expect(screen.getByText('Question 2. Duplicate question.')).toBeVisible()
    expect(screen.queryByRole('link', { name: 'Deep Dive' })).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: /^Retry$/ }))
    await waitFor(() =>
      expect(vi.mocked(enqueue).mock.lastCall?.[0]).toEqual({
        topicId: topic.id,
        retryId: job.id,
      }),
    )
    expect(
      await screen.findByRole('link', { name: 'Deep Dive' }),
    ).toHaveAttribute('href', '/editor/quizzes/generated-3')
    expect(getTopic).toHaveBeenCalledTimes(3)
  })

  it('показывает загрузку и отсутствие материалов', async () => {
    vi.mocked(getTopic).mockResolvedValue({
      topic: demo,
      snapshot: null,
      isEligible: false,
      ineligibilityReason: 'No topic snapshot available.',
      latestGenerationJob: null,
      quizzes: [],
    })
    renderRoute(demo.id)
    expect(
      screen.getByRole('status', { name: 'Loading materials' }),
    ).toBeVisible()
    expect(
      await screen.findByText('No materials available for this topic yet.'),
    ).toBeVisible()
    expect(screen.getByText('No quizzes for this topic yet.')).toBeVisible()
  })

  it('повторяет загрузку и показывает атрибуцию', async () => {
    vi.mocked(getTopic)
      .mockRejectedValueOnce(new Error())
      .mockResolvedValue(details)
    renderRoute(topic.id)

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Could not load topic materials.',
    )
    fireEvent.click(screen.getByRole('button', { name: 'Retry' }))
    expect(await screen.findByText('Полный текст статьи')).toHaveAttribute(
      'value',
      '1',
    )
    expect(screen.getByRole('link', { name: 'Open source' })).toHaveAttribute(
      'href',
      details.snapshot?.url,
    )
    expect(screen.getByAltText('Восточное полушарие Земли')).toBeVisible()
    expect(screen.getByText('NASA · Public domain')).toBeVisible()
    expect(screen.getByRole('link', { name: 'File page' })).toBeVisible()
    expect(
      screen.getByRole('button', { name: 'Generate 5 quizzes' }),
    ).toBeDisabled()
    expect(screen.getByText(details.ineligibilityReason!)).toBeVisible()
    expect(screen.getByRole('link', { name: 'Picture Guess' })).toHaveAttribute(
      'href',
      '/editor/quizzes/quiz-picture',
    )
    expect(screen.getByText('Editing')).toBeVisible()
    expect(screen.getByText('Ready')).toBeVisible()
  })

  it('повторяет загрузку сломанного изображения', async () => {
    vi.mocked(getTopic).mockResolvedValue(details)
    renderRoute(topic.id)

    fireEvent.error(await screen.findByRole('img'))
    expect(screen.getByText('Image failed to load.')).toBeVisible()
    fireEvent.click(screen.getByRole('button', { name: 'Retry image' }))
    expect(screen.getByRole('img')).toHaveAttribute(
      'src',
      'https://upload.wikimedia.org/picture.jpg?retry=1',
    )
  })
})
