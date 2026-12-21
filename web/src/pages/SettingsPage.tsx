import { ArrowLeft, CircleAlert, CircleCheck, Minus, Plus, RotateCcw, TriangleAlert } from 'lucide-react'
import { useId, useState, type FormEvent, type ReactNode } from 'react'
import { Link } from 'react-router'
import { Notification } from '@/components/Notification'
import { RiskLevelIcon } from '@/components/RiskBadge'
import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Textarea } from '@/components/ui/textarea'
import { isApiError, SCORING_SIGNALS, type RiskLevel, type ScoringSettings, type ScoringSignal } from '@/lib/api'
import { useDefaultSettings, useSaveSettings, useSettings } from '@/lib/queries'
import {
  fromForm,
  isDirty,
  MAX_PATTERNS_PER_LIST,
  MAX_WEIGHT_TOTAL,
  parsePatterns,
  toForm,
  weightTotal,
  type NumberField,
  type PatternField,
  type SettingsForm,
} from '@/lib/settingsForm'
import { SIGNAL_DESCRIPTIONS, SIGNAL_LABELS } from '@/lib/signals'
import { cn } from '@/lib/utils'

/** Route: /settings. The signed-in user's scoring weights, thresholds and file patterns. */
export function SettingsPage() {
  const settings = useSettings()
  const save = useSaveSettings()

  return (
    <div className="flex flex-col gap-6">
      <title>Scoring settings · PR Radar</title>
      <div className="flex flex-col gap-3">
        <Button asChild variant="ghost" size="sm" className="-ml-2 w-fit text-muted-foreground">
          <Link to="/repos">
            <ArrowLeft aria-hidden />
            Repositories
          </Link>
        </Button>
        <div>
          <h1 className="text-2xl font-semibold tracking-tight">Scoring settings</h1>
          <p className="text-sm text-muted-foreground">
            How PR Radar scores your pull requests. These apply to every repository you track, and scores use them as
            soon as you save.
          </p>
        </div>
      </div>

      {settings.isPending && <SettingsSkeleton />}

      {settings.isError && (
        <Alert variant="destructive">
          <CircleAlert aria-hidden />
          <AlertTitle>Couldn't load your settings</AlertTitle>
          <AlertDescription className="flex flex-col items-start gap-3">
            <span>{settings.error.message}</span>
            <Button variant="outline" size="sm" onClick={() => void settings.refetch()} disabled={settings.isFetching}>
              {settings.isFetching ? 'Retrying…' : 'Try again'}
            </Button>
          </AlertDescription>
        </Alert>
      )}

      {settings.isSuccess && (
        // The form edits a draft copy; remounting it when the saved settings change starts a fresh draft from them.
        <SettingsEditor
          key={JSON.stringify(settings.data)}
          saved={settings.data}
          saving={save.isPending}
          onSave={(next) => save.mutate(next)}
        />
      )}

      {save.isSuccess && (
        <Notification title="Settings saved" autoDismissMs={5000} onDismiss={save.reset}>
          Scores now use these settings.
        </Notification>
      )}
      {save.isError && (
        <Notification variant="error" title={save.error.message} onDismiss={save.reset}>
          {isApiError(save.error) && save.error.details.length > 0 && (
            <ul className="list-disc pl-4">
              {save.error.details.map((detail) => (
                <li key={detail}>{detail}</li>
              ))}
            </ul>
          )}
        </Notification>
      )}
    </div>
  )
}

