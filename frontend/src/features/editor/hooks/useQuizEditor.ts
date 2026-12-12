import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { getQuiz, writeQuiz, type Quiz, type QuizWrite } from '../api/quizzes'

export function useQuizEditor(id: string) {
  const cache = useQueryClient()
  const queryKey = ['quiz', id] as const
  const query = useQuery({
    queryKey,
    queryFn: ({ signal }) => getQuiz(id, signal),
    retry: false,
  })
  const write = useMutation({
    mutationFn: (command: QuizWrite) => writeQuiz(id, command),
    onMutate: () => cache.cancelQueries({ queryKey, exact: true }),
    onSuccess: async (result, command) => {
      const current = cache.getQueryData<Quiz | null>(queryKey)
      if (current) {
        if (current.version === command.body.version) {
          const questions =
            command.action === 'ready'
              ? current.questions
              : current.questions.map((question) => {
                  if (question.id !== command.questionId) return question
                  return command.action === 'update'
                    ? {
                        ...question,
                        text: command.body.text,
                        options: command.body.options,
                      }
                    : { ...question, isEnabled: command.action === 'enable' }
                })
          cache.setQueryData<Quiz>(queryKey, {
            ...current,
            ...result,
            questions,
          })
        }
        void cache.invalidateQueries({ queryKey: ['topics', current.topic.id] })
      }
      await cache.invalidateQueries({ queryKey, exact: true })
    },
  })
  return { query, write }
}
