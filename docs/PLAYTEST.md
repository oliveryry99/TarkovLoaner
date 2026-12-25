# Playtesting v0.3.0

[Install and play](PLAYING.md) · [Build and run the sandbox](DEVELOPMENT.md) · [Report an issue](https://github.com/oliveryry99/TarkovLoaner/issues)

Use a disposable profile. Start with SPT 5.0.0, VisitAPI 1.4.0 and Tarkov Loaner only. Save a backup before adding other mods. The F12 hunt changes the raid and can cost you equipment.

## What has been checked

| Check | Evidence from the release build |
| --- | --- |
| Build | Server, client, tests, VisitAPI compiler and framework compiled without warnings |
| Account rules | Automated ledger tests passed, including skipped dates, recovery, tier changes, partial kills and a wipe |
| Server integration | Temporary PMC exercised dialogue, cash delivery, debits, persistence, settlement and progression to LL2 |
| Squad generation | The fixture generated all four callsigns, matched weapons, forced a designated coin carrier and resolved casualties |
| Dispatch | The server exposed 68 event definitions. One-shot debug dispatch, Scav exclusion and real-order isolation passed |
| Graphics | The server returned exact image bytes for Kassa, the office and the quest. The coin appeared in the bundle catalog. Unity reloaded and rendered both bundles |

These checks leave client presentation, live combat behavior and long-term balance open for testing.

## Ten-minute smoke test

- [ ] Boot the server and confirm the story pack loads once. Launch the client and locate Tarkov Loaner in F12.
- [ ] Enable **Hunt next PMC raid**. Enter Customs as a PMC with AI enabled. Check that the switch resets after dispatch.
- [ ] Record how long the display stays on DISPATCHED. Watch the distance and bars when the squad approaches. Check whether the red pulse obscures the sight picture.
- [ ] Inspect a downed collector. Check both sleeves for the gold tally patch. Look for clipping through armor, reversed insignia or a patch floating away from an arm.
- [ ] Verify that an unrelated bot has no collector patch. Confirm the HUD clears after the last living collector or on raid exit.
- [ ] Enter another PMC raid without rearming the switch. A debt-free profile should have no second debug team.

## Progression and quest checks

| Test | Expected result |
| --- | --- |
| Compare level 10 with level 11 | Fence offers The Third Copy starting at 11. The yellow waybill banner is visible |
| Visit the Customs freight car | The car is accessible without keys. The paper can be reached between the doors |
| Die before extraction, then revisit | The quest remains incomplete and the item can be recovered on another attempt |
| Extract and hand in | The trader becomes available. Visit shows the office and opens the same loan account as Services |
| Open a pre-existing LL4 profile with an LL1 contract | The limit is ₽5 million at full credit. The old balance and installment are unchanged. Settle it to see LL4 offers |
| Switch to a different trader and back | Only Kassa has a loan panel. Reopening shows the latest balance |
| Sign ₽250,000 at LL1 | Messenger carries the principal. The balance is ₽275,000 across five ₽55,000 installments |
| Try another loan while indebted | The existing debt stays unchanged and no second cash attachment appears |
| Attempt payment without enough rubles | No installment is credited. Compare the money and balance before and after |
| Return on a later UTC date and settle on time | The first qualifying loan reaches LL2. Reopen the profile to check persistence |

## Real collection order

Use normal play dates for the live test. The automated ledger suite covers accelerated dates without changing the system clock.

- [ ] On the fourth observed payment day without paying, confirm three overdue installments and the final warning. On the next observed date, confirm four overdue installments.
- [ ] Start a Scav raid. The real squad must wait for a PMC raid.
- [ ] Kill one collector as the borrower and extract. Record the callsign. The next eligible raid should have only the remaining roles. Repeat with a death after a credited kill.
- [ ] On one contract clear all arrears. On a separate contract eliminate the remaining collectors. Compare the next statements and verify the 48-hour closure only follows the wipe.
- [ ] After reopening, check that only overdue payments were forgiven. At LL1 the new ceiling should be ₽62,500. Clean contracts should restore one quarter at a time, with tier changes applied separately.
- [ ] When a coin drops, inspect it in the stash and on the ground. Record the Fence offer. Check another trader and the flea market. A single raid without a coin is expected.
- [ ] Repeat on Factory or another small location. Record failed spawn requests, delays, conflicts with other bot mods and any squad that never closes the distance.

## Useful evidence

The client log is `BepInEx/LogOutput.log`. Search for `Tarkov Loaner`, `Debug hunt dispatched`, `insignia attached` and `VisitAPI`. Compare the same interval in the SPT server log. Include only short excerpts with account IDs, addresses, usernames, personal paths and tokens removed.

For a visual issue, attach a cropped screenshot with resolution, aspect ratio and UI scale. For a debt issue, include the signed amount, tier, UTC dates actually played, payments and last statement. For a spawn issue, include map, raid side, debug setting, other AI mods and whether the display ever moved beyond DISPATCHED.
