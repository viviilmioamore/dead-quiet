# Dead Quiet

2D top-down stealth action, Unity 2D URP. Full game design: Docs/GDD.md (read it before starting any task).

## Current scope
Portfolio demo, full playthrough 10–15 minutes. Do only what the user asks for in the current message. Do not build ahead.

## HOW TO WORK (most important)
- You are an agent with file tools. ALWAYS create and edit files directly in the project yourself.
- NEVER paste code into the chat for the user to copy. NEVER ask the user to edit files by hand.
- Do not explain the code, do not narrate your plan, do not ask for confirmation. Just do the work silently, then report once at the end.
- Creating new files and editing existing files needed for the task is allowed and expected. Only do not DELETE or fully rewrite unrelated files.
- If you cannot write files or run a tool, say so in ONE sentence and stop. Do not fall back to showing code.
- Never claim something is done unless the file really exists. Before reporting, verify by listing the files you created or changed.

## Working rules
- One feature per request, small steps.
- All tunable values (noise radii, speeds, AI timings, damage, recipes, slots) go into ScriptableObject assets, not hard-coded.
- Core pillar: every action creates a SoundWave with a radius (GDD section 3.2). Keep this system central and simple.
- After changes, check the Unity console for errors and fix them before reporting done.
- Code and comments in English.

## FINAL REPORT FORMAT (in Russian, simple language, max 15 lines)
1. List of created/changed files (full paths).
2. What to test by hand in Play mode, step by step.
3. One line: remind to run `git add .` and `git commit`.
Nothing else. No code in the report.