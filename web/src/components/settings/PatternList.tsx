import { useId } from 'react'
import { Label } from '@/components/ui/label'
import { Textarea } from '@/components/ui/textarea'
import { MAX_PATTERNS_PER_LIST, parsePatterns } from '@/lib/settingsForm'

/** A list of file patterns, one per line, with a count against the limit. */
export function PatternList({
  label,
  description,
  value,
  error,
  onChange,
}: {
  label: string
  description: string
  value: string
  error: string | undefined
  onChange: (value: string) => void
}) {
  const id = useId()
  const descriptionId = `${id}-description`
  const errorId = `${id}-error`
  const count = parsePatterns(value).length

  return (
    <div className="flex flex-col gap-1.5">
      <div className="flex items-baseline justify-between gap-2">
        <Label htmlFor={id}>{label}</Label>
        <span className="text-xs text-muted-foreground tabular-nums">
          {count} / {MAX_PATTERNS_PER_LIST}
        </span>
      </div>
      <p id={descriptionId} className="text-xs text-muted-foreground">
        {description}
      </p>
      <Textarea
        id={id}
        rows={6}
        spellCheck={false}
        className="font-mono text-xs"
        value={value}
        aria-invalid={error !== undefined}
        aria-describedby={error ? `${descriptionId} ${errorId}` : descriptionId}
        onChange={(event) => onChange(event.target.value)}
      />
      {error && (
        <p id={errorId} className="text-xs text-destructive">
          {error}
        </p>
      )}
    </div>
  )
}
