# Permanent development standards

Use Visual Studio Community, C#, WPF, XAML, .NET 10 LTS and Git. Keep one solution with a WPF application and a test project. Use simple MVVM with no extra application framework. XAML defines presentation; view models coordinate commands and navigation; services own I/O; gameplay and simulation own rules; database code owns Access operations. Keep views modular and use shared resources.

The master editor template is `System/PWRDefault.mdb`. The Editor's Create Database action opens a modal name prompt and creates `Database/<Name>/Intros/`, `Database/<Name>/SaveGames/` and `Database/<Name>/PWRDefault.mdb` by copying the template. Stage and publish the entire new database folder; never overwrite or merge an existing folder. Per-database saves are excluded from Git and deployment. Never edit the master template. The selected Default Database copy is the starting world, editable only through the editor workflow. Database creation is distinct from New Game. The Save Database is the active world, history and generated information. New Game must create a distinct save from the approved save structure and populate it using an approved mapping. Never mutate the default during gameplay. Do not assume the two schemas are equal. Preserve existing MDB structures. No migrations, table creation, column renames, or gameplay rules without explicit approval.

Keep daily processing, company management, worker development, contracts, finances, booking, show processing, AI, news and email within their respective future modules. Do not invent implementations or placeholders that simulate real results.

Use parameterized positional OleDb commands for future queries, short-lived disposed connections, transactions for multi-step writes, and clear error reporting. Back up saves before any approved destructive operation. Do not log confidential data or commit personal save files. Validate the actual schema before writing queries.

Make small, reviewable commits. Each feature must build, pass relevant tests, and have a Windows smoke test before it is accepted. No redesign of the foundation without a concrete reason and approval.

## Producer terminology

Use Producer for the professional role and Senior Producer for the corresponding 016E appointment throughout application source, gameplay rules, editors, UI labels, booking notes, reports, Attributes and new documentation. No separate alternate role. Preserve existing mechanics, role codes/identities and Attribute UIDs. Legacy names are accepted only at the import and verified database mapping boundary; do not invent or duplicate physical fields, or rewrite historical data. See PWR-TERM-01 and PWR-DB-TERM-01.

## Editable descriptive text standard

All player/editor-authored long-form descriptive text is limited to 5,000 characters per field, including worker and alter ego biographies, company, venue, broadcaster and alliance profiles/descriptions, title/event/show descriptions, storylines and plans, custom angles, programme/podcast descriptions and free-form descriptive notes. Use `PWR.Validation.DescriptiveTextRules.MaxCharacters` and the shared length validator at editor and write/import validation boundaries. WPF long-text inputs must bind the same maximum and use a consistent character count; allow multiple paragraphs. Existing names, IDs, short labels, file paths, codes and separately specified structured inputs retain their own restrictions. Existing saved text and generated/read-only history are not silently truncated, rewritten or discarded. Verify actual storage before a migration; use Long Text (Memo) where an approved descriptive field needs it rather than attempting Text(5000). See PWR-TEXT-01 and PWR-DB-TEXT-01.

## Gameplay rule-first workflow

Implement approved gameplay functions before connecting interfaces or MDB persistence. Reserve all unresolved calculations, probabilities, modifiers and balancing decisions for the final gameplay development stage. Maintain [the permanent gameplay decision register](PWR/Gameplay/PENDING-DECISIONS.md) and matching TODO(PWR-ID) comments in source code. Every new gameplay specification must update the register, including any unfinished implementation and unresolved dependency. Review the register at the beginning of a resumed conversation or development session; never assume that chat history remains available. No unresolved decision becomes final without user approval.

## Permanent database change workflow

Maintain [the permanent database change register](PWR/Database/PENDING-DATABASE-CHANGES.md) alongside the gameplay decision register. At the start of every resumed gameplay session read both registers. For each new approved specification, review its Default, Save and System storage impact, create or update stable PWR-DB entries and cite the relevant gameplay decision IDs and implementation/schema documentation. Record new tables/fields, reuse, type changes, legacy migration/backfill and unresolved mappings; document explicitly when no schema changes are needed. Later specifications must supersede contradictory older proposals without losing the audit trail. Database entries are separate from gameplay decision counts. No physical MDB changes during rule-first development. A future approved migration must be tested against inspected clean copies and recorded in the register before an entry can be checked.

## Foundation acceptance

1. Restore and compile the solution in Visual Studio.
2. Launch offline with no MDB installed; navigate Home and Database Diagnostics.
3. Run unit tests.
4. With matching Access Runtime installed, select each original MDB and inspect table names; confirm unchanged files.
5. Document the actual default and save schema and approve the initialization mapping before implementing New Game.
6. Publish a self-contained Windows build and verify it on a clean Windows machine with the required Access provider.

Current status: source foundation only. Windows build and actual MDB integration require verification.


## Editor skin framework

The editor uses the supplied 1672 × 941 full screen background and a shared 1620 × 844 navigation frame. The existing application frame remains visible on every page, including the editor. The four navigation assets and editor workspace are independent PNGs (converted from the supplied WebP artwork without scaling):

| Runtime path | Native dimensions |
| --- | --- |
| Skins/Default/Backgrounds/Database_Background.png | 1672 × 941 |
| Skins/Default/SideBars/Navigation.png | 80 × 844 |
| Skins/Default/SideBars/NavigationBack.png | 80 × 844 |
| Skins/Default/TopBars/Navigation.png | 1540 × 64 |
| Skins/Default/LowerBars/Navigation.png | 1540 × 80 |
| Skins/Default/Backgrounds/Database_Editor.png | 1540 × 700 |

NavigationFrame supplies a reusable workspace, contextual lower bar, title, help text and optional Back button. Icon hit targets assume the original skin icon coordinates; replacement skins must preserve them. The editor selects the back-enabled sidebar and the existing application commands drive navigation. The other sidebar variant is available for future pages.

The editor discovers named database folders with a PWRDefault.mdb, selects the newly created database automatically, and uses a provisional explicit section-name mapping, reads records and counts from the selected database, and filters records by display name. Unmapped tables remain in diagnostics; dedicated editors, selection actions and Whiteboard persistence are not implemented. It does not write records, invent table mappings or modify either system MDB. Record editing and global preferences remain separate work. The master template must be supplied in System/PWRDefault.mdb; matching Windows Access Runtime is required to inspect MDB tables.
