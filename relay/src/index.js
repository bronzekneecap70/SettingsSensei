// Settings Sensei relay (Cloudflare Worker).
//
// The program talks only to this relay, never to the owner's accounts directly.
//   GET  /data/manifest.json, /data/<path>.json  -> game data files (read from the private repo, cached)
//   POST /report                                  -> a bug report becomes a private GitHub issue
//   POST /suggest                                 -> a game suggestion becomes a private GitHub issue
//   POST /idea                                    -> a feature idea becomes a private GitHub issue
//   GET  /version                                 -> newest program version, its SHA-256 and the change log
//   GET  /download                                -> redirect to the newest SettingsSensei.exe (for self-update)
//   GET  /releases                                -> redirect to the newest Release page (manual download)
//
// Cowboy Cooling (sister program) uses the same relay under /cc/:
//   GET  /cc/data/<path>.json                     -> temperature data files (read from its code repository)
//   POST /cc/report, /cc/idea                     -> a bug report or a feature request becomes a private GitHub issue
//   GET  /cc/version, /cc/download, /cc/releases  -> newest Cowboy Cooling release (self-update), read from CC_DATA_REPO
//
// Other Pixel Posse programs use one shared route each:
//   POST /app/<name>/report, /app/<name>/idea     -> an issue in the private inbox "<owner>/<name>-inbox"
//   GET  /app/<name>/version, /download, /releases -> newest release of "<owner>/<name>" (self-update): the .exe
//        asset of the latest release, its SHA-256 (GitHub digest or "<exe>.sha256" asset) and size.
//        Works when the code repository is public; a private one answers 404 ("no release yet").
//   <owner> is the owner of GITHUB_REPO. No new secret per program: the token decides which inboxes are open
//   (give it Issues read/write on "<name>-inbox"). The request must have the header "X-Pixel-Posse: <name>".
//
// Secrets (set in the Cloudflare dashboard, never in this file):
//   GITHUB_TOKEN  fine-grained token: Contents read on the code repository, Issues read/write on the inbox
//   GITHUB_REPO   "owner/name" of the code repository (game data is read from its data/ folder)
//   ISSUE_REPO    "owner/name" of a PRIVATE inbox repository for reports, suggestions and ideas
//   CC_DATA_REPO  "owner/name" of the Cowboy Cooling code repository (temperature data in its data/ folder)
//   CC_ISSUE_REPO "owner/name" of a PRIVATE inbox repository for Cowboy Cooling reports and requests
//   (The token also needs Contents read on CC_DATA_REPO and Issues read/write on CC_ISSUE_REPO.)
//
// Reports go only to a repository that GitHub says is private. If the inbox is not private (or not set and
// the code repository is public), the relay refuses the message, so friends' reports never become public.
//
// Privacy: the relay does not store or forward the sender's internet address, and it does not log requests.

const MAX_REPORT = 6000;      // characters
const MAX_NAME = 120;
const MAX_STORE = 200;
const MAX_NOTE = 1000;
const MAX_IDEA = 2000;
const DATA_CACHE_SECONDS = 600;
const PER_MINUTE = 5;         // posts per address per minute (per relay instance; a soft limit)

const recent = new Map();     // address -> [times]; memory only, never stored
const INBOX_CHECK_MS = 10 * 60_000;
const inboxChecks = new Map();  // repo -> { ok, at }; memory only

export default {
  async fetch(request, env, ctx) {
    const url = new URL(request.url);
    try {
      if (request.method === "GET" && url.pathname.startsWith("/data/")) return await data(url, env, ctx);
      if (request.method === "POST" && url.pathname === "/report") return await post(request, env, "report");
      if (request.method === "POST" && url.pathname === "/suggest") return await post(request, env, "suggest");
      if (request.method === "POST" && url.pathname === "/idea") return await post(request, env, "idea");
      if (request.method === "GET" && url.pathname === "/version") return await version(env, ctx);
      if (request.method === "GET" && url.pathname === "/download") return await download(env);
      if (request.method === "GET" && url.pathname === "/releases") return Response.redirect(`https://github.com/${codeRepo(env)}/releases/latest`, 302);
      if (request.method === "GET" && url.pathname.startsWith("/cc/data/")) return await ccData(url, env, ctx);
      if (request.method === "GET" && url.pathname === "/cc/version") return await ccVersion(env, ctx);
      if (request.method === "GET" && url.pathname === "/cc/download") return await ccDownload(env);
      if (request.method === "GET" && url.pathname === "/cc/releases") {
        if (!env.CC_DATA_REPO) return text("Not found.", 404);
        return Response.redirect(`https://github.com/${env.CC_DATA_REPO}/releases/latest`, 302);
      }
      if (request.method === "POST" && url.pathname === "/cc/report") return await ccPost(request, env, "report");
      if (request.method === "POST" && url.pathname === "/cc/idea") return await ccPost(request, env, "idea");
      const app = url.pathname.match(APP_ROUTE);
      if (request.method === "POST" && app) return await appPost(request, env, app[1], app[2]);
      const update = url.pathname.match(APP_UPDATE_ROUTE);
      if (request.method === "GET" && update) return await appUpdate(env, ctx, update[1], update[2]);
      if (request.method === "GET" && url.pathname === "/") return text("Settings Sensei relay. Nothing to see here.", 200);
      return text("Not found.", 404);
    } catch {
      return text("The relay had a problem. Try again later.", 502);
    }
  },
};

