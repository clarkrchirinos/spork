# Visual detail pass

Local issue: Cris's request for a full visual pass, owned by Cris alone on `feat/cris-visual-detail`, based on `cbdbf930`. No upstream claims, merges or messages. See [visual direction](../specs/visual-detail.md). Clark reviews before integration.

1. Capture the running game with SporkSameSpots and SporkPlaySpeed, using isolated test saves. Extend repeatable coverage to the city, orbit and landing. Compare full-resolution frames and frame costs.
2. Work from large areas inward. Check HDR lighting, sun contrast, practical lights and the pool. Compare the same spots before moving on.
3. Break up repeating silhouettes and blunt geometry through render meshes only.
4. Improve material response and spatial variation on terrain, plants, creatures and manufactured objects.
5. Improve grounding and shadow penumbrae without losing readability.
6. Add atmospheric separation and motion that fit the biome.
7. Check local reflections against the visible surroundings.
8. Test planted feet, transitions, secondary motion and impact effects. Preserve all gameplay transforms.
9. Balance post effects. Add a persistent lower-cost option and exercise switching between profiles.
10. Compare every pass in Play Mode. Run relevant checks and repeat the benchmark routes. Build a local Windows player, verify launch and inspect git status. Keep generated changes out of the work.

## Baseline observations, largest areas first

- Island, village, war and city. Dense grass repeats the same broad triangular blade. From high up the ground loses much of its texture. Smooth pink and blue tree crowns look almost identical at middle distance. Cliff bands and plateaus can look painted. Pale clouds and the horizon compete with the silhouettes at noon.
- Cell pool. The water behind the cells fills nearly the whole image. Its shafts and soft shapes read clearly, but the caustic layer is faint. Clear bodies need separation from that layer. Preserve authored food and body colors.
- Fish. The seabed dominates most views with continuous rows of yellow sand. Interrupt these with current-sorted fragments, cool shadows and stronger changes with depth. Reef branches can be angular. The coastline needs wet highlights.
- Grounding. Heavy shadows stay evenly sharp, some distant props lack contact, grass obscures feet and the lake's foam is broad. At night lamp falloff and moonlit surfaces compete. Metal, ice and the cockpit rely too heavily on the sky alone.
- Close-ups. Skin relief reads as cracked clay in direct light. Wood and stone repeat, and manufactured corners lack edge highlights. Look for plants moving together and sliding planted feet during turns.
- Space. The luminous planet rim and star core can lose detail. The cockpit wall looks flat and lit lamps need localized spill. Check the view after a full landing.
- Performance. Before changes the 1080p editor routes on DarkOak have ample headroom during normal play. Loading and some transitions exceed the frame budget. Keep these outliers visible in the report. The baseline editor logs also show an intermittent UnityEditor.Search.SearchDatabase startup exception, unrelated to gameplay.

## Local playable checkpoint

To play, close Unity and double-click `Play.cmd` in the repository. It makes the Windows player from this branch and starts it. The previous standalone executable was left untouched. For Play Mode, use `Play.cmd editor` with Unity 6000.4.4f1. Toggle **Simple graphics** in Settings on the main menu or pause panel. The default keeps temporal filtering on land and at sea, scene history for reflections, and the additional shadow and atmosphere passes.

This pass extends the existing HDR sky capture, material maps, occlusion, water reflections and post processing. It adds more varied island and reef geometry, bevels on solid city pieces, clearer underwater light and terrain, fire spill, distance-dependent shadow filtering and haze, nearby reflections, planted feet and fading tracks, fin and branch follow-through, and impact particles. The reflection trace uses visible history and falls back to the environment. Shadow filtering uses the D3D cascade path with URP fallback.

### Evidence on DarkOak

Open `Builds/VisualCheckpoint/index.html` for 17 matched before/after views at 1920 × 1080 and links to the trail, cell impact, Settings and simpler profile. These are local review files. The original 26 frames, 18 post-pass frames and 13 simple frames are preserved in that folder. The full sequence of intermediate captures is under `Logs/visual-*`. Lighting, actors and particle timing can vary between captures.

`Check.cmd` passed CheckCreatureWalking, CheckLandLook, CheckRealLight, CheckMainMenu and CheckVisualDetail, with test saves. The first profile-switch check failed in edit mode. Updating the active views directly fixed it and the check passed on rerun. The new check also verifies stationary foot contact on a slope, release after a cut, unchanged root and camera transforms, and bevel bounds. The six-view default benchmark on DarkOak measured 2.1–4.5 ms average frame times at 1080p, excluding loading. See `Logs/detail-default.log` for individual frames and transitions. Unity Search logged an editor startup exception in the Play Mode captures before and after the pass. It did not appear in the successful targeted checks.

### Remaining verification

The usage-reserve stop ended work at the tested source checkpoint. No Windows player was rebuilt or smoke-tested. All seven gameplay stages were sampled through automated routes and scene bookmarks. A full campaign, every animation and surface, off-screen reflections, frame pacing in every transition, low-end hardware and a final Space performance run remain unverified. No changes were published or merged. Keep the branch local pending coordination with Clark.

## UI handoff

Inspect the Settings panel immediately in `Builds/VisualCheckpoint/24-settings.png` or `24a-settings-at-start.png`. The same folder preserves the original menu test images `23-main-menu.png`, `28-menu-fly-in.png` and `29-planet-boom.png`. The panel is shared by Main Menu and Pause. A new Simple graphics row follows Screen size and uses the existing toggle, font and palette. It stores an independent preference in `spork.graphics.simple` and updates the renderer without changing display size, audio or game saves. The menu and rendering checks passed. The persistent graphics preference has not been validated across two standalone launches. No replacement HUD, full menu redesign or external art assets were created in this checkpoint.

The additional Modern stage benchmark completed before shutdown. Some frames exceeded 33 ms, including a 140.9 ms outlier, so a locked 60 fps is unverified. The full log is preserved as `Builds/VisualCheckpoint/detail-Modern.log`.
