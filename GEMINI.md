# Dead Quiet

2D top-down stealth action, Unity 2D URP. Full game design: Docs/GDD.md (read it before starting any task).

## Current scope
Development plan is 8 weeks. Weeks 1-2: white-box prototype (player movement, mouse aim,
crouch/walk/sprint, SoundWave, field-of-view cone, zombie FSM, knife + pistol).
Do only what the user asks for in the current message. Do not build ahead.

## Working rules
- Work in small steps: one feature per request.
- Never delete or rewrite existing files unless asked.
- All tunable values (noise radii, speeds, AI timings, damage) go into ScriptableObject assets, not hard-coded.
- Core pillar: every action creates a SoundWave with a radius (see GDD section 3.2). Keep this system central and simple.
- After changes, check the Unity console for errors and fix them before reporting done.
- Code and comments in English. Explanations to the user in Russian, simple language (the user is a beginner).
- At the end of each task tell the user exactly what to test by hand in Play mode.
- Remind the user to run `git add .` and `git commit` after a working step.