// ---------- Game data ----------

const DATA_PATH = /^(manifest|games\/index|games\/settings\/[a-z0-9-]+|games\/templates\/[a-z0-9-]+|hardware\/[a-z0-9-]+|anticheat\/[a-z0-9-]+)\.json$/;

async function data(url, env, ctx) {
  const path = url.pathname.slice("/data/".length);
  if (!DATA_PATH.test(path)) return text("Not found.", 404);

  const cache = caches.default;
  const key = new Request(`https://relay.cache/data/${path}`);
  const hit = await cache.match(key);
  if (hit) return hit;

  const upstream = await fetch(`https://api.github.com/repos/${env.DATA_REPO || env.GITHUB_REPO}/contents/data/${path}?ref=main`, {
    headers: github(env, "application/vnd.github.raw+json"),
  });
  if (upstream.status === 404) return text("Not found.", 404);
  if (!upstream.ok) return text("The data store did not answer. Try again later.", 502);

  const response = new Response(await upstream.arrayBuffer(), {
    headers: {
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": `public, max-age=${DATA_CACHE_SECONDS}`,
    },
  });
  ctx.waitUntil(cache.put(key, response.clone()));
  return response;
}

// ---------- Program updates ----------

const EXE_NAME = "SettingsSensei.exe";
const VERSION_CACHE_SECONDS = 600;

function codeRepo(env) {
  return env.DATA_REPO || env.GITHUB_REPO;
}

async function latestRelease(env) {
  const answer = await fetch(`https://api.github.com/repos/${codeRepo(env)}/releases/latest`, {
    headers: github(env, "application/vnd.github+json"),
  });
  if (!answer.ok) return null;
  return await answer.json();
}

async function version(env, ctx) {
  const cache = caches.default;
  const key = new Request("https://relay.cache/version");
  const hit = await cache.match(key);
  if (hit) return hit;

  const release = await latestRelease(env);
  if (!release || typeof release.tag_name !== "string") return text("No release yet.", 404);
  const exe = (release.assets || []).find(a => a.name === EXE_NAME);
  let digest = exe && typeof exe.digest === "string" && exe.digest.startsWith("sha256:") ? exe.digest.slice(7) : null;
  if (!digest) {
    // Fallback: the release workflow also uploads SettingsSensei.exe.sha256.
    const file = (release.assets || []).find(a => a.name === EXE_NAME + ".sha256");
    if (file && typeof file.browser_download_url === "string") {
      const answer = await fetch(file.browser_download_url);
      const match = answer.ok ? (await answer.text()).toLowerCase().match(/[0-9a-f]{64}/) : null;
      digest = match ? match[0] : null;
    }
  }

  let changelog = null;
  const log = await fetch(`https://api.github.com/repos/${codeRepo(env)}/contents/changelog.json?ref=main`, {
    headers: github(env, "application/vnd.github.raw+json"),
  });
  if (log.ok) {
    try { changelog = JSON.parse(await log.text()); } catch { changelog = null; }
  }

  const body = JSON.stringify({
    version: release.tag_name.replace(/^v/, ""),
    sha256: digest,
    size: exe ? exe.size : null,
    changelog,
  });
  const response = new Response(body, {
    headers: { "Content-Type": "application/json; charset=utf-8", "Cache-Control": `public, max-age=${VERSION_CACHE_SECONDS}` },
  });
  ctx.waitUntil(cache.put(key, response.clone()));
  return response;
}

