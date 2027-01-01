# DP ribbon spike — quick start v1

One walk-through for installing and trying spike **v0.2.0**. Full test sheet: [`DP_Ribbon_Spike_v2.md`](DP_Ribbon_Spike_v2.md). Plan: [`DP_Ribbon_Plan_v3.md`](DP_Ribbon_Plan_v3.md).

**Read first**
- This has compiled and packaged cleanly, but has **never been run in AutoCAD or on Windows**. Expect faults — finding them is the purpose.
- What you will see is a test tab with four plain text buttons, not the ribbon in the mockups.
- Use one test PC first. Parts A and B change nothing outside the Design Process folders. Part D is the only part that alters AutoCAD settings, and it is optional.
- Works with AutoCAD 2021 or newer (and the matching Advance Steel, MEP, Plant 3D, Civil 3D).

---

## Part A — install and first look (about 15 minutes, no Microsoft set-up)

**A1. Download**
1. Sign in to GitHub and open https://github.com/Wombatchops/CADTools/actions/runs/53045579465
2. Under **Artifacts**, download `DPRibbonSetup`. It arrives as a zip.
3. Extract the zip. Inside is `DPRibbonSetup_v0.2.0.exe`.

If the artifact has expired, open the repo's **Actions** tab → "Ribbon spike build" → latest run.

**A2. Install**
1. Close every AutoCAD window.
2. Double-click `DPRibbonSetup_v0.2.0.exe`.
3. Windows will warn "Windows protected your PC" because the file is not code-signed yet. Click **More info → Run anyway**.
4. Expect a message: *Design Process ribbon v0.2.0 installed. Start AutoCAD and type DPSPIKE.* It may also say existing customisation was found and left alone — that is only a report.

It installs to `%APPDATA%\Autodesk\ApplicationPlugins\DesignProcess.bundle`. No admin rights needed.

**A3. Start AutoCAD and open a drawing**

If AutoCAD asks whether to load `DP.Loader.dll`, choose **Always Load**. (I do not expect a prompt from this folder, but have not verified it.)

**A4. Run the report**

Type `DPSPIKE` and press Enter. Press F2 to see the full text. Copy it and keep it — it is the main thing to send back.

Expected lines include:
- `.NET runtime` — .NET Framework 4.8 (2021–2024), .NET 8 (2025/2026) or .NET 10 (2027)
- `Product (guess)` — should name the product you are in
- `Autodesk ID` — whatever AutoCAD reports for your Autodesk login
- `Microsoft : not-configured` — correct at this stage
- `Tools unlocked: True` — correct at this stage (sign-in is not enforced yet)

**A5. Check the ribbon tab**
1. Look for a **Design Process** tab at the right-hand end of the ribbon, beside the normal tabs. Your workspace and its tabs should be unchanged.
2. Click **DP Hello**. Expect: *DP spike: company LISP loaded from disk - OK.*
3. Switch workspace (gear icon, bottom right) and switch back. The tab should return.
4. Open a second drawing and type `DPHELLO`. It should work there too.

**A6. Sealed LISP test**
1. Type `DPSEALTEST`. Expect a message that a sealed file was written.
2. Type `DPSEALED`. Expect: *DP spike: sealed LISP decrypted in memory and loaded - OK.*

**A7. Repeat A3–A6 in each product** you have: AutoCAD, Advance Steel, MEP, Plant 3D, Civil 3D. Save the `DPSPIKE` text from each.

**If `DPSPIKE` is "Unknown command"**
- Check the folder in A2 exists and contains `PackageContents.xml`.
- Type `APPAUTOLOAD` — it should be 14.
- Type `NETLOAD` and pick `DesignProcess.bundle\Contents\net8\DP.Loader.dll` (`net48` for 2021–2024, `net10` for 2027). Note any error text and send it to me.

---

## Part B — see what is already customised on the PC (2 minutes, changes nothing)

1. Open the folder holding the exe, click the address bar, type `cmd`, press Enter.
2. Run:

```bash
DPRibbonSetup_v0.2.0.exe /scan
```

3. It shows where the report was saved (`%LOCALAPPDATA%\DesignProcess\CADTools\ExistingCustomisation_<date>.txt`). Open it and check it matches what you know is on that PC.

Do this on two or three PCs before ever using `/clean`.

---

## Part C — Microsoft sign-in (needs your Microsoft 365 admin, about 30 minutes)

Menu names are from general knowledge of the Entra admin centre and may differ slightly.

