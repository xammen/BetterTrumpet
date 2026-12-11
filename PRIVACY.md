# BetterTrumpet privacy policy

BetterTrumpet sends two things over the internet: an anonymous usage ping and update checks.
You can turn off both. Everything else stays on your PC.

## 1. Anonymous usage ping

Each time BetterTrumpet starts, once startup finishes, it sends one HTTPS `POST` request to
`https://bettertrumpet.com/api/telemetry/ping` with this JSON body and nothing else:

| Field       | Example                                | What it is |
|-------------|----------------------------------------|------------|
| `id`        | `3f2c9a1e-8b4d-4c2a-9f1e-0d7b6a5c4e3f` | A random ID created the first time the ping is sent. It is not based on your hardware, your account or anything else about you. It is stored in `%APPDATA%\BetterTrumpet\telemetry_id.txt` (portable: `config\telemetry_id.txt` next to the app). Delete the file to get a new ID. |
| `version`   | `3.5.2`                                | The BetterTrumpet version. |
| `os`        | `10.0.26200.0`                         | The Windows version number. |
| `timestamp` | `2026-12-11T19:20:00.0000000Z`         | When the app started, in UTC. |
| `event`     | `app_start`                            | Always `app_start`. |

**Why:** to count how many installs are active and which BetterTrumpet and Windows versions
they run.

**What the server keeps:** the five fields above plus the time the server received them.
Each ping is deleted after 90 days. Your IP address is not stored with the ping. To limit
abuse (at most 10 pings per minute from one address), the server keeps a salted SHA-256 hash
of your IP address next to a per-minute counter. That hash is not linked to any ping and is
removed by a regular cleanup. Like any website, Cloudflare sees your IP address while it
delivers the request.

**Defaults:**

- **Installer:** a fresh install shows a Privacy page with this summary, a link to this
  policy and a checkbox for the ping. The checkbox starts unchecked if your Windows region
  (Settings > Time & language > Language & region > Country or region) is in the European
  Union, the United Kingdom or a related territory or microstate, and checked everywhere else.
- **Upgrades and silent installs** (winget, Chocolatey, the in-app updater) do not show the
  page and never change a choice you already made. If you never made one, the app uses the
  same region default.
- **Portable zip:** the ping is off until you turn it on, because there is no installer to
  show this policy.

**How to turn it off:** uncheck it on the installer's Privacy page, or turn off
**Send an anonymous usage ping** in Settings > Privacy & data. The ping is only sent at
startup, so the change applies from the next launch.

## 2. Update checks

When **Check for updates automatically** is on, BetterTrumpet sends an HTTPS `GET` request
to `https://api.github.com/repos/xammen/BetterTrumpet/releases/latest` 10 seconds after
startup, then every 6 hours. The request carries no ID and no settings, only the
`User-Agent: BetterTrumpet-UpdateChecker` header. The same request runs when you click
**Check for updates**.

An update is downloaded from GitHub only when you click **Install update**. GitHub sees your IP
address for these requests, like any website.

**How to turn it off:** uncheck **Check for updates automatically** on the installer's
Privacy page, or turn it off in Settings > Updates. It applies from the next launch.
Microsoft Store builds do not use this updater.

## 3. Links you click

Buttons such as Star on GitHub, Report a bug, Privacy policy or View release notes open a
page in your browser. BetterTrumpet sends nothing itself when you click them.

## What stays on your PC

- **Settings:** the registry key `HKCU\Software\EarTrumpet`, or `config\settings.json` next
  to the app in portable mode.
- **Logs:** `%APPDATA%\BetterTrumpet\logs` (portable: `config\logs`), at most 5 files of
  5 MB each.
- **Crash bundles:** when BetterTrumpet crashes, it saves a zip with its logs in
  `%APPDATA%\BetterTrumpet\diagnostics` (portable: `config\diagnostics`). Nothing is uploaded.
- **Diagnostics export:** Settings > Export diagnostics builds a support bundle. It warns you
  first that the bundle can contain app names, device names, process IDs, audio endpoint IDs,
  settings and recent logs. It replaces your user folder paths with `%USERPROFILE%`,
  `%APPDATA%`, `%LOCALAPPDATA%` and `%TEMP%`, opens the files so you can review or edit them,
  and zips them only after you confirm. You decide whether to share the zip.

## Nothing else is sent

BetterTrumpet sends no crash reports, contains no analytics or advertising SDK and needs no
account. It does not read or send your audio, the names of your apps or your devices.

## Who hosts what

- `bettertrumpet.com` and its ping endpoint are hosted on Cloudflare
  ([privacy policy](https://www.cloudflare.com/privacypolicy/)).
- Releases, downloads and update checks are served by GitHub
  ([privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)).
- Microsoft Store builds are also covered by the
  [Microsoft Store policies](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies).

## Questions

Open an issue at https://github.com/xammen/BetterTrumpet/issues.

BetterTrumpet is provided "as is", without warranty of any kind, express or implied, including
but not limited to the warranties of merchantability, fitness for a particular purpose and
noninfringement.
