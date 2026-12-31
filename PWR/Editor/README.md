# Editor
The future editor will edit only explicitly selected default databases using approved rules. No editor writes are implemented yet.

All editable long-form biographies, profiles, descriptions and notes use `PWR.Validation.DescriptiveTextRules` with the 5,000 character maximum per field. Bind WPF input length and validation to the shared limit, provide a length indicator where useful, reject over-limit words/paste/import at the write boundary without silently truncating, retain normal optional/required rules, and allow multiple paragraphs. Keep shorter name/identifier/path field restrictions. Existing over-limit source text must be preserved and flagged for explicit review. Worker and company profile editor and MDB writes remain pending.

## Current Section dropdown labels and order (December 19, 2026)

The Current Section dropdown and Database Summary use the 55 approved independent sections below in this exact order rather than applying a fresh alphabetical sort. The application hides unavailable tables if the selected MDB lacks them. This is an interface label and ordering change only, not a schema migration or implementation of the individual editors.

1. Alliance Members: `tblAllianceMembership`.
2. Alliance: `tblAlliance`.
3. Alter Egos: `tblAlternative`.
4. Brands: `tblCommercialBrand`.
5. Broadcaster: `tblBroadcaster`.
6. Broadcasting Agreement: `tblBroadcastingAgreement`.
7. Chemistry: `tblChemistry`.
8. Commentary Experience: `tblCommentaryExperience`.
9. Company: `tblCompany`.
10. Company Relationship: `tblCompanyRelationship`.
11. Contracts: `tblContract`.
12. End Of Year Awards: `tblEndOfYearAwards`.
13. End Of Year Company Awards: `tblEndOfYearCompanyAwards`.
14. Events: `tblEvent`.
15. Excursions: `tblExcursion`.
16. Free Pictures: `tblFreePics`.
17. Gimmick Ideas: `tblGimmick`.
18. Graduates: `tblGraduate`.
19. Hall of Immortals: `tblHallOfImmortals`.
20. Hall of Fame: `tblHallOfFame`.
21. Injuries: `tblInjury`.
22. Injury History: `tblInjuryHistory`.
23. Mask And Hair History: `tblMaskHairHistory`.
24. Match Types: `tblMatchType`.
25. Media Group: `tblMediaGroup`.
26. Movesets: `tblMoveSet`.
27. Moves: `tblWrestlingMove`.
28. Narrative: `tblNarrative`.
29. On This Day: `tblOnThisDay`.
30. Podcast: `tblPodcast`.
31. Podcast Agreement: `tblPodcastAgreement`.
32. Power 500: `tblPower500`.
33. Scandals: `tblScandal`.
34. Show History: `tblShowHistory`.
35. Show Names: `tblGenerateShow`.
36. Sponsorship: `tblCompanySponsorship`.
37. Stables: `tblStable`.
38. Stable Names: `tblGenerateStable`.
39. Starting Absences: `tblStartAway`.
40. Starting Injuries: `tblStartInjury`.
41. Starting Morale: `tblStartingMorale`.
42. Starting Storylines: `tblStartStoryline`.
43. Tag Teams: `tblTagTeam`.
44. Tag Team Experience: `tblTagTeamExperience`.
45. Tag Team Names: `tblGenerateTeam`.
46. Title: `tblTitleBelt`.
47. Title Lineage: `tblTitleLineage`.
48. Title Names: `tblGenerateTitle`.
49. Training Facilities: `tblTrainingFacility`.
50. Tribute Shows: `tblTribute`.
51. TV Show: `tblTVShow`.
52. Venues and Location: `tblVenuesAndLocations`.
53. Worker Names: `tblGenerateName`.
54. Worker Relationship: `tblWorkerRelationship`.
55. Worker: `tblWorker`.

Tag Team Experience (`tblTagTeamExperience`) and Title Names (`tblGenerateTitle`) are both independent sections. Tag Team Experience appears immediately after Tag Teams, and Title Names follows Title Lineage. Attached tables retain their approved parent assignments and do not appear in the dropdown. `tblInfo` and `tblGameAreaStatus` remain part of Database Details, outside Current Section.

Minor spelling errors in the provided list have been normalized for UI readability: Excursions, Sponsorship, Starting Absences, and Training Facilities. No other entry was renamed beyond the supplied names.

## Interface typography

Brunson remains the heading and button font. The informational/body font is Archivo, bundled as static Regular, Medium, and SemiBold OpenType faces in `System/Fonts` and embedded into the WPF application's `Fonts` resources. `BodyFont` and `HeaderFont` are defined in `PWR/Resources/Styles.xaml`. Window-level font inheritance supplies Archivo to database rows, dropdowns, summaries, labels, data entry, and other text that does not explicitly select Brunson. The release must include the accompanying Archivo SIL Open Font License notice at `System/Fonts/Archivo-OFL.txt`. This typography update does not modify skins, dimensions, or button imagery.

## Worker editor, General screen

The Worker General screen is available from the Current Section **Worker** entry. Add New Item opens a new worker, and left-clicking a worker record navigates to the internal Worker General page. Right-click toggles its highlight without opening the editor. The seven panels are the supplied **Worker_Editor.png** layout: Personal Information and picture, Biography, Background, Physical and Relationship details, Roles and Status, Locations and Languages, and Other Information. Skills, Attributes, Popularity, Business Skills and Health are intentionally not represented on this General screen.

This window uses `WorkerGeneralViewModel`, `WorkerGeneralDatabaseService`, and WPF controls styled to match the official Field Pack guide. All worker columns are detected at runtime, so a newly added `Hometown` column appears when present and is disabled if it is absent from an older database. The biography is the exact `tblWorkerBio.Profile` column, joined through `WorkerUID`; no new biography columns or tables are created. Both records are linked by WorkerUID, and saves are transactional against only the selected editable database copy. The existing 5,000-character biography limit remains in effect. Numeric and date values are type-converted according to the source MDB column schema. Save validation errors are shown without closing the dialog. The worker photo is loaded by filename from `Pictures/People` if available. Dates use a date picker, numeric fields use type validated inputs, checkboxes use 24 pixel toggles, and classifications use editable dropdowns populated from values in the selected MDB. USA, UK and OZ are included in Locations.

**Required artwork:** Place the supplied, original 1672 x 941 `Worker_Editor.png` at `Skins/Default/Backgrounds/Worker_Editor.png` in the repository. The skin is loaded by `SkinAssets.WorkerEditor` at runtime and copied to output/publish by the existing Skins wildcard. This binary artwork has not been added through the text-only repository edits, so it must be included before visual acceptance. No other skins, assets, or table definitions are changed by this implementation.

The editor's other sections remain read-only. Future Worker subpages are separate from the seven General panels and are not silently generated by the current design. A Windows runtime smoke test with Access Runtime and the updated MDB, including the new Hometown field, is still necessary.

Worker General is a UserControl displayed inside MainWindow.CurrentPage, never a popup. Save returns to the Database Editor and refreshes the worker list; Back returns without saving. All seven headings are centered over their respective artwork panels.
