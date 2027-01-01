// PreToolUse hook for Edit, Write and MultiEdit. Exit code 2 blocks the edit and shows the message to Claude.
// Rules CLAUDE.md can only ask for are enforced here:
//   1. Secrets files (.env, .env.*) are never edited. .env.example is fine.
//   2. Migrations already committed are never edited (they may be applied), nor is the model snapshot.
//      A migration Claude just generated is untracked until committed, so it can still be adjusted.
import { execFileSync } from 'node:child_process'
import path from 'node:path'

const input = JSON.parse(await readStdin())
const file = input.tool_input?.file_path
if (typeof file !== 'string') process.exit(0)

const root = path.resolve(process.env.CLAUDE_PROJECT_DIR ?? input.cwd ?? process.cwd())
const relative = path.relative(root, path.resolve(root, file)).split(path.sep).join('/')
const name = path.posix.basename(relative)

if ((name === '.env' || name.startsWith('.env.')) && name !== '.env.example') {
  block(`Blocked: ${relative} holds secrets. Claude does not edit it. Ask the user to change it, and keep ${'.env.example'} in step if a key is added.`)
}

if (relative.startsWith('src/PrRadar.Data/Migrations/') && isTracked(relative)) {
  block(
    `Blocked: ${relative} is a committed migration (or the model snapshot), so it may already be applied. ` +
      'Never edit it. Change the model and add a new migration: ' +
      'dotnet ef migrations add <Name> --project src/PrRadar.Data --startup-project src/PrRadar.Api. ' +
      'EF regenerates the snapshot itself.',
  )
}

function isTracked(relativePath) {
  try {
    execFileSync('git', ['ls-files', '--error-unmatch', '--', relativePath], { cwd: root, stdio: 'ignore' })
    return true
  } catch {
    return false
  }
}

function block(message) {
  console.error(message)
  process.exit(2)
}

async function readStdin() {
  let data = ''
  for await (const chunk of process.stdin) data += chunk
  return data
}