**C1. Register the app (once, for the whole company)**
1. Entra admin centre → **App registrations → New registration**. Name: `DP CAD Tools`. Choose **Accounts in this organisational directory only**. Register.
2. On the Overview page, copy the **Application (client) ID** and **Directory (tenant) ID**.
3. **Authentication → Add a platform → Mobile and desktop applications**. Add this custom redirect URI, with your client ID in place of the brackets:
   `ms-appx-web://microsoft.aad.brokerplugin/<client ID>`
4. **API permissions** → confirm `User.Read` (delegated) → **Grant admin consent**.
5. **Enterprise applications → DP CAD Tools → Properties → Assignment required = Yes**.
6. Same app → **Users and groups** → add a group, e.g. `DP-CADTools-Users`, and put yourself in it.

**C2. Tell the test PC the two IDs**

Create the folder `%APPDATA%\DesignProcess\CADTools` and in it a text file named `dp.auth.json`:

```json
{ "tenantId": "<Directory (tenant) ID>", "clientId": "<Application (client) ID>",
  "domain": "designprocess.net.au", "enforce": false }
```

These IDs are identifiers, not passwords. There is no secret anywhere in this set-up.

**C3. Test sign-in**
1. Restart AutoCAD, open a drawing.
2. Expect on the command line: *DP: Signed in as first.lastname@designprocess.net.au.* with no prompt, if the PC is signed in to Windows with the work account.
3. If it says *Sign in needed*, type `DPSIGNIN` and complete the Microsoft window.
4. Run `DPSPIKE` and save the text.

**C4. Test the lock**
1. Change `"enforce": false` to `"enforce": true` in `dp.auth.json`. Restart AutoCAD.
2. Signed in and in the group: everything works as before.
3. Remove yourself from the group (or try a colleague who is not in it). Restart AutoCAD. Expect the **DP Hello** and **Seal Test** buttons greyed out, `DPHELLO` unknown, and a message that tools are locked. Group changes can take some minutes to apply.
4. Put yourself back in the group when done.

---

## Part D — clean DP profile (optional; this part changes AutoCAD settings)

Try it by hand first, on one PC.

1. In AutoCAD type `DPPROFILE`. It copies your current profile to `DP - <name>`, switches to the copy and strips the copy. Your original profile is not edited.
2. Read the list it saved (`%LOCALAPPDATA%\DesignProcess\CADTools\ProfileStrip_<date>.txt`).
3. Restart AutoCAD and check normal work still behaves: templates, tool palettes, plotting, and in a vertical its own features.
4. To go back: type `DPPROFILEUNDO`, or Options → Profiles → pick your old profile → Set Current.

Only after that works, the automatic versions:

```bash
DPRibbonSetup_v0.2.0.exe /profile
```

AutoCAD then switches to the DP profile at every start. Turn it off with:

```bash
DPRibbonSetup_v0.2.0.exe /noprofile
```

Full strip-out (also backs up and removes start-up LISP files, Startup Suite entries and **other plug-ins** — it lists them and asks first):

```bash
DPRibbonSetup_v0.2.0.exe /clean /profile
```

Do not run `/clean` until the Part B reports have been reviewed. Backups go to `%LOCALAPPDATA%\DesignProcess\CADTools\backup_<date>` with an undo note.

---

## Part E — remove everything

```bash
DPRibbonSetup_v0.2.0.exe /uninstall
```

Then, if wanted:
- delete `%LOCALAPPDATA%\DesignProcess` and `%APPDATA%\DesignProcess`;
- in AutoCAD, Options → Profiles, set your old profile current and delete any `DP - …` profiles.

---

## What to send back

For each product tested:
1. The `DPSPIKE` text.
2. The log file `%LOCALAPPDATA%\DesignProcess\CADTools\logs\loader.log`.
3. For anything that failed: the step number here, and the exact error text or a screenshot.
4. The Part B scan reports. Check them first for anything you would not want pasted into a chat (they list folder paths and user names).

## Commands in the spike

| Command | Does |
|---|---|
| `DPSPIKE` | Prints the report |
| `DPHELLO` | Test command from the company LISP file |
| `DPSIGNIN` | Microsoft sign-in, with a prompt if needed |
| `DPSEALTEST` then `DPSEALED` | Encrypted-LISP test |
| `DPPROFILE` / `DPPROFILEUNDO` | Create and switch to the clean DP profile / switch back |
