# Working on Odd Breed

For everyone who works here, and for coding assistants (Codex and others). It says the same as `CLAUDE.md`, for more than one contributor. How to set up, play and check: `README.md`.

## Before you start
- Take one GitHub issue. Look whether somebody is assigned or has an open branch or pull request for it. Assign yourself, or say so in a comment, before writing code.
- `git fetch`, and branch from the branch named in the issue or the newest `main`.
- Read the spec of that stage in `specs/`. What the maker decided there stands; ask before changing how the game plays.

## Git
- Never commit to `main` and never force-push. One branch for each task: `feat/<slug>`, `fix/<slug>`, `chore/<slug>` or `docs/<slug>`.
- Conventional Commits (`feat:`, `fix:`, `chore:`, `docs:`), one logical change each.
- Small pull requests about one thing, with `gh pr create`. Say what changed, how to try it, and paste the check output.
- Clark reviews and squash-merges. Never merge yourself, and never turn on auto-merge.
- **Everyone commits under their own name and address.** Never change somebody's Git identity and never commit as somebody else.
- No attribution to an AI anywhere: no `Co-Authored-By` trailers, no "Generated with" lines, in commits or pull requests.
- Commit only files that belong to your task. Never stash, reset or overwrite what somebody else left in the folder.

## Verification
- Before you say something is done, run the checks for it and show their output: `.\Check.cmd CheckStars` (one or more names).
- Read the lines, not only the end: `ok` and `WRONG`. If a check could not run, say so.
- Fix the cause. Never hide errors, skip or delete checks, or weaken them to get green. Known before: `CheckVehicleFights` has one WRONG line, "nobody stops them".
- A new feature brings its own check, in `Assets/Spork/Editor/SporkBuilder.<Topic>.cs`.
- What one can see: look at it in the game, and put a picture into the pull request.

## How we work
- A small change, one sentence long: just do it.
- Several files, or something unfamiliar: first write the plan to `plans/<slug>.md`.
- A large feature: first a spec in `specs/<slug>.md`, agreed with Clark.
- Stay in your own part. Two people don't work on the same scene, or the same big file, at the same time.

## Unity
- Exactly the version in `ProjectSettings/ProjectVersion.txt`. Don't update Unity or packages along the way.
- Never run it with `-nographics`: it overwrites real pictures with blank ones.
- Every new file under `Assets` is committed with its `.meta`. Pictures and sounds go into Git LFS by themselves (`.gitattributes`).
- After running Unity look at `git status`. Undo what you didn't mean: scenes that only have new object numbers, and the settings Unity rewrites when it makes the game (README, "When something goes wrong").
- Never change `*Rough*.png` (hand-drawn originals), or the ready-made creatures in `Assets/Spork/Resources/*.json`, unless that is the task.
- Checks use test saves (`SaveGame.pathOverride`), never the player's real ones.

## The game
- Original work only: no names, art, sounds, screens or story from other games.
- No blood: whoever is beaten falls down and is gone. American spelling. Calm screens, simple words.
- New sounds and pictures: only with rights we have. Write where they come from into `CREDITS.md`. Clark picks sounds before they go in.
- Never commit passwords, keys or personal files. The game needs none.