function SettingsEditor({
  saved,
  saving,
  onSave,
}: {
  saved: ScoringSettings
  saving: boolean
  onSave: (settings: ScoringSettings) => void
}) {
  const defaults = useDefaultSettings()
  // A draft is the one case where API data is copied into local state: it is what the user is typing, not a cache.
  const [form, setForm] = useState<SettingsForm>(() => toForm(saved))
  const [submitted, setSubmitted] = useState(false)

  const result = fromForm(form)
  const errors = result.ok ? {} : result.errors
  // Show problems once the user tries to save, or straight away for a field they have already changed.
  const savedForm = toForm(saved)
  const showError = (field: keyof typeof errors, changed: boolean) => (submitted || changed ? errors[field] : undefined)
  const dirty = isDirty(form, saved)

  const submit = (event: FormEvent) => {
    event.preventDefault()
    setSubmitted(true)
    if (result.ok && dirty) onSave(result.settings)
  }

  const setWeight = (signal: ScoringSignal, value: string) =>
    setForm({ ...form, weights: { ...form.weights, [signal]: value } })
  const setNumber = (field: NumberField, value: string) => setForm({ ...form, numbers: { ...form.numbers, [field]: value } })
  const setPatterns = (field: PatternField, value: string) =>
    setForm({ ...form, patterns: { ...form.patterns, [field]: value } })

  // Weights may add up to at most MAX_WEIGHT_TOTAL, so a weight can only grow by what the others leave free.
  const total = weightTotal(form.weights)
  const pointsLeft = total === null ? null : MAX_WEIGHT_TOTAL - total
  const atLimit = pointsLeft !== null && pointsLeft <= 0

  return (
    <form onSubmit={submit} noValidate className="flex flex-col gap-6">
      <Card>
        <CardHeader>
          <CardTitle>Signal weights</CardTitle>
          <CardDescription>
            The most points each signal can add to a score. Set a weight to 0 to turn the signal off.
          </CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          {SCORING_SIGNALS.map((signal) => (
            <NumberRow
              key={signal}
              label={SIGNAL_LABELS[signal]}
              description={SIGNAL_DESCRIPTIONS[signal]}
              unit="points"
              max={weightMax(form.weights[signal], pointsLeft)}
              value={form.weights[signal]}
              error={showError(`weight.${signal}`, form.weights[signal] !== savedForm.weights[signal])}
              onChange={(value) => setWeight(signal, value)}
              stepper={{
                canIncrease: !atLimit && pointsLeft !== null && Number(form.weights[signal]) < 100,
                increaseTitle: atLimit ? `Maximum threshold is ${MAX_WEIGHT_TOTAL} points` : undefined,
                canDecrease: total !== null && Number(form.weights[signal]) > 0,
              }}
            />
          ))}
          <div className="border-t pt-3 text-sm" aria-live="polite">
            {total === null ? (
              <p className="text-muted-foreground">Fix the weights above to see the total.</p>
            ) : atLimit ? (
              <p className="flex items-center gap-1.5 font-medium text-destructive">
                <CircleAlert className="size-4 shrink-0" aria-hidden />
                {total > MAX_WEIGHT_TOTAL
                  ? `Maximum threshold is ${MAX_WEIGHT_TOTAL} points. Weights add up to ${total}; remove ${total - MAX_WEIGHT_TOTAL} to save.`
                  : `Maximum threshold is ${MAX_WEIGHT_TOTAL} points. Lower a weight to raise another.`}
              </p>
            ) : (
              <p className="text-muted-foreground">
                Weights add up to {total} of {MAX_WEIGHT_TOTAL} points, so no pull request can score more than {total}.
              </p>
            )}
          </div>
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Risk levels</CardTitle>
          <CardDescription>The scores at which a pull request becomes medium or high risk.</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <NumberRow
            label="Medium risk from"
            unit="points"
            max={100}
            value={form.numbers.mediumRiskThreshold}
            error={showError('mediumRiskThreshold', form.numbers.mediumRiskThreshold !== savedForm.numbers.mediumRiskThreshold)}
            onChange={(value) => setNumber('mediumRiskThreshold', value)}
          />
          <NumberRow
            label="High risk from"
            unit="points"
            max={100}
            value={form.numbers.highRiskThreshold}
            error={showError('highRiskThreshold', form.numbers.highRiskThreshold !== savedForm.numbers.highRiskThreshold)}
            onChange={(value) => setNumber('highRiskThreshold', value)}
          />
          {result.ok && (
            <RiskBands medium={result.settings.mediumRiskThreshold} high={result.settings.highRiskThreshold} />
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>Limits</CardTitle>
          <CardDescription>When a pull request counts as stale or large.</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <NumberRow
            label="Stale after"
            description="Idle days, or days waiting for a first review. Full staleness points at twice this."
            unit="days"
            value={form.numbers.staleAfterDays}
            error={showError('staleAfterDays', form.numbers.staleAfterDays !== savedForm.numbers.staleAfterDays)}
            onChange={(value) => setNumber('staleAfterDays', value)}
          />
          <NumberRow
            label="Large change"
            description="Lines added plus deleted that give full size points."
            unit="lines"
            value={form.numbers.largeChangeLines}
            error={showError('largeChangeLines', form.numbers.largeChangeLines !== savedForm.numbers.largeChangeLines)}
            onChange={(value) => setNumber('largeChangeLines', value)}
          />
          <NumberRow
            label="Many files"
            description="Changed files that give full size points."
            unit="files"
            value={form.numbers.largeChangeFiles}
            error={showError('largeChangeFiles', form.numbers.largeChangeFiles !== savedForm.numbers.largeChangeFiles)}
            onChange={(value) => setNumber('largeChangeFiles', value)}
          />
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>File patterns</CardTitle>
          <CardDescription>
            One pattern per line, matched without regard to case. <Code>*</Code> matches within a folder name,{' '}
            <Code>**</Code> any number of folders. A pattern without <Code>/</Code>, like <Code>*.sql</Code>, matches
            the file name in any folder; one ending in <Code>/</Code>, like <Code>Migrations/</Code>, matches everything
            in that folder. Anything else matches from the repository root.
          </CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-5">
          <PatternList
            label="Risky files"
            description="Changes to these need extra care."
            value={form.patterns.riskyFilePatterns}
            error={showError('riskyFilePatterns', form.patterns.riskyFilePatterns !== savedForm.patterns.riskyFilePatterns)}
            onChange={(value) => setPatterns('riskyFilePatterns', value)}
          />
          <PatternList
            label="Test files"
            description="Changing any of these counts as changing tests."
            value={form.patterns.testFilePatterns}
            error={showError('testFilePatterns', form.patterns.testFilePatterns !== savedForm.patterns.testFilePatterns)}
            onChange={(value) => setPatterns('testFilePatterns', value)}
          />
          <PatternList
            label="Source files"
            description="Changes to these, without a test change, trigger the test coverage hint. Test files are excluded."
            value={form.patterns.sourceFilePatterns}
            error={showError('sourceFilePatterns', form.patterns.sourceFilePatterns !== savedForm.patterns.sourceFilePatterns)}
            onChange={(value) => setPatterns('sourceFilePatterns', value)}
          />
        </CardContent>
      </Card>

      <div className="sticky bottom-0 -mx-4 flex flex-col gap-3 border-t bg-background/95 px-4 py-3 backdrop-blur sm:-mx-6 sm:px-6">
        <div aria-live="polite" className="empty:hidden">
          {submitted && !result.ok && (
            <p className="flex items-center gap-1.5 text-sm text-destructive">
              <CircleAlert className="size-4" aria-hidden />
              Some settings need fixing before you can save. They are marked above.
            </p>
          )}
        </div>

        <div className="flex flex-wrap items-center justify-end gap-2">
          <ChangeStatus dirty={dirty} />
          <Button
            type="button"
            variant="ghost"
            // Fills the form with the defaults; nothing changes until the user saves.
            onClick={() => {
              if (!defaults.isSuccess) return
              setForm(toForm(defaults.data))
              setSubmitted(false)
            }}
            disabled={!defaults.isSuccess || !isDirty(form, defaults.data) || saving}
            title={
              defaults.isError
                ? "Couldn't load the defaults."
                : defaults.isSuccess && !isDirty(form, defaults.data)
                  ? 'These are already the defaults.'
                  : 'Fill in the default settings. Save to apply them.'
            }
          >
            <RotateCcw aria-hidden />
            Reset to defaults
          </Button>
          <Button
            type="button"
            variant="ghost"
            onClick={() => {
              setForm(toForm(saved))
              setSubmitted(false)
            }}
            disabled={!dirty || saving}
          >
            Discard changes
          </Button>
          <Button type="submit" disabled={!dirty || saving}>
            {saving ? 'Saving…' : 'Save settings'}
          </Button>
        </div>
      </div>
    </form>
  )
}

/** Whether the form differs from the saved settings. The icon and text say which, so colour is not the only cue. */
function ChangeStatus({ dirty }: { dirty: boolean }) {
  const Icon = dirty ? TriangleAlert : CircleCheck

  return (
    <span
      role="status"
      className={cn(
        'mr-auto flex items-center gap-1.5 rounded-full border px-3 py-1 text-sm font-medium',
        dirty
          ? 'border-amber-600/40 bg-amber-50 text-amber-800 dark:border-amber-400/40 dark:bg-amber-950 dark:text-amber-200'
          : 'border-green-600/40 bg-green-50 text-green-800 dark:border-green-400/40 dark:bg-green-950 dark:text-green-200',
      )}
    >
      <Icon className="size-4 shrink-0" aria-hidden />
      {dirty ? 'Unsaved changes' : 'No changes'}
    </span>
  )
}

/**
 * The input's max, so its arrows and spinner stop where the total would pass the limit. Typing more is still possible,
 * and then the form reports it. Without a valid total, only the per-weight limit applies.
 */
function weightMax(value: string, pointsLeft: number | null): number {
  const current = Number(value)
  if (pointsLeft === null || !Number.isInteger(current)) return 100
  return Math.min(100, current + Math.max(0, pointsLeft))
}

function Code({ children }: { children: ReactNode }) {
  return <code className="rounded bg-muted px-1 py-0.5 font-mono text-xs text-foreground">{children}</code>
}

function NumberRow({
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

function PatternList({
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

/** What the thresholds mean, for example "Low 0–29 · Medium 30–59 · High 60–100". */
function RiskBands({ medium, high }: { medium: number; high: number }) {
  const bands: { level: RiskLevel; from: number; to: number }[] = [
    { level: 'Low', from: 0, to: medium - 1 },
    { level: 'Medium', from: medium, to: high - 1 },
    { level: 'High', from: high, to: 100 },
  ]

  return (
    <ul className="flex flex-wrap gap-x-4 gap-y-1 border-t pt-3 text-sm" aria-label="Score ranges">
      {bands.map(({ level, from, to }) => (
        <li key={level} className="flex items-center gap-1.5">
          <RiskLevelIcon level={level} className="size-4" />
          <span className="font-medium">{level}</span>
          <span className="text-muted-foreground tabular-nums">
            {from > to ? 'never' : from === to ? from : `${from}–${to}`}
          </span>
        </li>
      ))}
    </ul>
  )
}

function SettingsSkeleton() {
  return (
    <div className="flex flex-col gap-6" aria-busy="true" aria-label="Loading settings">
      {[6, 2, 3].map((rows, card) => (
        <Card key={card}>
          <CardHeader>
            <Skeleton className="h-5 w-40" />
            <Skeleton className="h-3 w-2/3" />
          </CardHeader>
          <CardContent className="flex flex-col gap-4">
            {Array.from({ length: rows }, (_, row) => (
              <div key={row} className="flex items-center justify-between gap-6">
                <Skeleton className="h-4 w-1/3" />
                <Skeleton className="h-8 w-24" />
              </div>
            ))}
          </CardContent>
        </Card>
      ))}
    </div>
  )
}
