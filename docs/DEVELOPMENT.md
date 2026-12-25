# Building and extending Tarkov Loaner

[Overview](../README.md) · [Player guide](PLAYING.md) · [Verification checklist](PLAYTEST.md)

## Run the loan tests first

The account rules can be tested without SPT, Unity or VisitAPI. Install the .NET 10.0.405 SDK pinned in `global.json`. From the repository root, run these commands in PowerShell 7.

```powershell
dotnet restore .\Tests\Tests.csproj --locked-mode
dotnet run --project .\Tests\Tests.csproj -c Release --no-restore
```

Expect `Loan lifecycle checks passed.` The executable links [the production ledger](../Server/Ledger.cs) directly. [SandboxCheck.cs](../Tests/SandboxCheck.cs) is excluded from this executable and compiled only into the temporary sandbox server assembly.

## Build the complete mod

Use Windows x64, Git, PowerShell 7 and the pinned .NET SDK. Supply a licensed local SPT 5.0.0 development installation matching EFT 1.3.5.1.48982. Keep development installations separate from the game you play.

The build uses the grandparent of the checkout as its workspace. **Keep the checkout at `src/TarkovLoaner`** so the project references and Unity texture paths resolve. The workspace can be on any development drive.

```text
workspace/
  src/TarkovLoaner/           this repository
  references/VisitAPI/        upstream source at the pinned commit
  client-test/BepInEx/        core, interop and plugins/sptushonka
  sandbox/SPT_Runtime/        server, 0Harmony.dll, SPT_Data and user
  Art/                        optional private Unity SDK project
  artifacts/LoanerArt/        two generated bundles or copies from the release
  logs/                       local build and sandbox logs
```

Run the following from the workspace root.

```powershell
git clone https://github.com/oliveryry99/TarkovLoaner.git src/TarkovLoaner
git clone https://github.com/TricolourSky/VisitAPI.git references/VisitAPI
git -C references/VisitAPI checkout --detach 8681f4dab6e9390b7bd8d0a2b75c2ebe9a2a0fd0
```

1. Prepare `client-test` using your own matching client. Start it once to generate BepInEx interop assemblies. Check for `BepInEx/interop/Assembly-CSharp.dll` and `BepInEx/plugins/sptushonka/SPTushonka.Common.dll`.
2. Prepare an isolated `sandbox/SPT_Runtime`. The build reads map IDs from its database and references its Harmony assembly. Keep the sandbox empty of real profiles.
3. Choose one of the bundle workflows below. The build invokes Unity automatically if either bundle is missing.
4. Change directory to `src/TarkovLoaner`, then run `./Build.ps1`. Package restore uses nuget.org and the Tushonka feed mapped in [NuGet.Config](../NuGet.Config). The upstream projects are built with automatic deployment disabled.
5. For an integration run, set the sandbox HTTP configuration to `127.0.0.1` on port `18650`, close the sandbox server and run `./Build.ps1 -TestServer`. This writes mod files to the sandbox. It starts a separate local server and restores the release DLL after the fixture exits.

The two ZIP files appear under `workspace/artifacts`. The small archive expects VisitAPI 1.4.0. The combined one adds the framework's two DLLs and its MIT notice. The build does not install files into the playable game.

### Reuse the release models

Extract the mod-only release ZIP into a temporary folder. Copy the following files into the workspace. Keep their paths below `LoanerArt` exactly as shown.

| File in extracted archive | Destination under `artifacts/LoanerArt/` |
| --- | --- |
| `SPT_Runtime/user/mods/TarkovLoaner/bundles/mods/tarkovloaner/sigil_coin.bundle` | `mods/tarkovloaner/sigil_coin.bundle` |
| `BepInEx/plugins/TarkovLoaner/loaner_patch.bundle` | `loaner_patch.bundle` |

This is sufficient to change dialogue, server logic or client code without installing the editor.

### Rebuild the models

Use a private Unity **6000.5.7f1 (017862109af0)** project at `workspace/Art` with the matching WTT SDK and `PreviewPivot` available. Close the editor before invoking batch mode. Set `$env:LOANER_UNITY_EDITOR` to the full path to `Unity.exe`. Run `./Build.ps1 -RebuildArt` from the checkout.

[Build-Art.ps1](../Build-Art.ps1) copies [LoanerArt.cs](../Artwork/LoanerArt.cs) into the project's editor scripts. It creates a two-sided 42 mm coin with a reeded rim, a box collider and an inventory preview pivot. The curved 85 mm patch has no collider. The editor builds independent Windows bundles, reloads both and renders `coin.png` and `patch.png` in the artifact directory. Inspect the renders for orientation, gold highlights, silhouette and texture alignment. Look in `logs/loaner-art.log` if the editor exits early.

## How the code fits together

