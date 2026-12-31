# DP AutoCAD Ribbon — plan v3

Status: **Phase 0 spike code written and compiling; nothing run in AutoCAD yet.** v3, 1 Jan 2027 (AEST). Spike instructions: [`DP_Ribbon_Spike_v2.md`](DP_Ribbon_Spike_v2.md).

Changes from v1: protection **Level 2 chosen**; first install is a **single self-running file**; optional clean-out of existing AutoCAD customisation; second check against the **Autodesk account** (section 7a). Changes from v2: **clean DP AutoCAD profile** built (section 6).
Mockups (dark / light): Design canvas "DP AutoCAD Ribbon" — https://claude.ai/artifact/CUN9Vm2ENFrAYihh8VmJnZ (private to the owner until shared).

Confidence key used below: **[V]** checked against vendor documentation this session · **[K]** general knowledge, not re-checked · **[A]** assumption to confirm.

---

## 1. What it is

One **Design Process** ribbon tab that loads by itself in AutoCAD, Advance Steel, AutoCAD MEP, Plant 3D and Civil 3D, and:

1. loads the standard DP tools (LISP, macros, blocks, templates);
2. loads each user's own macros / LISP from a folder they nominate;
3. shows one discipline panel that changes with the product;
4. links to the HTML "Studios" for tools not yet built inside AutoCAD;
5. updates itself without anyone reinstalling;
6. only works for a signed-in, active `@designprocess.net.au` Microsoft account.

## 2. Recommended architecture

| Part | What | Why |
|---|---|---|
| **Bundle** | `DesignProcess.bundle` in the Autodesk `ApplicationPlugins` folder with a `PackageContents.xml` | AutoCAD's Autoloader loads it at start-up with no APPLOAD / acad.lsp edits. The same format and folders are used by the AutoCAD-based verticals **[V for AutoCAD; K for each vertical — test all five]** |
| **Loader** (small .NET DLL) | Signs in, checks for updates, then loads the active version of everything else | Must be small and stable because it is the one file updates cannot easily replace while AutoCAD is open |
| **Core** (.NET DLL, versioned) | Builds the ribbon from JSON, palettes, Studio links, user-tool loader | Ribbon built in code, so it can be locked, switched per product and extended by the user file |
| **Tools** (LISP + JSON + blocks) | The actual commands | Runtime-independent: the same LISP runs in every AutoCAD release, so most updates need no recompiling |
| **Release channel** | A folder of versioned packages + `manifest.json`, readable only with a DP sign-in | Gives automatic updates and ties downloads to the handshake |

### .NET versions — this drives the build

| AutoCAD | Series | .NET | Note |
|---|---|---|---|
| 2021–2024 | R24.x | .NET Framework 4.8 | **[K]** |
| 2025, 2026 | R25.x | .NET 8 | **[V]** Autodesk has said 2026 is moving to .NET 10 by update — check release notes before building |
| 2027 | R26.0 | .NET 10 | **[V]** Not binary compatible with 2025/2026; needs its own build |

So the Loader and Core are built three times (net48 / net8 / net10) from one code base, and `PackageContents.xml` picks the right one with `SeriesMin` / `SeriesMax`. **Keep as much as possible in LISP and JSON** so this cost stays small.

### Ribbon: built in code from `ribbon_v1.json` (recommended)

- Alternative 1 — partial CUIx file shipped in the bundle. Simpler, users can rearrange it in CUI, but it cannot be locked by sign-in, and per-user panels need a second CUIx.
- Alternative 2 — CUIx for the fixed panels + code only for *My Tools* and the *Design Process* status panel. A reasonable fallback if runtime ribbons prove fragile.
- Known gotcha with runtime ribbons: AutoCAD drops them when the workspace changes; the code must watch `WSCURRENT` and rebuild the tab **[V — Autodesk forum / blog]**.
- Dark / light: read `COLORTHEME` (0 dark, 1 light) and swap icon sets; ship every icon at 16 and 32 px in both themes **[K]**.

