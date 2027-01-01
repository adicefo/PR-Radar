import { Minus, Plus } from 'lucide-react'
import { useId } from 'react'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'

/** A labelled number setting, with its description and error wired up for screen readers. */
export function NumberRow({
  label,
  description,
  unit,
  max,
  value,
  error,
  onChange,
  stepper,
}: {
  label: string
  description?: string
  unit: string
  max?: number
  value: string
  error: string | undefined
  onChange: (value: string) => void
  /** Adds − and + buttons that change the value by one. */
  stepper?: { canIncrease: boolean; canDecrease: boolean; increaseTitle?: string }
}) {
  const id = useId()
  const descriptionId = `${id}-description`
  const errorId = `${id}-error`

  return (
    <div className="flex flex-col gap-1.5 sm:flex-row sm:items-start sm:justify-between sm:gap-6">
      <div className="flex flex-col gap-1">
        <Label htmlFor={id}>{label}</Label>
        {description && (
          <p id={descriptionId} className="text-xs text-muted-foreground">
            {description}
          </p>
        )}
      </div>
      <div className="flex shrink-0 flex-col gap-1 sm:items-end">
        <div className="flex items-center gap-2">
          {stepper && (
            <Button
              type="button"
              variant="outline"
              size="icon-sm"
              disabled={!stepper.canDecrease}
              onClick={() => onChange(String(Number(value) - 1))}
            >
              <Minus aria-hidden />
              <span className="sr-only">Decrease {label}</span>
            </Button>
          )}
          <Input
            id={id}
            type="number"
            inputMode="numeric"
            min={0}
            max={max}
            step={1}
            className="w-24 text-right tabular-nums"
            value={value}
            aria-invalid={error !== undefined}
            aria-describedby={[description && descriptionId, error && errorId].filter(Boolean).join(' ') || undefined}
            onChange={(event) => onChange(event.target.value)}
          />
          {stepper && (
            // A disabled button gets no hover, so the wrapper carries the reason.
            <span title={stepper.canIncrease ? undefined : stepper.increaseTitle}>
              <Button
                type="button"
                variant="outline"
                size="icon-sm"
                disabled={!stepper.canIncrease}
                onClick={() => onChange(String(Number(value) + 1))}
              >
                <Plus aria-hidden />
                <span className="sr-only">Increase {label}</span>
              </Button>
            </span>
          )}
          <span className="w-12 text-xs text-muted-foreground">{unit}</span>
        </div>
        {error && (
          <p id={errorId} className="text-xs text-destructive">
            {error}
          </p>
        )}
      </div>
    </div>
  )
}
