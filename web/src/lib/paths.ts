/** In-app route to a repository's ranked pull requests. */
export function pullRequestsPath(repo: { owner: string; name: string }): string {
  return `/repos/${encodeURIComponent(repo.owner)}/${encodeURIComponent(repo.name)}`
}
