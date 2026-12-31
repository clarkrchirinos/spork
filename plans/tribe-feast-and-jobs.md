# Jobs by hut, turning buildings, five levels, and the feast (piece 7)

Asked by the user on 2026-12-22.

## Small changes
- **Rafts:** the whole sail is in the tribe's colour, with no dot (a dot looked like Japan's flag). Yours too.
- **Creature stage:** 5 brain segments of 100 XP instead of 8. The creature still ends up as big as before (12.8% a segment).
- **Huts for work** can be built from the start. Their ideas still only help once the hut stands.
- **Fishing** needs only the hut. Without the idea (now called "Fishing rods") fishers scoop with a net, and a catch takes 4 times as long (20 s instead of 5).
- **Jobs by hut:** pick members, click a hut for work: they walk to its door and come away with its job. With members picked, the + buttons on the left give the job to them (builders and guards have no hut). The chief never has a job.
- **Turning:** R while placing turns a building 15 degrees; held down it keeps turning, with Shift the other way. Not for the wall and the bridge. Saved per building.

## The feast
- **Feast ground:** 10 wood, 10 stone. Four full hearts and 30 food: the tribe's card has an Invite button.
- Every grown guest comes, the chief too, one behind the other. Yours come and sit down when the guests are near; guards keep walking round.
- Drawn at the invitation and saved: 1 in 4 betrays you. Then two signs show; with 1 in 5 honest tribes one does.
  whispering in pairs on the way, a spear on somebody's back, young left at home (only if they have any), bowls that stay full, somebody staring at your store.
- 40 seconds: eating, then dancing.
- **Honest:** friends for good. They never raid, can't be attacked, and bring 10 of something every 3 minutes. (Paths between villages and mixed colours are piece 8.)
- **Trap:** everybody there fights. Every guest and their chief beaten: the chief begs, you choose. Nobody of yours left standing within 30 m: they rob half of everything and go home, with no hearts.
- Hitting honest guests costs all hearts, and they run home. Hitting guests who meant to betray you starts the fight early.
- No raids during a feast. A feast goes on after loading.
- For testing: typing `feast` brings the newest tribe to a feast at once, `trick` one that betrays you.

## Checks
`CheckFeast` (honest, trap won, trap lost, attacking guests, saving), `CheckHutJobs` (jobs by hut, + with members picked, turning), and the changed parts of `CheckWorkHuts`, `CheckIdeas`, `CheckTribeColours` and the creature checks. Pictures 93.