async function download(env) {
  const release = await latestRelease(env);
  const exe = release && (release.assets || []).find(a => a.name === EXE_NAME);
  if (!exe || typeof exe.browser_download_url !== "string") return text("No download yet.", 404);
  return Response.redirect(exe.browser_download_url, 302);
}

// ---------- Cowboy Cooling program updates ----------

const CC_EXE_NAME = "CowboyCooling.exe";

async function ccLatestRelease(env) {
  if (!env.CC_DATA_REPO) return null;
  const answer = await fetch(`https://api.github.com/repos/${env.CC_DATA_REPO}/releases/latest`, {
    headers: github(env, "application/vnd.github+json"),
  });
  return answer.ok ? await answer.json() : null;
}

async function ccVersion(env, ctx) {
  const cache = caches.default;
  const key = new Request("https://relay.cache/cc/version");
  const hit = await cache.match(key);
  if (hit) return hit;

  const release = await ccLatestRelease(env);
  if (!release || typeof release.tag_name !== "string") return text("No release yet.", 404);
  const exe = (release.assets || []).find(a => a.name === CC_EXE_NAME);
  let digest = exe && typeof exe.digest === "string" && exe.digest.startsWith("sha256:") ? exe.digest.slice(7) : null;
  if (!digest) {
    const file = (release.assets || []).find(a => a.name === CC_EXE_NAME + ".sha256");
    if (file && typeof file.browser_download_url === "string") {
      const answer = await fetch(file.browser_download_url);
      const match = answer.ok ? (await answer.text()).toLowerCase().match(/[0-9a-f]{64}/) : null;
      digest = match ? match[0] : null;
    }
  }
  const body = JSON.stringify({ version: release.tag_name.replace(/^v/, ""), sha256: digest, size: exe ? exe.size : null });
  const response = new Response(body, {
    headers: { "Content-Type": "application/json; charset=utf-8", "Cache-Control": `public, max-age=${VERSION_CACHE_SECONDS}` },
  });
  ctx.waitUntil(cache.put(key, response.clone()));
  return response;
}

async function ccDownload(env) {
  const release = await ccLatestRelease(env);
  const exe = release && (release.assets || []).find(a => a.name === CC_EXE_NAME);
  if (!exe || typeof exe.browser_download_url !== "string") return text("No download yet.", 404);
  return Response.redirect(exe.browser_download_url, 302);
}

// ---------- Reports and suggestions ----------

