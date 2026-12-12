const titles: Record<string, string> = {
  QuickFacts: 'Quick Facts',
  TrueOrFalse: 'True or False',
  PictureGuess: 'Picture Guess',
  DeepDive: 'Deep Dive',
  MixedChallenge: 'Mixed Challenge',
}

export function quizKindTitle(kind: string) {
  return titles[kind] ?? kind
}
