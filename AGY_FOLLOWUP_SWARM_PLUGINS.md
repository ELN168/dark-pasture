# Dark Pasture — Follow-up: manifest fix + Swarm question + Plugins question

Do these three parts in order. Work only inside /home/hatch/workspace/game-dark-pasture/.
Do NOT switch accounts or models. Do NOT install anything. Do NOT start any swarm run.

## Part 1 — Small fix: Packages/manifest.json (game work completion)

The project is missing `Packages/manifest.json`, so the GameCI build cannot know which
packages to use. Create it for Unity 6000.0.23f1 (Unity 6 LTS):
- `com.unity.render-pipelines.universal` (URP 17.x — the version matching Unity 6000.0.23f1)
- `com.unity.inputsystem` (only if the TouchControls / PlayerController code actually uses
  it — check the code first; if the code uses only plain Unity UI + Input.touches, do NOT
  add it and say so)
- standard Unity 6 test-framework entries only if they are required for a default project
- Verify the file is valid JSON (python3 -m json.tool) and report the exact versions you chose.

## Part 2 — QUESTION: Antigravity "Swarm" (蜂群智能体)

A video about a new Antigravity feature called "Swarm" was shown to the user. I cannot
show you the video, so here is what it says — answer from your own knowledge of this CLI
and Antigravity, and say plainly when you are unsure or when something is desktop-only:
- Swarm is a multi-agent mode: type "/swarm" plus a task in the Antigravity chat, and it
  spawns one Orchestrator (蜂王/Coordinator) plus several worker agents (工蜂) that run
  in parallel, each with its own separate context window (so they do not pollute each
  other's context). A Verifier (验证者) checks each worker's output for quality/factual
  accuracy, and a Monitor (监控者/Stall Monitor) watches for stalled workers and
  unblocks them.
- Benefits claimed: avoids context pollution (each agent has its own context), parallel
  work saves time, verifier catches errors, monitor prevents stalls. Best for large
  projects and deep research.
- Quota: on the Pro plan (5-hour quota), one swarm round uses roughly 4-6% of the 5-hour
  quota, so about 2 rounds per 5 hours.
- Example uses: AI industry research (5 agents in parallel, merged into one report),
  tailoring one resume for 5 companies in parallel, thesis research, travel comparison,
  humanoid robot industry research, fixing bugs in a codebase (Express.js v5.3, 8 bugs,
  1290 tests — all fixed and passing).
- The video shows this in the Antigravity desktop app UI. It is NOT clear whether the
  CLI version supports it.

Questions:
1. Does THIS CLI version support a /swarm command or an equivalent multi-agent swarm
   mode? If yes, how is it invoked?
2. If it is available, can it be applied to our Diablo-like game work — e.g. parallel
   code generation for different systems (movement, combat, loot), parallel verification,
   or parallel balance testing? What would be the practical benefit and the quota cost?
3. If it is NOT available in the CLI, say so plainly and note whether it is
   desktop-app-only.

## Part 3 — QUESTION: Antigravity 2.0 Plugins / Marketplace

A second video about Antigravity 2.0 plugins was shown to the user. Summary:
- Most people only use Antigravity to write code (about half its capability). After code
  is written, all the manual follow-up work (open browser, click, screenshot, copy
  results, format, export PDF, switch windows, log into backends, upload, send to
  colleagues, wait, check again) — Antigravity can do all of that itself. What is
  missing is just the plugins.
- Three concepts: Skill = instruction manual (tells Antigravity HOW to do something).
  MCP = the hand that connects (lets AI reach browsers, docs, databases). Plugin =
  Skill + MCP bundled in one package, one click installs both.
- How to install (desktop app): open Antigravity → left sidebar Customizations →
  Marketplace → find it → click Add. Plugins needing sign-in (Google Calendar, Google
  Docs show "Sign in required") need the user to sign in with their own account.
  Plugins NOT in the marketplace (GitHub, Feishu) are added manually: copy the official
  MCP config from the official docs, paste it to Antigravity, say "install this MCP for
  me" — it edits the config file itself (it will stop and ask for confirmation before
  modifying config files; that is a protection setting).
- The 8 plugins: (1) Google Workspace — 6 SEPARATE plugins (Gmail, Calendar, Drive,
  Docs, Sheets, Slides), install only what you use. (2) Notion — official, read/write
  notes and projects. (3) Feishu/Lark — NOT in marketplace; Feishu official MCP; send
  messages, check schedules, fill tables; new official method lets it directly edit
  cloud docs. (4) Chrome DevTools — Google official, creator's #1 recommendation.
  Problem: AI writes a webpage but cannot see what it looks like. With it, AI opens
  Chrome itself, clicks buttons, checks errors, measures loading speed, fixes problems
  itself. Underlying tech is chrome-devtools-mcp (60k GitHub stars, ~10M downloads
  last month). (5) Figma — official partner; read a Figma file and build the webpage
  from it (colors, spacing, components). (6) Firebase — Google official backend; add
  login + database. (7) Vercel — partner, cloud hosting/deployment; "publish it for me"
  gives a working link; first time requires logging into your own Vercel account. Full
  chain: write → check errors (Chrome) → backend (Firebase) → go live (Vercel).
  (8) GitHub — 35k GitHub stars; NOT in marketplace, add manually (copy official MCP
  config from GitHub docs). Config needs the user's own GitHub token (like a key —
  never share it or screenshot it). After installing: "commit these changes and open
  a PR" — it does it itself.
- Warnings: do NOT install too many plugins — one plugin often brings a dozen+ tools
  and AI may pick the wrong one; if something breaks, go to Customizations → Installed
  and disable it. If unsure where to start: install the one you use every day first.

Questions (we use the CLI version, not the desktop app):
1. Which of these plugins/MCPs can be added to the CLI? Is there a Marketplace in the
   CLI, or must MCPs be added manually via config files?
2. Specifically for our game work (Diablo-like game + the 《拉霸江湖》 web game): can
   the Chrome DevTools MCP be added to the CLI so Antigravity can itself open Chrome,
   look at the game webpage, find errors and fix them? This would close the "AI cannot
   see the webpage" gap. If yes, what is needed to add it?
3. Can the GitHub MCP be added to the CLI (for committing and opening PRs on our
   dark-pasture repo)? What is needed (note: the user must provide/approve any token
   themselves; never ask for it in plain text)?
4. Can Firebase and Vercel MCPs be added to the CLI for deploying the game as a web
   page? What is needed?
5. Which of these would actually help our current game work the most, in your honest
   assessment? Do NOT install anything — just answer.

Report your answers clearly, section by section, and say plainly when you do not know
something or when a feature is desktop-app-only.
