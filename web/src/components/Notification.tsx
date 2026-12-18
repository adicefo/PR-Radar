import { CircleAlert, CircleCheck, X } from 'lucide-react'
import { useEffect, type ReactNode } from 'react'
import { Alert, AlertAction, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { cn } from '@/lib/utils'

// Green for success, red for failure. The icon and title also say which one it is, so colour is never the only cue.
const VARIANT_STYLES = {
  success: {
    alert:
      'border-green-600/40 bg-green-50 text-green-900 *:data-[slot=alert-description]:text-green-800 dark:border-green-400/40 dark:bg-green-950 dark:text-green-100 dark:*:data-[slot=alert-description]:text-green-200',
    dismiss: 'hover:bg-green-600/15 dark:hover:bg-green-400/20',
  },
  error: {
    alert:
      'border-red-600/40 bg-red-50 text-red-900 *:data-[slot=alert-description]:text-red-800 dark:border-red-400/40 dark:bg-red-950 dark:text-red-100 dark:*:data-[slot=alert-description]:text-red-200',
    dismiss: 'hover:bg-red-600/15 dark:hover:bg-red-400/20',
  },
} as const

/**
 * A message pinned to the top right of the screen, below the header, such as "Settings saved". It stays until the
 * user closes it, or until `autoDismissMs` passes. The caller owns whether it shows; `onDismiss` asks to hide it.
 */
export function Notification({
  variant = 'success',
  title,
  children,
  autoDismissMs,
  onDismiss,
}: {
  variant?: 'success' | 'error'
  title: string
  children?: ReactNode
  autoDismissMs?: number
  onDismiss: () => void
}) {
  const styles = VARIANT_STYLES[variant]

  useEffect(() => {
    if (autoDismissMs === undefined) return
    const timer = setTimeout(onDismiss, autoDismissMs)
    return () => clearTimeout(timer)
  }, [autoDismissMs, onDismiss])

  return (
    <div className="fixed top-16 right-4 z-50 w-[calc(100%-2rem)] max-w-sm">
      <Alert className={cn('shadow-lg animate-in fade-in slide-in-from-top-2', styles.alert)}>
        {variant === 'error' ? <CircleAlert aria-hidden /> : <CircleCheck aria-hidden />}
        <AlertTitle>{title}</AlertTitle>
        {children && <AlertDescription>{children}</AlertDescription>}
        <AlertAction>
          <Button variant="ghost" size="icon-xs" className={styles.dismiss} onClick={onDismiss}>
            <X aria-hidden />
            <span className="sr-only">Dismiss</span>
          </Button>
        </AlertAction>
      </Alert>
    </div>
  )
}
