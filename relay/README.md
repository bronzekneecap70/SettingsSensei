# Sensei's relay

A small Cloudflare Worker between Settings Sensei and the owner's GitHub repositories.
The program never talks to the owner's accounts directly, so nothing in the program leads back to the owner.

| Request | What it does |
|---|---|
| `GET /data/manifest.json`, `GET /data/<file>.json` | Gives the newest game data (read from the repository, cached 10 minutes). Only known data paths. |
| `POST /report` | Makes an issue in the private inbox repository from a bug report. |
| `POST /suggest` | Makes an issue in the private inbox repository from a game suggestion. |
| `POST /idea` | Makes an issue in the private inbox repository from a feature idea. |
| `GET /cc/version`, `GET /cc/download`, `GET /cc/releases` | Cowboy Cooling self-update: the newest release of `CC_DATA_REPO` (version, SHA-256, download). |
| `POST /app/<name>/report`, `POST /app/<name>/idea` | Other Pixel Posse programs: makes an issue in the private repository `<owner>/<name>-inbox`. |
| `GET /app/<name>/version`, `/download`, `/releases` | Other Pixel Posse programs: newest release of the public repository `<owner>/<name>` for the self-update (version, SHA-256 and size of its .exe; redirect to the .exe; redirect to the release page). |

Reports, suggestions and ideas go only to a repository that GitHub says is **private**. If the inbox is
not private, the relay refuses them ("Sensei's mailbox is closed"), so they never become public. The code
repository can be public.

The relay does not log requests and does not store or forward the sender's internet address.
It accepts at most 5 messages per minute from one address.

## Set it up (once)

1. **Cloudflare account.** Make a free account at cloudflare.com. When Cloudflare asks for a
   `workers.dev` subdomain, choose a neutral name (not your name or user name). The relay address
   is `https://sensei-relay.<subdomain>.workers.dev`, and it is in the program.
2. **GitHub token.** GitHub → Settings → Developer settings → Fine-grained tokens → Generate new token.
   - Repository access: only `settings-sensei` and `settings-sensei-inbox` (a private repository).
   - Permissions: **Contents: Read-only** and **Issues: Read and write**. Nothing else.
   - Expiration: 1 year (set a reminder to make a new one).
3. **Deploy.** Cloudflare dashboard → Workers & Pages → Create → Import a repository.
   Connect GitHub, select `settings-sensei`, set **Root directory** to `relay`, and keep the deploy
   command `npx wrangler deploy`. Cloudflare deploys again after every push that changes `relay/`.
4. **Secrets.** Worker → Settings → Variables and Secrets → Add, type **Secret**:
   - `GITHUB_TOKEN`: the token from step 2.
   - `GITHUB_REPO`: `<your GitHub user name>/settings-sensei` (game data is read from here).
   - `ISSUE_REPO`: `<your GitHub user name>/settings-sensei-inbox` (must be private).
   - Optional, for Cowboy Cooling: `CC_DATA_REPO` = `<your GitHub user name>/cowboy-cooling` and
     `CC_ISSUE_REPO` = `<your GitHub user name>/cowboy-cooling-inbox` (must be private). The token then also needs
     Contents read on cowboy-cooling and Issues read/write on cowboy-cooling-inbox.
5. **Check.** Open the relay address in a browser: it says "Settings Sensei relay".
   Open `<address>/data/manifest.json`: it shows the data version.
6. Give the relay address to Claude. It goes into `src/SettingsSensei.App/Services/Relay.cs` (`BaseUrl`).
   Until then, Send copies the report, and Suggest and Check for updates say that the relay is not open.

## Add a new program

A new program needs no new secret. Make a private repository `<name>-inbox`, then edit the
GitHub token (step 2): add `<name>-inbox` under Repository access. The program posts to
`/app/<name>/report` and `/app/<name>/idea` with the header `X-Pixel-Posse: <name>` and the
JSON fields `title`, `text` and `version`.

## New game data

After every change in `data/`, run `python tools/make_manifest.py`. It raises the data version and
writes the hash of every file. A test fails when the manifest does not match the files.
Users get the new data with **Check for updates**; Sensei checks every file against its hash first.
