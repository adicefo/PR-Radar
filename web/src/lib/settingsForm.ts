import { SCORING_SIGNALS, type ScoringSettings, type ScoringSignal } from '@/lib/api'

// The settings form edits text, so a half-typed number is never coerced. These rules mirror the API's
// (ScoringOptions.Validate and ScoringSettingsService) to report problems before saving; the API still checks.

export const MAX_PATTERNS_PER_LIST = 100
export const MAX_PATTERN_LENGTH = 200
/** Most points all weights may add up to, the same as the highest possible score. */
export const MAX_WEIGHT_TOTAL = 100
const MAX_INT = 2_147_483_647

export const PATTERN_FIELDS = ['riskyFilePatterns', 'testFilePatterns', 'sourceFilePatterns'] as const
export type PatternField = (typeof PATTERN_FIELDS)[number]

export const NUMBER_FIELDS = [
  'staleAfterDays',
  'largeChangeLines',
  'largeChangeFiles',
  'mediumRiskThreshold',
  'highRiskThreshold',
] as const
export type NumberField = (typeof NUMBER_FIELDS)[number]

export interface SettingsForm {
  weights: Record<ScoringSignal, string>
  numbers: Record<NumberField, string>
  /** One pattern per line. */
  patterns: Record<PatternField, string>
}

/** Field name to message. Weights are keyed by signal, for example "weight.Size". */
export type SettingsErrors = Partial<
  Record<`weight.${ScoringSignal}` | 'weightTotal' | NumberField | PatternField, string>
>

export function toForm(settings: ScoringSettings): SettingsForm {
  return {
    weights: mapRecord(SCORING_SIGNALS, (signal) => String(settings.weights[signal])),
    numbers: mapRecord(NUMBER_FIELDS, (field) => String(settings[field])),
    patterns: mapRecord(PATTERN_FIELDS, (field) => settings[field].join('\n')),
  }
}

/** Non-blank lines, trimmed. Blank lines are dropped rather than reported, since they are easy to leave by accident. */
export function parsePatterns(text: string): string[] {
  return text
    .split('\n')
    .map((line) => line.trim())
    .filter((line) => line !== '')
}

/** The sum of the weights, or null while any weight is not a whole number from 0 to 100. */
export function weightTotal(weights: Record<ScoringSignal, string>): number | null {
  let total = 0
  for (const signal of SCORING_SIGNALS) {
    const value = parseWholeNumber(weights[signal])
    if (value === null || value > 100) return null
    total += value
  }
  return total
}

function parseWholeNumber(text: string): number | null {
  const trimmed = text.trim()
  if (!/^\d+$/.test(trimmed)) return null
  const value = Number(trimmed)
  return value <= MAX_INT ? value : null
}

/** The settings the form describes, or every problem with it. */
export function fromForm(
  form: SettingsForm,
): { ok: true; settings: ScoringSettings } | { ok: false; errors: SettingsErrors } {
  const errors: SettingsErrors = {}

  const weights = {} as Record<ScoringSignal, number>
  for (const signal of SCORING_SIGNALS) {
    const value = parseWholeNumber(form.weights[signal])
    if (value === null || value > 100) errors[`weight.${signal}`] = 'Enter a whole number from 0 to 100.'
    else weights[signal] = value
  }

  const total = weightTotal(form.weights)
  if (total !== null && total > MAX_WEIGHT_TOTAL) {
    errors.weightTotal = `Weights add up to ${total} points. Remove ${total - MAX_WEIGHT_TOTAL} to save.`
  }

  const numbers = {} as Record<NumberField, number>
  for (const field of NUMBER_FIELDS) {
    const value = parseWholeNumber(form.numbers[field])
    const isThreshold = field === 'mediumRiskThreshold' || field === 'highRiskThreshold'
    if (value === null) errors[field] = 'Enter a whole number.'
    else if (isThreshold && value > 100) errors[field] = 'Enter a number from 0 to 100.'
    else if (!isThreshold && value < 1) errors[field] = 'Must be at least 1.'
    else numbers[field] = value
  }

  if (
    errors.mediumRiskThreshold === undefined &&
    errors.highRiskThreshold === undefined &&
    numbers.mediumRiskThreshold > numbers.highRiskThreshold
  ) {
    errors.mediumRiskThreshold = 'Must not be higher than the high risk threshold.'
  }

  const patterns = {} as Record<PatternField, string[]>
  for (const field of PATTERN_FIELDS) {
    const list = parsePatterns(form.patterns[field])
    if (list.length > MAX_PATTERNS_PER_LIST) {
      errors[field] = `At most ${MAX_PATTERNS_PER_LIST} patterns (this has ${list.length}).`
    } else if (list.some((pattern) => pattern.length > MAX_PATTERN_LENGTH)) {
      errors[field] = `Each pattern must be at most ${MAX_PATTERN_LENGTH} characters.`
    } else {
      patterns[field] = list
    }
  }

  if (Object.keys(errors).length > 0) return { ok: false, errors }
  return { ok: true, settings: { weights, ...numbers, ...patterns } }
}

/** Whether the form would save something different from what is saved. Ignores whitespace-only edits to patterns. */
export function isDirty(form: SettingsForm, saved: ScoringSettings): boolean {
  const savedForm = toForm(saved)
  return (
    SCORING_SIGNALS.some((signal) => form.weights[signal].trim() !== savedForm.weights[signal]) ||
    NUMBER_FIELDS.some((field) => form.numbers[field].trim() !== savedForm.numbers[field]) ||
    PATTERN_FIELDS.some((field) => parsePatterns(form.patterns[field]).join('\n') !== savedForm.patterns[field])
  )
}

function mapRecord<K extends string, V>(keys: readonly K[], value: (key: K) => V): Record<K, V> {
  return Object.fromEntries(keys.map((key) => [key, value(key)])) as Record<K, V>
}
