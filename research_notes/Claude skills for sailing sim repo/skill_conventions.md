# Project-level Agent Skills and CLAUDE.md conventions (checked 2026-12-05)

## 1. Location, discovery, frontmatter, limits

### Takeaway
A project skill is a folder `.claude/skills/<skill-name>/SKILL.md`, committed to git. In Claude Code every frontmatter field is optional (only `description` recommended), but the open Agent Skills spec and the API require `name` and `description` with stricter limits, so writing to the strict rules keeps a skill portable.

### Cited Findings
Location and discovery
- Project path `.claude/skills/<skill-name>/SKILL.md` applies to sessions in the repository; personal skills are in `~/.claude/skills/`; nested `<subdir>/.claude/skills/` and plugin `<plugin>/skills/` also exist. — [Skills docs](https://code.claude.com/docs/en/skills)
- Project skills load from the starting directory and every parent up to the repository root. Nested skills in subdirectories load only when Claude first reads or edits a file there. — [Skills docs](https://code.claude.com/docs/en/skills)
- Same-name precedence: enterprise over personal over project. Skills can replace bundled skills and built-in commands, except reserved names such as `ship`, `ship-local`, `steward`. A folder named `synced` and the name prefix `anthropic-skills` are reserved. — [Skills docs](https://code.claude.com/docs/en/skills)
- Skill directories are watched; adds, edits and removals apply within the running session (not in bare mode). `/reload-skills` re-scans if one does not appear. — [Skills docs](https://code.claude.com/docs/en/skills)
- `.claude/commands/*.md` still works with the same frontmatter except `name` and `paths`; skills are recommended for new commands because they can bundle files. — [Skills docs](https://code.claude.com/docs/en/skills), [.claude directory](https://code.claude.com/docs/en/claude-directory)

Frontmatter (Claude Code)
- Must start on the first line between `---` markers. All fields optional. Unknown field names are ignored silently. If the YAML does not parse, the skill loads with no fields set (still callable by `/name`, but Claude cannot match on a description). — [Skills docs](https://code.claude.com/docs/en/skills)

| Field | Effect |
| - | - |
| `name` | Name in the `/` menu; defaults to directory name |
| `description` | What and when; drives automatic invocation; defaults to first non-empty content line |
| `when_to_use` | Extra triggers, appended to description in the listing |
| `argument-hint`, `arguments` | Autocomplete hint; named `$name` arguments |
| `disable-model-invocation` | `true`: Claude cannot load it on its own; description not in context |
| `user-invocable` | `false`: hidden from `/` menu, Claude only |
| `allowed-tools` | Tools usable without a permission prompt once invoked |
| `disallowed-tools` | Tools removed while active |
| `model`, `effort` | Per-turn overrides |
| `context: fork`, `agent`, `background` | Run in a forked subagent |
| `hooks` | Hook definitions |
| `paths` | Globs for files that activate the skill |
| `shell` | `bash` or `powershell` for injected commands |
| `metadata`, `license`, `compatibility` | Accepted, not acted on |

Source for table: [Skills docs](https://code.claude.com/docs/en/skills)

Limits
- Claude Code: combined `description` + `when_to_use` truncated at 1,536 characters in the skill listing (configurable, `skillListingMaxDescChars`). The whole listing has a budget of 1% of the context window; on overflow, descriptions of least-used skills are dropped first (names remain). — [Skills docs](https://code.claude.com/docs/en/skills)
- API / Claude platform: `name` max 64 characters, lowercase letters, numbers, hyphens, no "anthropic" or "claude", no XML tags; `description` non-empty, max 1,024 characters, no XML tags. — [Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)
- Open spec: `name` and `description` required; `name` 1-64 chars, no leading, trailing or double hyphen, must match the folder name; `description` 1-1024; `compatibility` max 500; `allowed-tools` marked experimental. Validator: `skills-ref validate`. — [Agent Skills specification](https://agentskills.io/specification)
- Outside Claude Code (claude.ai upload, Skills API) only `name`, `description`, `license`, `compatibility`, `metadata`, `allowed-tools` are allowed; other keys are a hard error. — [Skills docs](https://code.claude.com/docs/en/skills)
- `<` and `>` in descriptions display as HTML entities; use square brackets or `argument-hint`. — [Skills docs](https://code.claude.com/docs/en/skills)
- Validation of project skills: `claude plugin validate .claude/skills` (v2.1.233+). — [Skills docs](https://code.claude.com/docs/en/skills)

Loading behaviour
- On invocation the rendered SKILL.md enters the conversation as one message and stays; the file is not re-read on later turns, so write standing instructions. After compaction the latest invocation of each skill is re-attached, first 5,000 tokens each, 25,000 combined. — [Skills docs](https://code.claude.com/docs/en/skills)
- `${CLAUDE_SKILL_DIR}` and `${CLAUDE_PROJECT_DIR}` are substituted in skill content and in Bash rules in `allowed-tools`, e.g. `allowed-tools: Bash("${CLAUDE_SKILL_DIR}/scripts/render.sh" *)`. — [Skills docs](https://code.claude.com/docs/en/skills)
- `` !`command` `` runs a shell command before Claude sees the skill and inlines the output; a non-zero exit aborts the invocation. Can be disabled with `disableSkillShellExecution`. — [Skills docs](https://code.claude.com/docs/en/skills)

### Inferences
- Safe portable subset for a repo: folder name = `name` (lowercase-hyphen, no "claude"/"anthropic"), `description` under 1,024 characters, other fields only when needed.
- In a Unity project, `.claude/skills/` at the repository root is outside `Assets/`, so skill files should not be imported by Unity or need `.meta` files (general Unity knowledge, not checked against Unity docs here).
- Paths containing spaces (as in many repo folder names) should be quoted in any bundled script or injected command.

### Gaps
- The large skills page was read through a summarising fetch tool in several passes; some sections may not have been seen. Wording should be re-checked at the source before quoting.

## 2. Descriptions, progressive disclosure, keeping skills short

### Takeaway
The description is what triggers a skill: third person, says what it does and when to use it, with the words a user would actually type, key use case first. Keep SKILL.md short (under 500 lines is the ceiling), put detail in files linked one level deep, and prefer running scripts for fragile deterministic steps.

### Cited Findings
Descriptions
- Include what it does and when to use it, specific key terms; always third person (the text is injected into the system prompt). Vague descriptions like "Helps with documents" are the anti-pattern. — [Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)
- Anthropic's skill-creator advises making descriptions somewhat "pushy" because Claude tends to under-trigger skills. — [anthropics/skills skill-creator](https://raw.githubusercontent.com/anthropics/skills/main/skills/skill-creator/SKILL.md)
- Not triggering: check keywords, ask "What skills are available?", invoke `/skill-name`, check YAML parses. Triggering too often: narrow the description or set `disable-model-invocation: true`. — [Skills docs](https://code.claude.com/docs/en/skills)
- Overlapping or vague descriptions can make Claude load the wrong skill or miss one. — [Features overview](https://code.claude.com/docs/en/features-overview)
- Naming: gerund form suggested (`testing-code`), noun phrases or action forms acceptable; avoid `helper`, `utils`, `tools`; be consistent. — [Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)

Length and structure
- Assume Claude is already capable; add only context it lacks and challenge each paragraph's token cost. SKILL.md body under 500 lines. — [Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)
- Spec guidance: metadata about 100 tokens, instructions under 5,000 tokens recommended, resources loaded as needed. — [Specification](https://agentskills.io/specification)
- Conventional folders: `scripts/` (executable), `references/` (docs read on demand), `assets/` (templates, static files). — [Specification](https://agentskills.io/specification)
- Link reference files directly from SKILL.md (one level deep; nested chains may be only partly read). Reference files over 100 lines should start with a table of contents. — [Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices) (skill-creator uses a 300-line threshold: [skill-creator](https://raw.githubusercontent.com/anthropics/skills/main/skills/skill-creator/SKILL.md))
- Say whether a script is to be run or read. Scripts are more reliable and cost only their output in context. Handle errors in the script, explain constants, list dependencies, use forward slashes. — [Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)
- Match freedom to fragility: exact commands for fragile ordered operations; prose heuristics where many approaches work. Offer one default, not a menu. Use consistent terms. Checklists and validate-fix loops for multi-step work. — [Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)
- Explain why a rule matters; frequent all-caps ALWAYS/NEVER is a sign to reframe. — [skill-creator](https://raw.githubusercontent.com/anthropics/skills/main/skills/skill-creator/SKILL.md)
- Put the most important instructions near the top (compaction may keep only the start). — [Skills docs](https://code.claude.com/docs/en/skills)
- Two content types: "reference" (conventions, domain knowledge) and "task" (step-by-step action). Task skills with side effects are often set to `disable-model-invocation: true`. — [Skills docs](https://code.claude.com/docs/en/skills)

Evaluation
- Recommended: run tasks without the skill, note failures, write about three test scenarios, write minimal instructions, test with a fresh instance, iterate on observed behaviour; test with each model used. — [Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)
- The `skill-creator` plugin runs with/without comparisons, grading and description tuning (`evals/evals.json`). — [Skills docs](https://code.claude.com/docs/en/skills)

### Inferences
- Good Unity-project candidates: running the test suites, comparing result files against a baseline, adding a benchmark, updating changelog and docs after a modelling change. Each is a multi-step procedure used only sometimes.
- Description pattern: "[Does X] for [this project's thing]. Use when [user phrases: run tests, benchmark, compare baseline...]."
- Skills should link to existing `docs/` files rather than copy them. Note the one-level rule is stated for files referenced from SKILL.md.

### Gaps
- No measured data found on trigger rates for different description styles. "Pushy" (skill-creator) and "make it more specific" (troubleshooting) pull in different directions; tune by observation.

## 3. CLAUDE.md versus skills; instructing Claude to create or update skills

### Takeaway
CLAUDE.md holds short facts and rules needed every session; multi-step procedures and occasional reference material go in skills. No official standard wording was found for a "create a skill after a confirmed workflow" rule, but the official pieces (add triggers, capture-after-success, `/verify` recording recipes) support one.

### Cited Findings
- CLAUDE.md: keep to facts Claude should hold every session (build commands, conventions, layout, "always do X"). A multi-step procedure, or something relevant to one part of the codebase, belongs in a skill or path-scoped rule. Add to CLAUDE.md after a repeated mistake or correction. — [Memory docs](https://code.claude.com/docs/en/memory)
- Target under 200 lines per CLAUDE.md. `@path` imports do not save context because imported files load with it. — [Memory docs](https://code.claude.com/docs/en/memory)
- `@path` imports are expanded at load; backslash-escape spaces; paths in backticks are not imported. — [Memory docs](https://code.claude.com/docs/en/memory)
- Include in CLAUDE.md how to verify work, misleading places in the code, decisions not visible in the repo, things corrected twice. Skills are for team procedures; in both, write only what Claude cannot find itself. — [Best practices](https://code.claude.com/docs/en/best-practices)
- Create a skill when you keep pasting the same instructions or checklist, or when a CLAUDE.md section has grown from a fact into a procedure. — [Skills docs](https://code.claude.com/docs/en/skills)
- Triggers: same prompt typed to start a task, or same multi-step procedure pasted a third time, means make a skill; a workflow you keep tweaking by hand is a skill needing revision. — [Features overview](https://code.claude.com/docs/en/features-overview)
- Documented pattern "CLAUDE.md + Skills": CLAUDE.md states the always-on rule ("follow our API conventions"), the skill holds the full guide. — [Features overview](https://code.claude.com/docs/en/features-overview)
- Claude already sees model-invocable skills' names and descriptions in every session. — [Features overview](https://code.claude.com/docs/en/features-overview)
- `.claude/rules/*.md` with `paths:` frontmatter loads only for matching files; without it, every session. `paths` is the only field read. — [Memory docs](https://code.claude.com/docs/en/memory)
- CLAUDE.md and skills are not enforcement; a rule that must hold every time should be a hook (or permission rule). — [Features overview](https://code.claude.com/docs/en/features-overview), [Best practices](https://code.claude.com/docs/en/best-practices)
- Auto memory (`~/.claude/projects/<project>/memory/`) is machine-local notes written by Claude, not shared via the repo. "Remember X" goes to auto memory; ask explicitly to put it in CLAUDE.md. — [Memory docs](https://code.claude.com/docs/en/memory)

Creating and updating skills with Claude
- Recommended flow: complete the task without a skill, identify the reusable context, ask Claude to create the skill, review for conciseness, test with a fresh instance, return observed failures for revision. Claude knows the format natively. — [Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)
- Capture successful approaches and common mistakes from a task into the skill; when Claude goes off track, have it reflect on why. — [Anthropic engineering blog](https://www.anthropic.com/engineering/equipping-agents-for-the-real-world-with-agent-skills)
- skill-creator: when the workflow is already in the conversation, extract tools, steps and corrections from history, then have the user fill gaps and confirm. When updating, keep the original name (no "-v2"). — [skill-creator](https://raw.githubusercontent.com/anthropics/skills/main/skills/skill-creator/SKILL.md)
- Bundled `/run-skill-generator` gets the app running from a clean environment and records what worked as `.claude/skills/run-<name>/`. `/verify` can record `.claude/skills/verify/SKILL.md`, which at repo root replaces the bundled `/verify`; Claude edits that recorded file only when it steered a run wrong (failed command, missing step). — [Skills docs](https://code.claude.com/docs/en/skills), [Commands](https://code.claude.com/docs/en/commands)

### Inferences
- CLAUDE.md need not list every skill (descriptions are already loaded); that would duplicate and go stale. Worth keeping: one line where a rule must route to a skill ("Run tests only via the `<name>` skill"), plus any hard safety rule that must be in context even if the skill never loads. A skill with `disable-model-invocation: true` is not in Claude's context, so mention it in CLAUDE.md or by name if Claude should suggest it.
- Proposed CLAUDE.md wording (a design suggestion, not an official template):
  "## Skills. Project procedures live in `.claude/skills/`. After a multi-step workflow has been run and confirmed to work (by its output or by the author), and it is likely to recur, propose a new skill or an update to the existing one, and write it only after the author agrees. Record only steps that were actually run, and the pitfalls met. If a skill step fails or proves wrong, fix the skill in the same change and mention it in the reply. Keep one source of truth: move a procedure out of CLAUDE.md or link to `docs/`, do not copy. Keep SKILL.md short; no secrets, tokens, personal data or absolute home paths (public repo)."
- Gating on "confirmed to work" and "propose first" mirrors the official capture-after-success flow and avoids a pile of speculative skills.
- If the author wants guaranteed behaviour (for example a reminder at session end), that needs a hook, not CLAUDE.md text.

### Gaps
- No official instruction text for self-authoring or self-updating skills from CLAUDE.md was found.

## 4. Pitfalls (stale skills, duplication, public repos, secrets)

### Takeaway
Main risks are stale or contradictory instructions, duplicated content, over-broad `allowed-tools` in a committed skill, and leaking secrets or personal data in committed files. Audit tools exist.

### Cited Findings
- Contradicting instructions may be resolved arbitrarily; review CLAUDE.md and rules periodically. `/doctor prompt-audit` (v2.1.283+) checks CLAUDE.md, rules and skills for outdated instructions, missing files or commands and contradictions; it changes nothing until asked. — [Memory docs](https://code.claude.com/docs/en/memory)
- `/skill-doctor` shows each skill's context cost and use; `/doctor` estimates listing cost. — [Commands](https://code.claude.com/docs/en/commands), [Skills docs](https://code.claude.com/docs/en/skills)
- Avoid time-sensitive content; if needed keep it in an "old patterns" section. — [Authoring best practices](https://platform.claude.com/docs/en/agents-and-tools/agent-skills/best-practices)
- A project skill's `allowed-tools` is applied even in a `-p` run in a never-trusted folder; a committed skill can grant itself broad access, so review it. — [Skills docs](https://code.claude.com/docs/en/skills)
- Use skills only from trusted sources; audit bundled files, scripts, dependencies and any instructions to contact external sources. — [Anthropic engineering blog](https://www.anthropic.com/engineering/equipping-agents-for-the-real-world-with-agent-skills)
- Claude may skip a skill instruction later in a session; rules that must always hold go in hooks. Phrase judgement guidance to cover the whole task. — [Skills docs](https://code.claude.com/docs/en/skills)
- Transcripts under `~/.claude/` are plaintext, including tool output; a printed credential is written to disk. — [.claude directory](https://code.claude.com/docs/en/claude-directory)

### Inferences
- Facts that change often (versions, baseline numbers, dates, open issues) should stay in one place (CLAUDE.md or `docs/`) and be linked from skills, not repeated.
- For a public repo: relative paths or `${CLAUDE_SKILL_DIR}` / `${CLAUDE_PROJECT_DIR}` instead of home-directory paths; no tokens, usernames, email addresses or third-party copyrighted material in skills, scripts or example outputs; scripts must not dump process arguments or environment variables that may contain tokens.
- Keep `allowed-tools` absent or narrow (specific bundled script), not blanket Bash.
- Do not name a skill `run` or `verify` unless the intent is to replace the bundled one.

### Gaps
- No official guidance specific to secrets inside skills in public repositories was found in the pages read.

## 5. .gitignore and what to commit under .claude/

### Takeaway
Commit the shared configuration (CLAUDE.md, `.claude/skills/`, `settings.json`, rules, agents); keep `settings.local.json`, `CLAUDE.local.md`, `.claude/worktrees/` and `agent-memory-local/` out of git.

### Cited Findings
- Marked for commit: `CLAUDE.md`, `rules/*.md`, `settings.json`, `.mcp.json`, `.worktreeinclude`, `skills/<name>/SKILL.md`, `commands/*.md`, `output-styles/*.md`, `agents/*.md`, `workflows/*.js`, `agent-memory/<name>/`. Not marked: `settings.local.json` and home-directory files. — [.claude directory](https://code.claude.com/docs/en/claude-directory)
- `settings.local.json` is "gitignored when Claude Code saves a setting to it". — [.claude directory](https://code.claude.com/docs/en/claude-directory)
- Permission approvals ("don't ask again") are saved to the main checkout's `.claude/settings.local.json`. — [Worktrees](https://code.claude.com/docs/en/worktrees)
- `CLAUDE.local.md` is for private per-project preferences; add to `.gitignore`. — [Memory docs](https://code.claude.com/docs/en/memory)
- Add `.claude/worktrees/` to `.gitignore`. — [Worktrees](https://code.claude.com/docs/en/worktrees)
- Subagent memory: `project` scope `.claude/agent-memory/<agent>/` is shareable via version control; `local` scope `.claude/agent-memory-local/<agent>/` should not be checked in. — [Subagents](https://code.claude.com/docs/en/sub-agents)
- If `.claude/skills` is gitignored, worktrees fall back to the main checkout's skills (v2.1.277+), but others cloning the repo get none. — [Worktrees](https://code.claude.com/docs/en/worktrees)

### Inferences
- Suggested additions to the repo `.gitignore`: `.claude/settings.local.json`, `CLAUDE.local.md`, `.claude/worktrees/`, `.claude/agent-memory-local/`. Listing them explicitly is safer than relying on machine-level ignores that other clones do not have.
- Do not ignore all of `.claude/`.
- In a public repo, review `settings.json`, `.claude/launch.json` (desktop preview server config, if created), `agent-memory/` and `.mcp.json` before committing; agent memory is Claude-written and may contain unexpected detail.

### Local state of this repository (read-only inspection, 2026-12-05)
- No `.claude/` directory exists and nothing under it is tracked. The repo `.gitignore` has no Claude-related entries; `git check-ignore` matched none of `.claude/settings.local.json`, a project skill path, `.claude/launch.json` or `CLAUDE.local.md`.
- `CLAUDE.md` is 51 lines (about 4.5 KB): within the official 200-line target, slightly over the file's own "about 45 lines" note. Its Testing section is a natural candidate to move partly into a skill.

### Gaps
- No official statement on whether `.claude/launch.json` should be committed was found in the pages read.
- Whether `skills/synced` or other generated folders can appear inside a project `.claude/` was not found.