| Component | Responsibility |
| --- | --- |
| [Office.cs](../Server/Office.cs) | Register the trader, avatar route, coin and waybill. Install sale restrictions and hooks after load |
| [Ledger.cs](../Server/Ledger.cs) | Calculate credit, installment size, observed dates, arrears, casualties, closure and recovery |
| [Accounts.cs](../Server/Accounts.cs) | Handle account requests and item events, charge rubles, send Messenger receipts, persist state and expose dispatch routes |
| [LoanServices.cs](../Client/LoanServices.cs) and [AccountPanel.cs](../Client/AccountPanel.cs) | Enable the native Services tab for Kassa, show current offers and confirm payments |
| [Collectors.cs](../Server/Collectors.cs) | Arm the next matching bot wave, assign gear and loot, record generated IDs and resolve borrower kills |
| [Plugin.cs](../Client/Plugin.cs) | Wait for the VisitAPI spawner, request a dispatch and monitor living members of that event |
| [HuntDisplay.cs](../Client/HuntDisplay.cs) | Draw the sigil, distance band and twelve proximity segments |
| [ShoulderPatches.cs](../Client/ShoulderPatches.cs) | Orient the patch on each upper arm using the forearm position and the opposite arm. Clean up between worlds |
| [Pack](../Pack) | Quest, forced loot, English locale, dialogue source and media for VisitAPI |

### Stable IDs and account commands

Keep IDs stable across upgrades. Profiles can retain these references after a raid or quest ends.

| ID | Meaning |
| --- | --- |
| `6b40aab70c57ea0000000001` | Trader and dialogue script stem |
| `6b40aab70c57ea0000000002` | Tarkov Sigil Coin |
| `6b40aab70c57ea0000000003` | Yellow waybill |
| `6b40aab70c57ea0000000004` | Retired v0.2 dialogue variable, reserved for old profiles |
| `6b40aab70c57ea0000000005` | The Third Copy |

The compiler turns [Kassa's dialogue](../Pack/scripts/6b40aab70c57ea0000000001.dlg) into native dialogue, locale and media files. Edit the source and rebuild. Each node names `kassa-office.png`. The quest image resolves through the pack's banner route.

VisitAPI's `@services` shortcut opens the same native tab as a direct trader visit. The client reads `/loaner/account` and renders [AccountView](../AccountView.cs). It sends a `LoanerService` item event through the current backend session after confirmation. Commands 1, 2 and 3 pay one, clear arrears and settle respectively. Larger commands must match a current principal offer exactly. The server compares the quote with the live ledger under the profile lock before applying a debit or payout. The revision changes at signing and after each payment to reject repeated confirmations.

The profile extension key is `tarkovLoaner`. A profile lock protects each edit. The ledger stores contract amounts, payment counts, observed dates, prior lateness, clean loan count, credit quarters, closure time, surviving roles and the designated coin carrier. Computed values are derived on read. Each new observed date advances the counter by at most one. Arrears exclude the still-open payment window.

### Raid lifecycle and integration limits

1. Starting a local raid clears the previous ticket. A PMC raid can prepare the surviving roles. A Scav raid cannot receive a ticket.
2. The client waits for the VisitAPI spawner. It calls `/loaner/dispatch` or `/loaner/debug/dispatch`. The server arms a one-use ticket for 45 seconds when the count is positive.
3. The client fires `loaner-{lowercase location ID}-{survivor count}`. The build generates four counts for 17 location entries. Factory, Labyrinth and Laboratory variants use a 28–65 m request range. Other entries use 75–145 m. These are spawn requests, not guarantees.
4. The server assigns the ticket to the first matching Black Division generation request during that window. A competing mod requesting the same role in that interval can interfere. The client filters living bots by VisitAPI event ID and refreshes proximity every half second.
5. Post-raid victim IDs are matched to the generated squad. The role bits are Klin 1, Shov 2, Igla 4 and Sled 8. A full team is 15. Debug dispatches are discarded during settlement.
6. Matching deaths clear bits. A full wipe forgives arrears, sets credit to one quarter and writes a 48-hour UTC closure. No real contract is settled by a debug raid.

VisitAPI 1.4.0 exposes the needed event operations on an internal managed type. The client binds delegates from the already loaded framework. Recheck `ReadySpawner`, `Fire`, `EntryOf` and `Find` against the actual dependency before upgrading. Recheck the server Harmony targets against the exact SPT build as well.

## Credits and distribution

Tarkov Loaner is an unofficial project by [oliveryry99](https://github.com/oliveryry99). It includes original dialogue and mechanics, image-generated artwork based on the project's tally emblem, and procedural Unity geometry. The proof sheet shows the design direction. The individual coin and patch previews are Unity renders.

[VisitAPI](https://github.com/TricolourSky/VisitAPI/tree/8681f4dab6e9390b7bd8d0a2b75c2ebe9a2a0fd0) is by TricolourSky. Its [MIT notice](https://github.com/TricolourSky/VisitAPI/blob/8681f4dab6e9390b7bd8d0a2b75c2ebe9a2a0fd0/LICENSE) accompanies the combined archive. That license applies to VisitAPI. No separate open-source license has been selected for Tarkov Loaner.

The repository excludes game assemblies, extracted game assets, SDK projects, test profiles, credentials and logs. Item and bot templates are resolved from the player's own installation at runtime.
