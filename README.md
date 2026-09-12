# focus.nvm

A minimal black-and-white Pomodoro timer with rain. Built 2026-09-12.

## Where to use it

**The app (any device, no login):** https://nvmnjm.github.io/focus-nvm/
Hosted on GitHub Pages from the repository https://github.com/nvmnjm/focus-nvm. On iPhone
open it in Safari, tap Share, then Add to Home Screen. In Chrome click the install icon in
the address bar.

**Updating it:** this folder is a git checkout of that repository. From this folder run
`tools\deploy.ps1 "what changed"`; it bumps the offline-cache version, commits, and pushes,
and the site refreshes within a minute or two. Installed copies pick the update up on their
next launch.

**This computer, offline:** double-click `index.html`. No web fonts, no network needed.

**Quick look inside Claude (signed in, not installable):**
https://claude.ai/code/artifact/66c3098d-39d5-4ccb-912f-64bb10aa4ecb
This shows the app inside Claude's own viewer page, so it needs a claude.ai login, cannot
be installed as a PWA from Chrome, and on iPhone the link opens the Claude app instead of
Safari. See "Why the hosted link is awkward on iPhone" below.

**As a real app on iPhone, Chrome, or Android:** host the folder at its own address first.
`DEPLOY.md` has the steps (GitHub Pages or a drag-and-drop host; `focus.nvm-site.zip` next
to this folder is ready to upload). Then:
1. iPhone: open the address in Safari, Share → **Add to Home Screen**.
2. Chrome: open the address and click the install icon in the address bar.
3. Tap Start once; after that the rain, timer, chime and lock-screen controls keep working
   while you use other apps or lock the phone.

If the iPhone Home Screen version ever stops audio when you switch apps (this varies by
iOS version), use it as a normal Safari tab instead: Safari keeps page audio playing in the
background.

## What it does

- Focus, short break, long break, and sessions-before-long-break are all adjustable
  (1 to 180 min focus, 1 to 60 min short break, 1 to 120 min long break, 1 to 12 sessions).
  Presets for 25·5·15, 50·10·20 and 90·20·30. "Save current as default" makes the app open
  with your numbers every time; "Copy link" carries them to another device (Safari and the
  Home Screen app keep separate settings, so open the link once in each).
- Fifteen background sounds: Rain (Light, Steady, Heavy), Balanced noise, Bright noise,
  Dark noise, Ocean, Stream, Night, Fire, Steam, Airplane, Boat, Bus, Train, Rain on roof,
  Quiet night. All synthesized, all seamless loops. Stream and Fire are deliberately soft
  and sit a few decibels under the rain. The sound plays during
  focus only, during focus and breaks, or never. Volume slider on desktop; iPhone uses the
  side buttons. Only the default rain is downloaded up front; other sounds are fetched the
  first time you play them and kept for offline use.
- While a session runs, tapping another tab only previews that length; the running timer
  keeps going and the button reads "Start break" (or "Start focus") if you want to switch.
  "Back" returns to the live session. When nothing is running, tabs switch as before.
- A short motivation line under the timer (tap it for another, switch it off in Settings).
- Auto-start breaks, auto-start focus, or neither.
- Soft chime when a session ends (descending for focus, rising for breaks) plus an
  optional notification when you are in another tab or app.
- "Keep running in the background" plays silence during quiet stretches so a locked
  phone still fires the break-over chime.
- Appearance: Dark (default), Light, or System.
- Footer: today's sessions and minutes, a 12-week heatmap with one cell per day shaded by
  focus time (under 30 min, under 1.5 h, under 3 h, 3 h or more; relative to your goal if
  you set one), the current streak, and this week's total. Tap a cell for that day's
  detail. A one-line summary of last week appears on Mondays until you tap it away.
- Progress settings, all optional: a daily goal in sessions or hours; which weekdays count
  toward the streak and whether a day needs any session or the goal met; session labels
  (tap under the dots, recent labels offered as chips); an interruption counter while
  focusing; partial credit for a focus session abandoned after N minutes; the weekly line;
  and a switch to hide the footer entirely.