## 3. Ribbon layout (grouped by relevance)

One tab, nine panels, left to right in the order work usually flows.

| Panel | Large button | Small buttons | Everywhere? |
|---|---|---|---|
| **Project** | Project Setup, Title Block | Drawing Register, Revision, Project Folder | Yes |
| **Standards** | Apply Layers | Text & Dim Styles, Check Drawing, Purge & Audit | Yes |
| **Annotate** | Level Marker | Section Mark, Grid Bubbles, Leader Note (overflow: Rev Cloud, North Point, Break Line) | Yes |
| **Library** | Block Library (palette) | Standard Details, Vendor Assets, Samplers | Yes |
| **Studios** | Conveyor Studio, Import Export | Stockpile, Manway, HD Bolt, Stair, Hopper Studio · All Studios… | Yes |
| **Discipline** | *changes per product — see below* | | Per product |
| **Output** | Batch Plot | PDF Set, eTransmit, Export Schedule | Yes |
| **My Tools** | — | The user's own macros · Manage… · Reload · Add Macro | Per user |
| **Design Process** | Sign-in status, version | Updates, Settings, Help | Yes |

Discipline panel (tool names taken from `docs/CADAI_Notes_v1.pdf`):

| Product | Panel | Tools |
|---|---|---|
| AutoCAD | General | Quick Dims, Align to UCS, Count Blocks, Table from CSV |
| Advance Steel | Steel | Stair Flight, Ladder, Handrail & Gate, Conveyor Trestle, Gantry, Sump Pump Frame, HD Bolt Layout |
| AutoCAD MEP | Electrical & Services | Cable Tray, Lighting Layout, Switchroom, Control Panel, Transformer, Light & Power, Cable Schedule |
| Plant 3D | Piping | Pump Suction, Hydrant, Sharkfin Sampler, Line Number Tag, Spec Check, Tank Nozzles, Line List |
| Civil 3D | Civil | Stockpile, Live Volume, Culvert & Headwall, Turkey Nest Dam, Shed Pad, RL from Surface, Volume Report |

The product is detected at start-up; each panel in `ribbon_v1.json` carries a `products` list. Tool names are proposals — the general-drafting ones (Project, Standards, Annotate, Output) are my suggestions, not from your notes.

### Studio links (placeholder buttons)

Every tool has a `status`:

| `status` | Button does | Mark on button |
|---|---|---|
| `native` | Runs inside AutoCAD (e.g. Conveyor Studio **[A — I have assumed it already runs in AutoCAD]**) | none |
| `studio` | Opens the tool's HTML Studio in the default browser beside AutoCAD; the user works there and exports (STEP, DXF, JSON, CSV) | small "opens in browser" arrow |
| `planned` | Greyed out, tooltip says "not built yet" | greyed |

```json
{ "id": "manway", "label": "Manway Studio", "icon": "tank",
  "status": "studio", "url": "studios/ManwayStudio_v3.html",
  "export": ["step"], "import": "IMPORT" }
```

- Moving a tool from `studio` to `native` is a one-line change in the JSON plus the new command — the button, its place and its icon do not move.
- **Import Export** watches one hand-off folder (proposed `Downloads\DPStudio`) and offers to bring the newest export into the drawing.
- Alternative 1 — show the Studio in a palette *inside* AutoCAD using WebView2 instead of a separate browser. Nicer, but more build work; do it later if the browser hop annoys people.
- Alternative 2 — the Studio writes an AutoCAD script (`.scr`) rather than STEP, which runs in every product with no import step (already on the CADTools roadmap).
- **Not verified:** STEP import behaviour differs by product and release — test `IMPORT` of a Studio STEP file in all five before promising it.
- **Limit:** a Studio that is a plain HTML file can be copied and opened by anyone. The sign-in handshake protects the ribbon, not a loose HTML file. If Studios need protecting too, host them behind Microsoft sign-in (e.g. SharePoint page or Azure Static Web App with Entra login) and link to that URL.

