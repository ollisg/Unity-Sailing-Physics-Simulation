---
name: boat-record-change
description: Records finished work in the changelog, docs and CLAUDE.md and commits and pushes safely to this public repository. Use whenever finishing any change to the repository, updating documentation, or when asked to commit, merge or push.
---

# Record and commit

## Record (same change as the code)

1. `CHANGELOG.md`: one dated entry for a modelling or benchmark change. Include:
   - what changed and the switch that turns it off;
   - before and after numbers, grade and checks within limit;
   - whether new values are measured, fitted, assumed or chosen;
   - "Benchmark change:" in front if grades stop being comparable;
   - **which tests were not repeated**.
2. The matching document in `docs/`: how a model or test works goes in its own page (`physics-overview.md` keeps one
   row per model with its basis), dated results in `results-log.md`, open questions in `open-questions.md`.
3. `CLAUDE.md`: only lines that are now wrong or missing (baselines with date, flags, script order, open issues).
   It has a length limit of its own; replace rather than append.
4. A skill under `.claude/skills/` if one of its steps changed.

## Commit and push: always

The author's standing instruction (2026-12-05): when work is finished, commit it on `main` and push, without asking and
without making branches; it can be reverted later. This covers ordinary commits and pushes, not force-pushing or
rewriting history. A revert does not remove anything from the public history, so check before staging:

- `git status` and `git diff --stat`. Look for unintended changes to `SampleScene.unity`, materials or
  `ProjectSettings/`.
- Test outputs in `TestResults/` are tracked. Commit them with the code that produced them; leave out outputs of
  runs that were only trials. An output worth keeping from a one-off variant goes to `TestResults/archive/`.
- Every new asset has its `.meta`.
- Public repo: nothing from `ResearchMaterial/` beyond what `.gitignore` allows, no third-party papers or media, no
  tokens, no personal data, no home-directory paths in any file.

Use a short imperative summary line ("Add ...", "Fix ...") with a body that gives the graded results. Then
`git push origin main`. If the push is rejected, fetch and look at what is new before combining; never force.
If a check above fails, fix it before committing, or leave that file out and say so.
