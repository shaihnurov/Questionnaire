import { Link } from '@heroui/react'
import { SourceImage } from '../../../shared/ui/SourceImage'
import type { QuizQuestion } from '../api/quizzes'

function splitAtEvidence(text: string, quote: string) {
  if (!quote.trim()) return null
  const exact = text.indexOf(quote)
  if (exact >= 0)
    return [text.slice(0, exact), quote, text.slice(exact + quote.length)]

  const pattern = quote
    .trim()
    .split(/\s+/)
    .map((word) => word.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'))
    .join('\\s+')
  const match = new RegExp(pattern).exec(text)
  if (!match) return null

  return [
    text.slice(0, match.index),
    match[0],
    text.slice(match.index + match[0].length),
  ]
}

export function QuestionSource({
  question,
  url,
}: {
  question: QuizQuestion
  url: string
}) {
  const { image, fragment, evidenceQuote } = question
  const evidence = splitAtEvidence(fragment.text, evidenceQuote)
  return (
    <aside className="grid min-w-0 content-start gap-3 rounded-lg bg-surface-secondary p-4">
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <h3 className="font-semibold">Supporting source</h3>
        <Link href={url}>Article revision</Link>
      </div>
      <p className="text-sm wrap-anywhere whitespace-pre-wrap">
        {evidence ? (
          <>
            {evidence[0]}
            <mark className="rounded-xs bg-accent-soft text-accent-soft-foreground">
              {evidence[1]}
            </mark>
            {evidence[2]}
          </>
        ) : (
          fragment.text
        )}
      </p>
      {!evidence && evidenceQuote && (
        <blockquote className="border-s-2 border-accent ps-3 text-sm wrap-anywhere">
          {evidenceQuote}
        </blockquote>
      )}
      {image && <SourceImage key={image.id} image={image} />}
    </aside>
  )
}
