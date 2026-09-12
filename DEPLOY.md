# Putting focus.nvm on its own URL

The claude.ai artifact link shows the app inside Claude's website. That is fine for a
quick look while signed in, but it can never be an installable app: the page you see is
Claude's viewer with focus.nvm in a frame, it needs a claude.ai login, and on iPhone the
link is claimed by the Claude app. For a real PWA (install from Chrome, Add to Home Screen
on iPhone, offline, no login) the folder has to sit at its own HTTPS address.

Everything needed is in this folder. Nothing has to be built. Pick one host.

## Option A: GitHub Pages (free, no command line)

1. Sign in at github.com and create a new repository. Name it `focus-nvm`. Public is
   required for free Pages hosting; there is nothing sensitive in the app.
2. On the empty repository page choose **uploading an existing file**. Drag in the
   contents of this folder: `index.html`, `sw.js`, `manifest.webmanifest`, `.nojekyll`,
   and the `audio` and `icons` folders (drag the folders themselves, subfolders upload
   fine). Commit.
3. Repository **Settings → Pages → Build and deployment**: Source "Deploy from a branch",
   branch `main`, folder `/ (root)`. Save.
4. After a minute the address is `https://<your-username>.github.io/focus-nvm/`.

Command-line version, from inside this folder, after creating the empty repository:

```bash
git init
git add .
git commit -m "focus.nvm"
git branch -M main
git remote add origin https://github.com/<your-username>/focus-nvm.git
git push -u origin main
```

Then do step 3.

## Option B: Netlify or Cloudflare Pages (free, drag and drop)

1. Sign in at app.netlify.com (or dash.cloudflare.com → Workers & Pages → Create →
   Pages → Upload assets).
2. Drag `focus.nvm-site.zip` from `Desktop/rs/Claude Code` onto the upload area. The zip
   has `index.html` at its root, which is what these hosts expect.
3. You get an address like `https://something.netlify.app`. Rename it in the site
   settings if you like.

## Then install it

- **iPhone:** open the address in Safari, Share → Add to Home Screen. Launch from the
  icon. Tap Start once; rain, timer, chime and lock-screen controls keep going while you
  use other apps or lock the phone.
- **Chrome on Windows or Mac:** open the address; an install icon appears at the right
  end of the address bar (or menu → Cast, save and share → Install page as app). It opens
  in its own window and works offline.
- **Android:** open in Chrome, menu → Add to Home screen → Install.

## Updating later

Replace the files on the host with the new ones and bump `VERSION` in `sw.js` so
installed copies fetch the update on their next launch.

## Desktop-only shortcut without hosting

Chrome treats `localhost` as secure, so the local test server also allows install:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools\serve.ps1 -Port 8765
```

Open http://localhost:8765/ in Chrome and click the install icon. The installed app keeps
working from its offline cache even when the server is not running, but it exists only on
this PC. Hosting is the way to get it on the phone.
