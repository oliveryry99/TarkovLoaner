# Tarkov Loaner · Player guide

**v0.3.0 · Work in progress · SPT 5.0.0 · VisitAPI 1.4.0 · English**

[Project](https://github.com/oliveryry99/TarkovLoaner) · [Downloads](https://github.com/oliveryry99/TarkovLoaner/releases) · [Report a problem](https://github.com/oliveryry99/TarkovLoaner/issues)

## Before your first visit

Close the game and server. Back up your entire profile outside the game directory or use a disposable profile. The mod saves custom trader, item and quest IDs alongside the loan balance. Removing the files alone can leave a profile referring to missing content.

1. Check your versions. This build targets **SPT 5.0.0** and EFT **1.3.5.1.48982**. There is no 4.x build.
2. Choose **one** release archive. Use `TarkovLoaner-0.3.0-WithVisitAPI.zip` for a new setup. Use `TarkovLoaner-0.3.0.zip` if the VisitAPI 1.4.0 client and server are already installed. Avoid duplicate copies of either DLL.
3. Extract into the game root beside `EscapeFromTarkov.exe`. Merge the two top-level folders. Leave unrelated mods and other VisitAPI packs in place.
4. Start the server. Check for TarkovLoaner 0.3.0, VisitAPI 1.4.0 and the VisitAPI story load message. Launch the game and check that Tarkov Loaner appears in F12.

The installed mod has three parts.

```text
BepInEx/plugins/TarkovLoaner/
  TarkovLoaner.Client.dll   hunt.png   loaner_patch.bundle
SPT_Runtime/user/mods/TarkovLoaner/
  TarkovLoaner.dll   kassa.png   bundles.json   README.md
  bundles/mods/tarkovloaner/sigil_coin.bundle
SPT_Runtime/user/mods/VisitAPI-Server/packs/TarkovLoaner/
  pack.json   dialogue/   images/   locales/   loot/
  media/      quests/     screens/   scripts/  spawns/
```

For rollback, close the game and server. Restore the previous mod files, including the VisitAPI pack, and the matching pre-installation profile backup. Keep VisitAPI if another pack depends on it.

## The Third Copy

Fence has a job at **PMC level 11**. A freight bill has three copies. The driver keeps the white sheet. The warehouse keeps the pink one. Fence wants the yellow one, still folded.

1. Accept **The Third Copy** from Fence.
2. Go to Customs. On the boiler side, look for the open freight car with a mattress at one end. Players familiar with Chemical – Part 1 will recognize it. No key or other quest is required.
3. Check the middle of the floor between the doors. Take the yellow waybill, extract and hand it to Fence.
4. Open **Tarkov Loaner → Services**. The Visit conversation also has an **Open my loan account** shortcut. Her shop has no stock.

## A contract with Kassa

Services shows your effective tier, fee for new contracts, credit limit, available amount, balance, installments and arrears. Kassa honors the higher of her in-game loyalty and the tier you earned from clean contracts. A credit penalty still applies. Existing loans retain their signed installment amounts. You can have one contract at a time, so available credit stays at zero until settlement and the end of any lockout.

Choose an offered amount and check the five payments and total before signing. To pay, choose **Pay one**, **Clear overdue** or **Settle balance** and confirm the debit. The tab combines actions that would charge the same amount. **Due through today** includes overdue installments. Never add the two figures together.

**The debt starts when you sign.** Collect the money from Kassa's message within 30 days. Waiting to collect the attachment does not delay repayment.

| Tier | Clean loans completed | Principal choices in ₽ at full credit | Flat fee | Total at maximum | Each of five payments |
| --- | ---: | --- | ---: | ---: | ---: |
| LL1 | 0 | 62,500 · 125,000 · 187,500 · 250,000 | 10% | 275,000 | 55,000 |
| LL2 | 1 | 187,500 · 375,000 · 562,500 · 750,000 | 8% | 810,000 | 162,000 |
| LL3 | 3 | 500,000 · 1,000,000 · 1,500,000 · 2,000,000 | 6% | 2,120,000 | 424,000 |
| LL4 | 6 | 1,250,000 · 2,500,000 · 3,750,000 · 5,000,000 | 4% | 5,200,000 | 1,040,000 |

Interest is charged once. Early settlement pays the same total. Payments apply oldest first. Keep enough rubles in the stash and check the receipt before leaving. Carried rubles may also be used.

To earn a clean loan, borrow at least half of your current personal limit, reach the first due day and finish the contract without ever going overdue. Signing and settling on the same day earns no progress. Catching up stops the hunt but a late contract stays ineligible for progression.

## How the clock works

A payment window advances once per **observed UTC date**. Logging in, using Kassa's account services or starting a raid can advance it. Several raids on one date still count once. A Scav raid can advance the date but never receives a collection squad. A date on which you stay offline adds nothing.

An installment becomes overdue when the next observed date closes its payment window. Suppose you borrow ₽250,000 and make no payments.

| Observed day | What happens | Overdue |
| --- | --- | ---: |
| Sign | Claim ₽250,000 from Messenger | ₽0 |
| First date back, even after a week away | First ₽55,000 due | ₽0 |
| Second date back | Second installment due | ₽55,000 |
| Third date back | Third installment due | ₽110,000 |
| Fourth date back | Final warning, fourth installment due | ₽165,000 |
| Fifth date back | Collection order active, fifth installment due | ₽220,000 |

At this point, clearing ₽220,000 before the next PMC raid cancels the current order. The last ₽55,000 is still due. Paying just one installment leaves the existing order active until **all** arrears are clear.

## The collection team

| Callsign | Role | Primary equipment |
| --- | --- | --- |
| Klin | Assaulter | M60, one-in-three chance of an FN40GL secondary |
| Shov | Medic | HK416 and an extra stimulant |
| Igla | Marksman | SR-25 |
| Sled | Recon | MP7 |

VisitAPI dispatches the remaining collectors to hunt the borrower in a supported PMC raid. They run on native Black Division combat AI at impossible difficulty. The roles affect equipment. The medic does not have a custom teammate-healing routine. Other combat and terrain can interrupt pursuit.

Watch the red sigil near the top of the screen. **DISPATCHED** means a wave was requested. Once collectors are present the distance is measured to the closest living member. The twelve bars fill and the sigil pulses faster as the distance shrinks. **DISTANT** is beyond 150 m, **CONTACT** is at or inside 50 m. Between those thresholds the display says **CLOSING** when the nearest distance decreases and **NEARBY** otherwise.

### When the raid ends

- Extracting or dying leaves the order active against any surviving roles. Only kills credited to the borrower and matched to the generated collector IDs count. Other bots killing a collector cannot settle your account.
- Kill all four across one or more raids and Kassa erases only the installments already overdue. She shuts the office for **48 real hours**. Payments pause during closure. If a payment remains, check the statement when the office reopens.
- A wipe cuts borrowing power to **25% of your tier ceiling**. Each new qualifying contract restores 25 percentage points, up to 100%. Loyalty and credit percentage are separate. A clean loan may improve both.
- The squad has a **25% chance per contract** to have one Sigil Coin carrier. Check pockets, rig and backpack. Only Fence buys the coin. His modifiers affect the quote. The flea market is disabled for the coin.

## Try a hunt immediately

From the main menu, open **F12 → Tarkov Loaner → Debug → Hunt next PMC raid**. Enable it and enter Customs as a PMC with AI enabled. You can do this before reaching level 11. A Scav run leaves the switch armed. Uncheck it to cancel.

The switch resets on dispatch. VisitAPI must still find a concealed spawn point. A test substitutes a fresh team for that raid and rolls its own coin chance. Test kills do not change the real order, loyalty or credit. **Normal death, equipment loss, loot and repayment dates still apply.** An outstanding real hunt resumes on a later PMC raid.

## Troubleshooting

| What you see | First check |
| --- | --- |
| No quest | PMC level, Fence, pack folder name and server story-load message |
| No Visit option | Waybill hand-in, quest completion and both VisitAPI components |
| Blank office or old banner | The pack's images, media and dialogue directories must come from the same release |
| No cash in stash | Open Kassa's message and claim the attachment. Check for a refusal or expiry |
| Hunt warning stays on DISPATCHED | Check AI settings, concealed spawn availability and VisitAPI spawn logs. Try another PMC raid |
| Missing shoulder insignia | Check `loaner_patch.bundle` next to the client DLL and search the debug raid log for `insignia attached` |
| Missing coin model | Verify the server bundle file and `bundles.json`. A squad without a coin is normal |
| Hunt repeats after a kill | Check the remaining roles and whether the borrower received kill credit |

When reporting a problem, include the map, PMC or Scav, mod versions, debug setting, expected result and a short log excerpt. Remove account IDs, personal paths, addresses and tokens. Keep full profiles and unredacted logs private.