## 4. User custom tools file

**`DP_UserTools.json`** in `%APPDATA%\DesignProcess\CADTools\` — owned by the user, never overwritten by an update. Edited through the *DP Custom Tools* palette (Manage…), or by hand.

```json
{
  "schema": 1,
  "folders": ["%USERPROFILE%\\Documents\\DPTools"],
  "autoload": ["mytools.lsp", "*.fas"],
  "macros": [
    { "label": "ZX Save",       "alias": "ZXS", "macro": "^C^C_zoom _e _qsave" },
    { "label": "Wipeout Frame", "alias": "WF",  "lisp": "(c:wf)", "needs": "mytools.lsp" }
  ]
}
```

(The schema number lives inside the file so its name and location stay fixed.)

Load order, every drawing: **1 Company** (locked, auto-updated) → **2 Project** (`DP_ProjectTools.json` in the project's CAD folder, shared by the team) → **3 User**.

Rules:
- User files load only after sign-in succeeds.
- A user file may not redefine a company command; it is skipped and reported in the Load Log (mocked in the palette).
- One bad file does not stop the rest; errors go to the Load Log, not a pop-up.
- The nominated folders are added to AutoCAD's trusted paths by the loader so `SECURELOAD` does not prompt **[K]**. This means anything dropped in that folder runs — the folder must be the user's own, not a shared drive anyone can write to.

## 5. Where files live

**Repo (`Wombatchops/CADTools`)**

```
CADTools_vN.html                 existing HTML tool (unchanged)
ribbon/
  src/DP.Loader/                 small loader, multi-target net48 / net8 / net10
  src/DP.Core/                   ribbon builder, sign-in, updater, palettes
  lisp/                          company LISP
  config/ribbon_v1.json          tabs, panels, buttons, products, status
  content/  blocks/ templates/ icons/{dark,light}/{16,32}/
  studios/                       HTML Studios, or just their URLs
  bundle/PackageContents.xml
  src/DP.Setup/                  single-file installer (DPRibbonSetup.exe)
  build.sh                       builds the installer into dist/
.github/workflows/release.yml    build + package + publish on a version tag
docs/DP_Ribbon_Plan_v1.md        this file
```

**Each PC (per user — no admin rights needed)**

```
%APPDATA%\Autodesk\ApplicationPlugins\DesignProcess.bundle\
    PackageContents.xml
    Contents\net48\  net8\  net10\  → DP.Loader.dll        rarely changes

%LOCALAPPDATA%\DesignProcess\CADTools\
    current.json                   active version + channel
    versions\1.0.0\  core\ lisp\ config\ content\ studios\
    versions\1.1.0\  …             new version sits beside the old one
    cache\                         sign-in cache, offline ticket (encrypted to the Windows user)
    logs\

%APPDATA%\DesignProcess\CADTools\  user-owned, survives updates
    DP_UserTools.json
    settings.json
