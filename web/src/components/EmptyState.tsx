import type { ReactNode } from 'react'
import { Card, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

/** A card for "nothing to show here": no data yet, no search matches, not tracked. */
export function EmptyState({
  icon,
  title,
  description,
  action,
}: {
  icon: ReactNode
  title: string
  description: ReactNode
  action?: ReactNode
}) {
  return (
    <Card>
      <CardHeader className="justify-items-center py-8 text-center">
        {icon}
        <CardTitle>{title}</CardTitle>
        <CardDescription>{description}</CardDescription>
        {action && <div className="mt-2">{action}</div>}
      </CardHeader>
    </Card>
  )
}
