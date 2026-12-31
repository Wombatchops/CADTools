# DP ribbon — Phase 0 spike v2

**What this is:** the smallest thing that proves the risky parts of the plan ([`DP_Ribbon_Plan_v3.md`](DP_Ribbon_Plan_v3.md)) before the real ribbon is built.

**State:** code compiles for all three .NET targets and packages into one installer. **It has not been run in AutoCAD or on Windows** — I have no AutoCAD here. Expect to find faults; that is the point of the spike.

## Get the installer

`DPRibbonSetup_v0.2.0.exe` — one file. Either:
- GitHub → repo → Actions → latest "Ribbon spike build" run → download the `DPRibbonSetup` artifact; or
- build it: `./ribbon/build.sh` (needs the .NET 10 SDK; works on Windows Git Bash, Mac or Linux).

Not code-signed: Windows will warn on first run (More info → Run anyway).

| Run | Does |
|---|---|
| double-click | Installs / updates for the current user, reports existing AutoCAD customisation, changes nothing else |
| `/scan` | Only writes the customisation report |
| `/clean` | Installs, then backs up and removes what the report lists (asks first) — **do not use until scan reports are reviewed** |
| `/profile` | Installs, and from then on AutoCAD switches to a clean `DP - <name>` copy of its profile at every start. `/noprofile` turns it off |
| `/uninstall` | Removes the ribbon |
| `/quiet` | No windows |

## Tests

Do T1–T3 first; they need no Microsoft set-up. In each product, start AutoCAD, type `DPSPIKE`, and paste the output into the results table.

| # | Test | Pass when |
|---|---|---|
| T1 | Autoload: install, start each of AutoCAD, Advance Steel, MEP, Plant 3D, Civil 3D | `DPSPIKE` is a known command in all five with no APPLOAD; "Product (guess)" names the right product |
| T2 | Ribbon: look for the **Design Process** tab; switch workspace and back; flip `COLORTHEME` | Tab is there, returns after the workspace switch |
| T3 | Gated LISP: type `DPHELLO` in a new drawing and in a second drawing | Message prints in both |
| T4 | Microsoft sign-in: do the set-up below, restart AutoCAD | Command line says "Signed in as first.lastname@designprocess.net.au" with **no prompt** on a DP-joined PC; `DPSIGNIN` prompts once on any other PC |
| T5 | Autodesk ID: read the `Autodesk ID` line of `DPSPIKE` on two different users | We learn what `ONLINEUSERID` / `ONLINEUSERNAME` actually return (number, email, blank?) |
| T6 | Lock: set `"enforce": true`; test with (a) a non-DP Microsoft account, (b) a DP user not in the group | Ribbon buttons greyed, `DPHELLO` unknown, clear message |
| T7 | Sealed LISP: `DPSEALTEST`, then `DPSEALED`; copy `spike.sealed` to another Windows account and try to open it | Works for the owner; the file is unreadable elsewhere |
| T9 | Clean profile: on a PC with custom support paths / Startup Suite, type `DPPROFILE`; restart; then `DPPROFILEUNDO`. Repeat in one vertical. Then try the installer's `/profile` | Profile `DP - <name>` exists and is current; the strip list is right; the product still works normally (templates, tool palettes, vertical features); undo returns everything |
| T8 | Installer: run on a PC with existing customisation using `/scan` | Report lists what is really there; nothing changed |

Most likely to fail, in order: T9 in the verticals (profile switch during start-up),  T4 on AutoCAD 2024 and older (Microsoft's sign-in DLLs clashing with other add-ins), T1 "Product (guess)" (module names are from memory), T5 (may return nothing useful), T7 if a long LISP file cannot be passed in one go.

Log file: `%LOCALAPPDATA%\DesignProcess\CADTools\logs\loader.log`.

## Microsoft set-up for T4 (Entra admin, about 30 minutes)

Steps are from general knowledge of the Entra admin centre, not walked through this session — menu names may differ slightly.

1. Entra admin centre → App registrations → New registration. Name `DP CAD Tools`; **Accounts in this organisational directory only**.
2. Authentication → Add a platform → Mobile and desktop applications → custom redirect URI: `ms-appx-web://microsoft.aad.brokerplugin/<client ID>`.
3. API permissions → `User.Read` (delegated) → Grant admin consent.
4. Enterprise applications → DP CAD Tools → Properties → **Assignment required = Yes**. Users and groups → add group `DP-CADTools-Users`.
5. Create `%APPDATA%\DesignProcess\CADTools\dp.auth.json` on the test PC:

```json
{ "tenantId": "<Directory (tenant) ID>", "clientId": "<Application (client) ID>",
  "domain": "designprocess.net.au", "enforce": false }
```

The two IDs are identifiers, not secrets. There is no client secret anywhere in this design. Leave `enforce` false until T4 passes, then set true for T6.

## Results

| Product + release | T1 | T2 | T3 | T4 | T5 value | T6 | T7 | T9 | Notes |
|---|---|---|---|---|---|---|---|---|---|
| AutoCAD | | | | | | | | | |
| Advance Steel | | | | | | | | | |
| AutoCAD MEP | | | | | | | | | |
| Plant 3D | | | | | | | | | |
| Civil 3D | | | | | | | | | |

## What the spike is not

No real tools, no icons, no JSON-driven ribbon, no auto-update, no offline ticket, no Autodesk-ID binding (T5 only gathers the facts for it). The sealed-LISP test proves the mechanism with one small routine, not a full tool set.