async function post(request, env, kind) {
  if (request.headers.get("X-Settings-Sensei") !== "1") return text("Not found.", 404);
  if (tooMany(request.headers.get("CF-Connecting-IP") || "")) return text("Too many messages. Wait a minute.", 429);

  const length = Number(request.headers.get("Content-Length") || "0");
  if (length > MAX_REPORT * 4) return text("Too long.", 413);

  let body;
  try { body = await request.json(); } catch { return text("Bad request.", 400); }

  let title, content;
  if (kind === "report") {
    const report = clean(body.report, MAX_REPORT);
    if (report.length < 10) return text("Bad request.", 400);
    const code = clean(body.code, 16).replace(/[^A-Z0-9-]/gi, "");
    title = `Bug report${code ? ` ${code}` : ""}`;
    content = "```text\n" + report.replace(/```/g, "'''") + "\n```";
  } else if (kind === "suggest") {
    const game = oneLine(clean(body.game, MAX_NAME));
    if (game.length < 2) return text("Bad request.", 400);
    const launcher = oneLine(clean(body.launcher, 40));
    const store = oneLine(clean(body.store, MAX_STORE));
    const note = clean(body.note, MAX_NOTE);
    const version = oneLine(clean(body.version, 20));
    title = `Game suggestion: ${game}`;
    content = `Game: ${game}\nLauncher: ${launcher || "unknown"}\nWhere to buy: ${store || "not given"}\n` +
      `Sensei version: ${version || "unknown"}` +
      (note ? "\n\nNote:\n```text\n" + note.replace(/```/g, "'''") + "\n```" : "");
  } else {
    const name = oneLine(clean(body.title, MAX_NAME));
    const idea = clean(body.idea, MAX_IDEA);
    if (name.length < 3 || idea.length < 10) return text("Bad request.", 400);
    const version = oneLine(clean(body.version, 20));
    title = `Feature idea: ${name}`;
    content = "```text\n" + idea.replace(/```/g, "'''") + "\n```\nSensei version: " + (version || "unknown");
  }

  const repo = await privateInbox(env, env.ISSUE_REPO || env.GITHUB_REPO);
  if (!repo) return text("Sensei's mailbox is closed. Try again later.", 503);

  const created = await fetch(`https://api.github.com/repos/${repo}/issues`, {
    method: "POST",
    headers: { ...github(env, "application/vnd.github+json"), "Content-Type": "application/json" },
    body: JSON.stringify({ title: noMentions(title), body: noMentions(content) }),
  });
  if (!created.ok) return text("The mailbox did not answer. Try again later.", 502);
  return text("Thank you. Sensei received it.", 201);
}

function github(env, accept) {
  return { Authorization: `Bearer ${env.GITHUB_TOKEN}`, Accept: accept, "User-Agent": "settings-sensei-relay" };
}

// The inbox repository, but only when GitHub says it is private. Checked again every 10 minutes.
async function privateInbox(env, repo) {
  if (!repo) return null;
  const now = Date.now();
  const check = inboxChecks.get(repo);
  if (check && now - check.at < INBOX_CHECK_MS) return check.ok ? repo : null;
  let ok = false;
  const answer = await fetch(`https://api.github.com/repos/${repo}`, { headers: github(env, "application/vnd.github+json") });
  if (answer.ok) {
    const info = await answer.json();
    ok = info.private === true;
  }
  inboxChecks.set(repo, { ok, at: now });
  return ok ? repo : null;
}

// ---------- Cowboy Cooling ----------

const CC_DATA_PATH = /^(manifest|temps\/general|temps\/parts\/[a-z0-9-]+)\.json$/;

async function ccData(url, env, ctx) {
  const path = url.pathname.slice("/cc/data/".length);
  if (!env.CC_DATA_REPO || !CC_DATA_PATH.test(path)) return text("Not found.", 404);

  const cache = caches.default;
  const key = new Request(`https://relay.cache/cc/data/${path}`);
  const hit = await cache.match(key);
  if (hit) return hit;

  const upstream = await fetch(`https://api.github.com/repos/${env.CC_DATA_REPO}/contents/data/${path}?ref=main`, {
    headers: github(env, "application/vnd.github.raw+json"),
  });
  if (upstream.status === 404) return text("Not found.", 404);
  if (!upstream.ok) return text("The data store did not answer. Try again later.", 502);

  const response = new Response(await upstream.arrayBuffer(), {
    headers: { "Content-Type": "application/json; charset=utf-8", "Cache-Control": `public, max-age=${DATA_CACHE_SECONDS}` },
  });
  ctx.waitUntil(cache.put(key, response.clone()));
  return response;
}

async function ccPost(request, env, kind) {
  if (request.headers.get("X-Cowboy-Cooling") !== "1") return text("Not found.", 404);
  if (tooMany(request.headers.get("CF-Connecting-IP") || "")) return text("Too many messages. Wait a minute.", 429);

  const length = Number(request.headers.get("Content-Length") || "0");
  if (length > MAX_REPORT * 4) return text("Too long.", 413);

  let body;
  try { body = await request.json(); } catch { return text("Bad request.", 400); }

  const name = oneLine(clean(body.title, MAX_NAME));
  const message = clean(body.text, MAX_REPORT);
  if (name.length < 3 || message.length < 10) return text("Bad request.", 400);
  const version = oneLine(clean(body.version, 20));
  const title = `${kind === "report" ? "Bug report" : "Feature request"}: ${name}`;
  const content = "```text\n" + message.replace(/```/g, "'''") + "\n```\nCowboy Cooling version: " + (version || "unknown");

  const repo = await privateInbox(env, env.CC_ISSUE_REPO);
  if (!repo) return text("The mailbox is closed. Try again later.", 503);

  const created = await fetch(`https://api.github.com/repos/${repo}/issues`, {
    method: "POST",
    headers: { ...github(env, "application/vnd.github+json"), "Content-Type": "application/json" },
    body: JSON.stringify({ title: noMentions(title), body: noMentions(content) }),
  });
  if (!created.ok) return text("The mailbox did not answer. Try again later.", 502);
  return text("Thank you. It arrived.", 201);
}

// ---------- Other Pixel Posse programs ----------

const APP_ROUTE = /^\/app\/([a-z][a-z0-9-]{1,38}[a-z0-9])\/(report|idea)$/;

async function appPost(request, env, name, kind) {
  if (request.headers.get("X-Pixel-Posse") !== name) return text("Not found.", 404);
  if (tooMany(request.headers.get("CF-Connecting-IP") || "")) return text("Too many messages. Wait a minute.", 429);

  const length = Number(request.headers.get("Content-Length") || "0");
  if (length > MAX_REPORT * 4) return text("Too long.", 413);

  let body;
  try { body = await request.json(); } catch { return text("Bad request.", 400); }

  const subject = oneLine(clean(body.title, MAX_NAME));
  const message = clean(body.text, MAX_REPORT);
  if (subject.length < 3 || message.length < 10) return text("Bad request.", 400);
  const version = oneLine(clean(body.version, 20));
  const title = `${kind === "report" ? "Bug report" : "Feature request"}: ${subject}`;
  const content = "```text\n" + message.replace(/```/g, "'''") + "\n```\nVersion: " + (version || "unknown");

  const owner = String(env.GITHUB_REPO || "").split("/")[0];
  if (!owner) return text("The mailbox is closed. Try again later.", 503);
  const repo = await privateInbox(env, `${owner}/${name}-inbox`);
  if (!repo) return text("The mailbox is closed. Try again later.", 503);

  const created = await fetch(`https://api.github.com/repos/${repo}/issues`, {
    method: "POST",
    headers: { ...github(env, "application/vnd.github+json"), "Content-Type": "application/json" },
    body: JSON.stringify({ title: noMentions(title), body: noMentions(content) }),
  });
  if (!created.ok) return text("The mailbox did not answer. Try again later.", 502);
  return text("Thank you. It arrived.", 201);
}

// ---------- Other Pixel Posse programs: updates ----------

const APP_UPDATE_ROUTE = /^\/app\/([a-z][a-z0-9-]{1,38}[a-z0-9])\/(version|download|releases)$/;

async function appUpdate(env, ctx, name, what) {
  const owner = String(env.GITHUB_REPO || "").split("/")[0];
  if (!owner) return text("Not found.", 404);
  const repo = `${owner}/${name}`;
  if (what === "releases") return Response.redirect(`https://github.com/${repo}/releases/latest`, 302);

  const cache = caches.default;
  const key = new Request(`https://relay.cache/app/${name}/version`);
  if (what === "version") {
    const hit = await cache.match(key);
    if (hit) return hit;
  }

  // Public releases only: no token, so a private repository is never read through this route.
  const answer = await fetch(`https://api.github.com/repos/${repo}/releases/latest`, {
    headers: { "Accept": "application/vnd.github+json", "User-Agent": "pixel-posse-relay" },
  });
  const release = answer.ok ? await answer.json() : null;
  if (!release || typeof release.tag_name !== "string") return text("No release yet.", 404);
  const assets = release.assets || [];
  const exe = assets.find(a => typeof a.name === "string" && a.name.toLowerCase().endsWith(".exe"));
  if (!exe || typeof exe.browser_download_url !== "string") return text("No download yet.", 404);
  if (what === "download") return Response.redirect(exe.browser_download_url, 302);

  let digest = typeof exe.digest === "string" && exe.digest.startsWith("sha256:") ? exe.digest.slice(7) : null;
  if (!digest) {
    const file = assets.find(a => a.name === exe.name + ".sha256");
    if (file && typeof file.browser_download_url === "string") {
      const sum = await fetch(file.browser_download_url);
      const match = sum.ok ? (await sum.text()).toLowerCase().match(/[0-9a-f]{64}/) : null;
      digest = match ? match[0] : null;
    }
  }
  const body = JSON.stringify({ version: release.tag_name.replace(/^v/, ""), sha256: digest, size: exe.size ?? null });
  const response = new Response(body, {
    headers: { "Content-Type": "application/json; charset=utf-8", "Cache-Control": `public, max-age=${VERSION_CACHE_SECONDS}` },
  });
  ctx.waitUntil(cache.put(key, response.clone()));
  return response;
}

function tooMany(address) {
  const now = Date.now();
  const times = (recent.get(address) || []).filter(t => now - t < 60_000);
  times.push(now);
  recent.set(address, times);
  if (recent.size > 5000) recent.clear();
  return times.length > PER_MINUTE;
}

// Plain text only: no control characters, limited length.
function clean(value, max) {
  return String(value ?? "").replace(/[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F]/g, "").trim().slice(0, max);
}

// Titles and short fields must stay on one line.
function oneLine(s) {
  return s.replace(/\s+/g, " ").trim();
}

// "@name" in an issue would notify that GitHub user. A zero-width space stops it.
function noMentions(s) {
  return s.replace(/@/g, "@​");
}

function text(message, status) {
  return new Response(message, { status, headers: { "Content-Type": "text/plain; charset=utf-8" } });
}