```

## 6. Team deployment and automatic updates

**Install and update (for now): one file, `DPRibbonSetup_vX.Y.Z.exe`.** Double-click it; it installs or replaces the bundle in the user's `ApplicationPlugins` folder. No admin rights, nothing else to copy. A newer exe run over an older install is the update. Built by `ribbon/build.sh` and by GitHub Actions on every push.
- It is **not code-signed yet**, so Windows SmartScreen will warn "unrecognised app" on first run (More info → Run anyway). A code-signing certificate removes that; decide before rolling out beyond the pilot.
- Alternative 1 — push the same exe with Intune using `/quiet`, so nobody clicks anything.
- Alternative 2 — background self-update from the release channel (below), so the exe is only ever run once per PC. This is still the target for Phase 3.

**Cleaning out existing AutoCAD customisation (optional, `/clean`)**

| Item | Default run | With `/clean` |
|---|---|---|
| `acad.lsp`, `acaddoc.lsp`, `acad.rx` under the user's Autodesk folders | reported | backed up, removed |
| APPLOAD Startup Suite entries (registry, per profile) | reported | exported to `.reg`, removed |
| Other plug-in bundles in the **user's** `ApplicationPlugins` folder | reported | backed up, removed |
| Main / partial / enterprise CUIx menus | reported | **not touched** |
| Support paths, trusted paths | reported | **not touched** |
| Plug-ins installed for all users (`ProgramData`, needs admin) | reported | **not touched** |
| Autodesk's own `acad20xx.lsp` / `acad20xxdoc.lsp` | ignored | never touched |

- Every run writes a report of what it found. `/scan` writes the report and changes nothing — run this on two or three real PCs first.
- `/clean` asks for confirmation with the list, and moves everything to a dated backup folder with an undo note.
- **Caution:** "other plug-in bundles" can include things people rely on (vendor add-ins, Autodesk Desktop Connector extras). Review the scan reports before turning `/clean` on for the team.
- The installer itself never edits CUIx menus or support paths: rewriting them blind can leave AutoCAD with no ribbon. Those are handled by the DP profile below.

**Clean DP profile (optional, `/profile` or the `DPPROFILE` command)**

- AutoCAD keeps support paths, trusted paths, the enterprise menu and the Startup Suite in a *profile*. The loader copies whatever profile is in use to **`DP - <original name>`**, switches to the copy, and strips the copy. **The original profile is never edited**, so undo is just switching back (`DPPROFILEUNDO`, or Options → Profiles).
- Stripped from the copy: support and trusted paths that are not inside an Autodesk or Design Process folder; the enterprise menu; Startup Suite entries. A dated list of what was removed is written each time.
- Not stripped: the main CUIx. A user who has edited their main menu keeps those edits. Replacing it with the factory menu is possible but differs per product — a later step if needed.
- One twin per product, not one shared profile: Civil 3D, Plant 3D, MEP and Advance Steel start with their own profile, which carries settings they need **[K]**.
- With `/profile`, the switch happens at every AutoCAD start, because the verticals' desktop shortcuts name their own profile and would otherwise undo it **[K]**. Without it, nothing changes until someone types `DPPROFILE`.
- **Not verified:** that switching profile during start-up is clean in every product; that the copy keeps everything a vertical needs. Spike test T9.
- Full strip-out = `DPRibbonSetup.exe /clean /profile`.
- The registry and folder locations the scan uses are from memory, **not verified** on a real PC.

**Updates (every AutoCAD start, in the background):**

1. Loader signs in (section 7) and reads `manifest.json` for the user's channel.
2. If newer: download the package, check its SHA-256 and signature, unpack to `versions\<new>\`.
3. LISP, blocks, config → switched over straight away ("Reload tools"). Core DLL → next AutoCAD start, because a loaded DLL cannot be swapped **[K]**.
4. If the new version fails to load, the loader falls back to the previous folder.

- Channels: `stable` (everyone) and `beta` (one or two pilot users). Rollback = point the manifest back.
- `minVersion` in the manifest forces old copies to update before they run.
- Release = push a tag `ribbon-v1.1.0`; GitHub Actions builds, packages, signs and publishes. No manual copying.

**Where the release channel lives**

| Option | For | Against |
|---|---|---|
| **SharePoint document library, read via Microsoft Graph** (recommended) | Uses the M365 you already pay for; access is controlled by the same sign-in and a SharePoint group; you can see the files | GitHub Actions needs an app credential to upload; Graph permission needs admin consent |
| Azure Blob Storage with Entra access | Cleanest for automation, cheap | Needs an Azure subscription with billing **[A — I do not know if DP has one]** |
| GitHub Releases on the private repo | No extra hosting | Every user would need a GitHub account or a shared token on each PC — I advise against it |

A OneDrive-synced folder is fine for blocks and templates but **not** for DLLs or as the update mechanism: sync lag, placeholder files and locked files cause random failures **[K]**.

## 7. Microsoft sign-in handshake

**How it works**

1. Register one app in DP's Microsoft Entra ID (Azure AD), **single-tenant**, public client, "assignment required", assigned to a group e.g. `DP-CADTools-Users`.
2. At start-up the loader asks Windows for a token using MSAL.NET with the Windows account broker (WAM). On a PC signed in to Windows with the DP work account this is **silent** **[V — Microsoft Learn]**; otherwise a Microsoft sign-in window appears once.
3. The loader accepts the token only if: tenant ID = DP's tenant **and** username ends `@designprocess.net.au` **and** the user is in the group.
4. Microsoft will not issue or refresh a token for a disabled, deleted or unassigned account — that is the "active login" check. You never store or see passwords.
5. Offline: after a good check the loader keeps a dated ticket. Proposed **7 days** of offline use, then locked until online.

**What it does and does not protect — straight answer**

| Level | What is done | Stops | Does not stop |
|---|---|---|---|
| 1 Gate | Sign-in check before anything loads | Someone copying the folder and running it casually | Anyone who can read LISP files on disk or patch a DLL |
| **2 Gate + sealed payload (chosen)** | Tools can only be *downloaded* with a valid DP token; local copy is encrypted to that Windows user; LISP is loaded from memory, not left as readable files | A copied folder or stolen laptop profile — it will not decrypt elsewhere; ex-staff after account is disabled + grace period | A current employee deliberately extracting code while signed in; a skilled attacker with a debugger |
| 3 Server-side | Valuable calculations run in an Azure Function that checks the token on every call | Extraction of that logic altogether | Needs internet for those tools; more to build and run |

No client-side scheme is unbreakable. Level 2 meets what you described ("if the tools are taken they will not work"). Level 3 is only worth it for specific high-value calculations.

**Things to know**
- A disabled account stops working at the next token refresh (typically within about an hour online **[K — depends on tenant settings]**), or at the end of the offline grace period.
- Guests / contractors without a `@designprocess.net.au` mailbox fail the domain rule by design. If contractors need the tools, give them a DP account or relax the rule to "tenant + group".
- Risk to prove early: MSAL's DLLs loading inside AutoCAD alongside Autodesk's own libraries, especially on .NET Framework (2024 and older). Fallback: do the sign-in in a tiny separate `DPSignIn.exe` that the loader calls.
- Needs an Entra admin for the app registration and consent (about 30 minutes).

### 7a. Second check: the Autodesk account

Goal: tools run only if the user has an active Microsoft login **and** is running AutoCAD on a seat Design Process assigned.

What is possible:
- AutoCAD already refuses to start for a signed-in Autodesk user with no seat. So if DP un-assigns someone, they cannot run AutoCAD **under their DP Autodesk ID** at all.
- The loader can read which Autodesk account is signed in to AutoCAD: system variable `ONLINEUSERID` (a numeric Autodesk user ID **[V — one source]**) and `ONLINEUSERNAME` **[K]**. Whether either returns the email address is **not verified** — spike test T5 records exactly what they return.
- So the check is a **binding**: the first time a user passes the Microsoft sign-in, the loader records their Autodesk user ID against their Microsoft account (stored with the release channel, not on the PC). From then on the tools run only when both match. Someone running AutoCAD under a personal or other-company Autodesk ID fails the check.

What is not possible (as far as I can find):
- Asking Autodesk "did Design Process assign this seat?" from inside AutoCAD. I found no documented API for that. **Gap:** if another company assigned a seat to the same `@designprocess.net.au` Autodesk ID, the check would still pass. Unlikely, and the person would still need a live DP Microsoft login.

Simplest switch for intermittent staff — recommended alongside the binding:
- The Entra group `DP-CADTools-Users` (section 7 step 1). Remove a person from the group and the tools lock at the next check, while their Microsoft login, email and Teams keep working. One click, no Autodesk dependency.
- Alternative 1 — set up Autodesk single sign-on with Entra ID and user provisioning. Autodesk logins for your domain then go through Microsoft, and one Entra group can drive both. Which Autodesk plan includes SSO is **not verified** — check with your reseller.
- Alternative 2 — a second sign-in inside the tools against Autodesk's own login service (Autodesk Platform Services). Proves the Autodesk email, but adds a second prompt and still does not prove the seat.

## 8. Build order (proposed)

| Phase | Delivers | Proves |
|---|---|---|
| 0 Spike | Bundle + loader + one LISP command + sign-in, in one product per .NET version | Autoloader in all five products; MSAL inside AutoCAD; WAM silent sign-in on a DP laptop |
| 1 Ribbon | JSON-driven ribbon, dark/light icons, product detection, Design Process panel | Workspace-change rebuild |
| 2 Custom tools | `DP_UserTools.json`, My Tools panel, Custom Tools palette, Load Log | — |
| 3 Updates | GitHub Actions release, manifest, channels, rollback | Update with AutoCAD open |
| 4 Studio links | `studio` buttons, hand-off folder, Import Export | STEP / DXF import per product |
| 5 Sealed payload | Encrypted cache, in-memory LISP load | Level 2 protection |
| 6 Tools | Standard tools, then Studios going native one at a time | — |

## 9. Decisions needed

1. Which AutoCAD releases are in use? (2024 or older adds the .NET Framework build.)
2. Are DP PCs signed in to Windows with the work account (Entra joined / registered)? Decides silent vs prompted sign-in.
3. Does DP have Intune? An Azure subscription?
4. Who is the Microsoft 365 / Entra admin who can register the app?
5. Offline grace: 7 days proposed — shorter for security, longer for site work.
6. ~~Protection level~~ — **Level 2 chosen.**
7. Contractors: DP accounts, or allow guests?
8. Where do Conveyor, Manway and Stockpile Studio live (repo / URL), and what do they export today?
9. Review the tool list in section 3 — add, remove, rename.
10. Code-signing certificate for the installer (removes the Windows warning)?
11. `/clean` and `/profile`: confirm after reviewing `/scan` reports and spike test T9. Should the main CUIx also be reset to factory?
12. Autodesk check: binding + Entra group as proposed, or pursue Autodesk SSO?

## 10. Sources checked

- Autodesk — About Managed .NET Compatibility (AutoCAD 2027): https://help.autodesk.com/cloudhelp/2027/ENU/AutoCAD-Customization/files/GUID-A6C680F2-DE2E-418A-A182-E4884073338A.htm
- Autodesk — AutoCAD 2027 SDK, what plugin developers need to know: https://blog.autodesk.io/autocad-2027-sdk-what-every-plugin-developer-needs-to-know/
- Autodesk — Desktop products 2025/2026 .NET 10 updates: https://blog.autodesk.io/autodesk-desktop-products-2025-2026-net-10-updates/
- Autodesk — PackageContents.xml reference: https://help.autodesk.com/cloudhelp/2025/ENU/AutoCAD-Customization/files/GUID-BC76355D-682B-46ED-B9B7-66C95EEF2BD0.htm
- Autodesk — How to ensure your ribbon runtime items remain visible: https://blog.autodesk.io/how-to-ensure-your-ribbon-runtime-items-remain-visible/
- Microsoft Learn — Using MSAL.NET with Web Account Manager (WAM): https://learn.microsoft.com/en-us/entra/msal/dotnet/acquiring-tokens/desktop-mobile/wam
- CAD Forum — ONLINEUSERID system variable: https://www.cadforum.cz/cadforum_en/variable.asp?cmd=ONLINEUSERID
- Microsoft Learn — Entra SSO integration with Autodesk SSO: https://learn.microsoft.com/en-us/entra/identity/saas-apps/autodesk-sso-tutorial

These were read as search summaries, not page by page. Nothing here has been run in AutoCAD. Not triple-sourced: per-vertical Autoloader behaviour, STEP import per product, token revocation timing — each is a Phase 0 or Phase 4 test.
