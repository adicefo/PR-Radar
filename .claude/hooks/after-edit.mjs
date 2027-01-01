// PostToolUse hook for Edit, Write and MultiEdit: keeps what Claude writes clean, the way CI checks it.
//   .cs under src/ or tests/ (not migrations)  ->  dotnet format, limited to that file (fixes it in place)
//   .ts/.tsx/.js/... under web/src              ->  oxlint on that file, warnings included (exit code 2 shows Claude the problems)
// Anything else is ignored. A tool that is not installed yet (no node_modules, no .NET SDK) is skipped quietly.
import { spawnSync } from 'node:child_process'
import { existsSync, readdirSync } from 'node:fs'
import path from 'node:path'

const input = JSON.parse(await readStdin())
const file = input.tool_input?.file_path
if (typeof file !== 'string') process.exit(0)

const root = path.resolve(process.env.CLAUDE_PROJECT_DIR ?? input.cwd ?? process.cwd())
const absolute = path.resolve(root, file)
const relative = path.relative(root, absolute).split(path.sep).join('/')
if (!existsSync(absolute) || relative.startsWith('..')) process.exit(0)

if (relative.endsWith('.cs') && /^(src|tests)\//.test(relative) && !relative.startsWith('src/PrRadar.Data/Migrations/')) {
  const project = findProject(path.dirname(absolute))
  if (project) {
    run('dotnet', ['format', project, '--no-restore', '--include', relative], root, `dotnet format failed for ${relative}`)
  }
} else if (/^web\/src\/.+\.(ts|tsx|js|jsx|mjs)$/.test(relative) && existsSync(path.join(root, 'web', 'node_modules'))) {
  // Run oxlint's own script with node: no shell, so no quoting problems and no npx.cmd on Windows.
  run('node', [path.join('node_modules', 'oxlint', 'bin', 'oxlint'), '--deny-warnings', relative.slice('web/'.length)], path.join(root, 'web'), `oxlint found problems in ${relative}`)
}

/** The closest .csproj above the file, so format loads one project instead of the whole solution. */
function findProject(directory) {
  for (let dir = directory; !path.relative(root, dir).startsWith('..'); dir = path.dirname(dir)) {
    const project = readProjects(dir)
    if (project) return path.relative(root, path.join(dir, project)).split(path.sep).join('/')
    if (dir === path.dirname(dir)) break
  }
  return null
}

function readProjects(dir) {
  return readdirSync(dir).find((entry) => entry.endsWith('.csproj')) ?? null
}

function run(command, args, cwd, failure) {
  const result = spawnSync(command, args, { cwd, encoding: 'utf8', timeout: 110_000 })
  if (result.error) return // not installed: nothing to enforce here
  if (result.status !== 0) {
    console.error(`${failure}:\n${`${result.stdout}${result.stderr}`.trim().split('\n').slice(0, 40).join('\n')}`)
    process.exit(2)
  }
}

async function readStdin() {
  let data = ''
  for await (const chunk of process.stdin) data += chunk
  return data
}
