---
name: boat-record-change
description: Records finished work in the changelog, docs and CLAUDE.md and prepares a safe commit for this public repository. Use when wrapping up a modelling, benchmark or test change, updating documentation, or when asked to commit, branch, merge or push.
---

# Record and commit

## Record (same change as the code)

1. `CHANGELOG.md`: one dated entry for a modelling or benchmark change. Include:
   - what changed and the switch that turns it off;
   - before and after numbers, grade and checks within limit;
   - whether new values are measured, fitted, assumed or chosen;
   - "Benchmark change:" in front if grades stop being comparable;
   - **which tests were not repeated**.
2. The matching document in `docs/`.
3. `CLAUDE.md`: only lines that are now wrong or missing (baselines with date, flags, script order, open issues).
   It has a length limit of its own; replace rather than append.
4. A skill under `.claude/skills/` if one of its steps changed.

## Commit or push: only when asked

Check before staging:

- `git status` and `git diff --stat`. Look for unintended changes to `SampleScene.unity`, materials or
  `ProjectSettings/`.
- Test outputs in `BuoyancyTests/` are tracked. Commit them with the code that produced them; leave out outputs of
  runs that were only trials.
- Every new asset has its `.meta`.
- Public repo: nothing from `ResearchMaterial/` beyond what `.gitignore` allows, no third-party papers or media, no
  tokens, no personal data, no home-directory paths in any file.

History uses a short imperative summary line ("Add ...", "Fix ...") with a body that gives the graded results, on a
descriptive kebab-case branch that is fast-forwarded into `main`. If you are on `main`, branch first.
