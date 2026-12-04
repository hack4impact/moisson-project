/**
 * Sprint check-in, run by cron on Wednesday and Saturday. Tells the whole team, with
 * an @everyone, how far through the current sprint they are.
 *
 * A "sprint" is a GitHub milestone. Percentages come from the issues in it, not the
 * milestone's own counters, which also count pull requests.
 */
import { assertConfig, everyoneMention } from './config.mjs'
import { COLORS, clamp, sendDiscord } from './discord.mjs'
import { listMilestoneIssues, listMilestones } from './github.mjs'
import {
  dueState,
  percent,
  pickCurrentSprint,
  progressBar,
  sortByRemaining,
  tallyIssues,
} from './sprints.mjs'

assertConfig()

const repoFullName = process.env.GITHUB_REPOSITORY
if (!repoFullName) {
  console.error('::error::GITHUB_REPOSITORY is not set.')
  process.exit(1)
}
const [owner, repo] = repoFullName.split('/')

const now = Date.now()

/** Up to `max` issue links, with an honest "+N more" rather than a silent cut. */
function issueList(issues, max = 5) {
  const shown = issues
    .slice(0, max)
    .map((i) => `[#${i.number}](${i.html_url}) ${String(i.title).slice(0, 44)}`)
  if (issues.length > max) shown.push(`…and ${issues.length - max} more`)
  return clamp(shown.join('\n'), 1000)
}

const capitalise = (text) => text.charAt(0).toUpperCase() + text.slice(1)

/** Wednesday / Saturday: where the current sprint stands, to the whole team. */
async function reportProgress(milestones) {
  const sprint = pickCurrentSprint(milestones, now)
  const issues = await listMilestoneIssues(owner, repo, sprint.number, 'all')
  const { pct, closed, open, total, byPerson, unassignedOpen } =
    tallyIssues(issues)
  const due = dueState(sprint, now)

  console.log(
    `[sprint] ${sprint.title}: ${closed}/${total} closed (${pct}%), ${due.text}`,
  )

  if (total === 0) {
    console.log('[sprint] current sprint has no issues yet — staying quiet')
    return
  }

  const everyone = everyoneMention()
  const headline =
    pct === 100
      ? `**${sprint.title}** is done — all ${total} issues closed.`
      : `**${sprint.title}** is **${pct}% complete** — ${closed}/${total} issues closed, ${open} still open.`

  const fields = sortByRemaining(byPerson)
    .slice(0, 24)
    .map(([login, row]) => {
      const owned = row.closed + row.open
      return {
        name: `@${login} — ${row.closed}/${owned} done (${percent(row.closed, owned)}%)`,
        value: row.open === 0 ? '✅ nothing left' : issueList(row.openIssues),
      }
    })

  if (unassignedOpen.length > 0) {
    fields.push({
      name: `Unassigned — ${unassignedOpen.length} open`,
      value: `Nobody has picked these up yet:\n${issueList(unassignedOpen)}`,
    })
  }

  await sendDiscord({
    content: `${everyone.text} — sprint check-in: ${headline} ${capitalise(due.text)}.`,
    everyone: true,
    pingLogins: everyone.logins,
    embed: {
      title: `Sprint progress — ${sprint.title}`,
      url: sprint.html_url,
      color: due.overdue
        ? COLORS.review
        : pct === 100
          ? COLORS.unblocked
          : COLORS.ready,
      description:
        `\`${progressBar(pct)}\` **${pct}%**\n\n` +
        `**${closed}** closed · **${open}** open · ${due.text}` +
        (sprint.description ? `\n\n${clamp(sprint.description, 200)}` : ''),
      fields,
      footer: { text: 'Sprint check-in — every Wednesday and Saturday.' },
      timestamp: new Date().toISOString(),
    },
  })
}

const milestones = await listMilestones(owner, repo, 'open')
console.log(
  `[sprint] ${milestones.length} open milestone(s) in ${repoFullName}`,
)

if (milestones.length === 0) {
  console.log('[sprint] no open milestones — nothing to report on')
  process.exit(0)
}

await reportProgress(milestones)
