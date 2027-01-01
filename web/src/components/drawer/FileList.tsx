import { FileWarning } from 'lucide-react'
import { useState } from 'react'
import { DrawerSection } from '@/components/drawer/DrawerSection'
import { Button } from '@/components/ui/button'
import type { PullRequestFile } from '@/lib/api'
import { plural } from '@/lib/format'

const FILES_SHOWN = 25

function sortFiles(files: PullRequestFile[]): PullRequestFile[] {
  return [...files].sort((a, b) => Number(b.isRisky) - Number(a.isRisky) || a.path.localeCompare(b.path))
}

export function FileList({
  files,
  changedFiles,
  additions,
  deletions,
  detailsSynced,
}: {
  files: PullRequestFile[]
  changedFiles: number
  additions: number
  deletions: number
  detailsSynced: boolean
}) {
  // Whether the long list is expanded is view state only.
  const [showAll, setShowAll] = useState(false)
  const risky = files.filter((file) => file.isRisky).length
  const sorted = sortFiles(files)
  const visible = showAll ? sorted : sorted.slice(0, FILES_SHOWN)

  return (
    <DrawerSection
      title={`Files (${changedFiles.toLocaleString()})`}
      aside={
        <span className="tabular-nums">
          <span className="text-green-700 dark:text-green-400">+{additions.toLocaleString()}</span>{' '}
          <span className="text-red-700 dark:text-red-400">−{deletions.toLocaleString()}</span>
          <span className="sr-only">
            {' '}
            ({plural(additions, 'line')} added, {plural(deletions, 'line')} removed)
          </span>
        </span>
      }
    >
      {risky > 0 && (
        <p className="flex items-center gap-1.5 text-xs">
          <FileWarning className="size-3.5 text-amber-600 dark:text-amber-400" aria-hidden />
          {plural(risky, 'file')} matched a risky-file pattern, listed first.
        </p>
      )}

      {files.length === 0 ? (
        <p className="text-xs text-muted-foreground">
          {!detailsSynced || changedFiles > 0
            ? "The file list hasn't been fetched yet. It arrives with the next sync."
            : 'No files changed.'}
        </p>
      ) : (
        <ul className="flex flex-col divide-y rounded-md border text-xs">
          {visible.map((file) => (
            <li key={file.path} className="flex items-start gap-2 px-2.5 py-1.5">
              {file.isRisky ? (
                <FileWarning className="mt-px size-3.5 shrink-0 text-amber-600 dark:text-amber-400" aria-hidden />
              ) : (
                <span className="size-3.5 shrink-0" aria-hidden />
              )}
              <span
                className="min-w-0 flex-1 font-mono break-all"
                title={file.previousPath ? `${file.previousPath} → ${file.path}` : file.path}
              >
                {file.path}
                {file.isRisky && <span className="sr-only"> (risky)</span>}
              </span>
              <span className="shrink-0 text-muted-foreground">{file.status}</span>
              <span className="w-20 shrink-0 text-right tabular-nums">
                <span className="text-green-700 dark:text-green-400">+{file.additions}</span>{' '}
                <span className="text-red-700 dark:text-red-400">−{file.deletions}</span>
              </span>
            </li>
          ))}
        </ul>
      )}

      {files.length > FILES_SHOWN && (
        <Button
          variant="ghost"
          size="sm"
          className="w-fit"
          onClick={() => setShowAll(!showAll)}
          aria-expanded={showAll}
        >
          {showAll ? 'Show fewer files' : `Show all ${files.length.toLocaleString()} files`}
        </Button>
      )}
      {changedFiles > files.length && files.length > 0 && (
        <p className="text-xs text-muted-foreground">
          {files.length.toLocaleString()} of {changedFiles.toLocaleString()} changed files were fetched.
        </p>
      )}
    </DrawerSection>
  )
}
