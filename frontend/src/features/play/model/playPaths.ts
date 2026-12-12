export function playAttemptPath(quizId: string, attemptId: string) {
  return `/play/${quizId}?attemptId=${encodeURIComponent(attemptId)}`
}

export function playResultPath(attemptId: string) {
  return `/play/attempts/${attemptId}`
}