- Every finished focus session is logged with start time, length, label and interruptions.
  A finished session's toast has a "Don't count" undo for when you were not really there.
- History: total focus, longest streak, best day, the two-hour window you focus in most,
  this week by label, "Copy history" (a link that merges daily totals into another
  device), and CSV export of the session log. Kept in the browser for 400 days.
- Hold the Start button for a one-off session length (10 to 90 minutes) that leaves your
  defaults alone.
- Settings → Feedback opens a prefilled GitHub issue on the project for feature requests.
- Timing is deadline-based, so a throttled tab or a sleeping phone does not drift, and a
  running session survives a page reload. The ring empties as time passes and the line
  under the digits shows when the session ends.
- Keyboard: Space start/pause, R reset, N skip, comma for settings, Esc to close.
- Lock screen / media keys: play, pause, next (skip), previous (reset).

Settings and the tally live in the browser you are using (localStorage), so each device
keeps its own.

## Design

Pure black or pure white ground, SF Pro (Apple devices and this PC have it; other
machines fall back to the system font), thin tabular digits inside a hairline ring,
iOS-style segmented controls and switches. No color anywhere.

## Files

| Path | Purpose |
| --- | --- |
| `index.html` | The whole app: markup, styles, and script |
| `sw.js` | Service worker: caches the app and sounds for offline use, serves audio byte ranges |
| `manifest.webmanifest` | Install metadata (name, icons, standalone display) |
| `icons/` | App icons (192, 512, maskable 512, Apple touch 180): white arc and dot on black |
| `audio/` | Three 24-second seamless stereo rain loops, two chimes, one silent keep-alive loop |
| `tools/RainSynth.cs` | The generator that rendered the sounds and icons |
| `tools/serve.ps1` | Tiny local HTTPS-free static server for testing the service worker |

## Regenerating the sounds

The rain and chimes are synthesized, not recorded. Raindrops are short bursts of
band-limited noise only; an earlier version mixed in pure sine "plinks", which sounded
like a stray chime and was removed. To tweak, edit the parameters at the bottom of
`tools/RainSynth.cs` (hiss level, low-pass cutoff, drops per second, rumble, loudness)
and run in PowerShell from this folder:

```powershell
Add-Type -Path .\tools\RainSynth.cs -ReferencedAssemblies System.Drawing
[RP.Synth]::Run("$PWD")
```

Loops are written as 32 kHz 16-bit WAV on purpose: WAV loops seamlessly in every
browser, while MP3 and AAC leave a small gap at the loop point.

## Why the hosted link is awkward on iPhone

Two things get in the way of the claude.ai link in Safari on iOS:

1. claude.ai registers `/code/*` as a universal link for the Claude iPhone app, so tapping
   the link opens the Claude app instead of Safari. Pasting the address into Safari's
   address bar avoids that.
2. The page is private to your Claude account, so Safari has to be signed in to claude.ai.
   The sign-in email link is also a universal link and opens the Claude app, so copy the
   link out of the email and paste it into Safari, or sign in with Google/Apple if offered.
   A Home Screen copy keeps its own cookies, so it may ask you to sign in again.

The permanent fix is to host the folder somewhere that needs no login.

## Hosting it yourself (recommended for the phone)

The folder is a complete static Progressive Web App. Upload it as-is to any HTTPS static
host and it becomes installable with full offline support on every platform. GitHub Pages
is free and needs only a GitHub account:

1. Sign in to github.com and create a new repository (any name, for example `focus-nvm`).
   It has to be public for free Pages hosting; the address is unlisted unless you share it.
2. On the empty repository page choose **uploading an existing file**, drag the contents of
   this folder in (`index.html`, `sw.js`, `manifest.webmanifest`, the `audio` and `icons`
   folders; `tools` and `README.md` are optional), and commit.
3. Repository **Settings → Pages → Build and deployment → Source: Deploy from a branch**,
   branch `main`, folder `/ (root)`, Save.
4. After about a minute the site is live at `https://<your-username>.github.io/focus-nvm/`.
   Open that in Safari, tap Share, then Add to Home Screen.

Bump `VERSION` in `sw.js` whenever you change files so installed copies pick up the update.
