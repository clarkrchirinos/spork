# Verification
- Before calling work done, run the relevant checks and show their output. Fix root causes. Never suppress errors, skip or delete tests, or weaken assertions to get green.
- No checks exist yet. When adding the stack, put the single-test, typecheck, lint and full-check commands here and allow them in `.claude/settings.json`.
- UI changes: start the dev server from `.claude/launch.json` and screenshot the change in the browser pane.

# Git
- Never commit to `main`. Branch as `feat/<slug>` or `fix/<slug>`.
- Conventional Commits (`feat:`, `fix:`, `chore:`, `docs:`), one logical change each.
- Author is only ever Clark. Never add `Co-Authored-By` trailers, "Generated with Claude Code" lines or any other Claude attribution to commits or PR descriptions.
- Open PRs with `gh pr create`. CI runs the full check; I review and squash-merge. Never merge yourself.

# Workflow
- Small change (the diff fits in one sentence): just do it.
- Multi-file, unfamiliar or uncertain: explore, then write the plan to `plans/<slug>.md` before editing.
- Large feature: interview me, then write `specs/<slug>.md` (files, interfaces, out of scope, end-to-end check). Implement it in a fresh session.
- Broad investigation: use subagents so their file reads stay out of this context.
- Guidance for one part of the codebase goes in a nested CLAUDE.md or a `.claude/rules/` file with `paths:`, not here.

When compacting, keep the list of modified files, the current plan, and the test commands.
