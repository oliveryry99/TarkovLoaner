# Tarkov Loaner

**A new trader, a debt that follows you into raids, and four collectors who know where to look.**

[Download v0.2.0 WIP](https://github.com/oliveryry99/TarkovLoaner/releases/tag/v0.2.0) · [Player guide](docs/PLAYING.md) · [Developer guide](docs/DEVELOPMENT.md) · [Playtest checklist](docs/PLAYTEST.md) · [Report an issue](https://github.com/oliveryry99/TarkovLoaner/issues)

![Six-piece concept sheet showing Kassa, the private office, Sigil Coin, collector insignia, yellow waybill and hunting alert](docs/images/art-direction.png)

*Art direction preview. The HUD and sleeve in this image are mockups. Unity renders of the two finished models appear below.*

## The woman behind the third copy

Irina “Kassa” Volkova used to run freight payroll. Now she keeps the books for an underground organization that moves people and launders money through Tarkov's trade routes. The drivers keep one copy of every waybill. The warehouse keeps another. At PMC level 11, Fence asks you to find the third.

Bring it back and Kassa will take your calls. She has one service. She lends rubles to people who need to get back on their feet. A clean payment record earns better terms. Four overdue installments send **Klin, Shov, Igla and Sled** after you.

## First playtest

| Requirement | Version |
| --- | --- |
| SPT | 5.0.0 |
| EFT build used for testing | 1.3.5.1.48982 |
| [VisitAPI Framework](https://sp-mod.com/mod/2788/visitapi-framework) | 1.4.0, server and client |
| Content | English, single-player, WIP |

**Use a test profile or back up your profile first.** This mod adds persistent IDs and saves debt to the profile. Use the release ZIP files below. GitHub's automatic source archives require a build.

| Your setup | Download |
| --- | --- |
| I need VisitAPI too | [TarkovLoaner-0.2.0-WithVisitAPI.zip](https://github.com/oliveryry99/TarkovLoaner/releases/download/v0.2.0/TarkovLoaner-0.2.0-WithVisitAPI.zip) |
| I already have VisitAPI 1.4.0 | [TarkovLoaner-0.2.0.zip](https://github.com/oliveryry99/TarkovLoaner/releases/download/v0.2.0/TarkovLoaner-0.2.0.zip) |

1. Close SPT and the game. Extract **one** archive beside `EscapeFromTarkov.exe`, merging `BepInEx` and `SPT_Runtime`.
2. Start the server, check for the VisitAPI story load message and launch the game.
3. Accept **The Third Copy** from Fence at level 11. The open freight car on the boiler side of Customs needs no key.
4. Hand in the yellow waybill. In the v0.3.0 development build, use **Services** to review your credit, borrow or pay. The v0.2.0 public playtest uses Visit dialogue and Messenger.

**Want to test the squad first?** Enable **F12 → Tarkov Loaner → Debug → Hunt next PMC raid** and enter Customs as a PMC with AI enabled. No quest or debt is required. This is a live raid with normal gear loss.

## What happens if you borrow?

- Start at ₽250,000 with a 10% flat fee. Reach ₽5,000,000 at 4% through six qualifying contracts.
- Repay in five installments. Only UTC dates on which the account is checked advance the schedule. Offline dates are skipped.
- Leave four payments overdue and the next eligible PMC raid brings the collectors. The red sigil tracks the nearest living member. Partial kills carry forward.
- Pay all arrears to call them off, or eliminate the whole squad. A wipe cancels overdue installments, pauses remaining payments for 48 hours and cuts your borrowing power to 25% of the tier ceiling.
- Search their equipment for a black-and-gold Sigil Coin. A quarter of contracts designate one carrier. Fence is its only buyer.

[Read the payment examples, loyalty rules and recovery guide](docs/PLAYING.md#how-the-clock-works)

## The broken circle

| Tarkov Sigil Coin | Collector shoulder patch |
| --- | --- |
| ![Unity preview of the coin with four raised gold tallies](docs/images/coin.png) | ![Unity preview of the circular embroidered black and gold insignia](docs/images/patch.png) |

The four tallies appear on the coin, the collectors' sleeves and the hunting alert. [Kassa's portrait](Artwork/kassa.png), [the office](Pack/images/dialogue/kassa-office.png) and [the quest banner](Pack/images/banners/third-copy.png) are included in the source.

## What still needs testing

The ledger, server transactions, collector generation, served images and bundle registration have automated checks. The models have been reloaded and rendered in Unity. In-game patch alignment, HUD readability, quest pickup placement and balance across maps still need playtester feedback.

The four roles use native Black Division combat AI with custom equipment and VisitAPI pursuit. Spawn placement depends on suitable concealed positions. Custom squad tactics and medic healing are outside this build.

[Run a playtest](docs/PLAYTEST.md) · [Build from source](docs/DEVELOPMENT.md) · [Credits and distribution](docs/DEVELOPMENT.md#credits-and-distribution)
