# Editor
The future editor will edit only explicitly selected default databases using approved rules. No editor writes are implemented yet.

All editable long-form biographies, profiles, descriptions and notes use `PWR.Validation.DescriptiveTextRules` with the 5,000 character maximum per field. Bind WPF input length and validation to the shared limit, provide a length indicator where useful, reject over-limit words/paste/import at the write boundary without silently truncating, retain normal optional/required rules, and allow multiple paragraphs. Keep shorter name/identifier/path field restrictions. Existing over-limit source text must be preserved and flagged for explicit review. Worker and company profile editor and MDB writes remain pending.

## Current Section dropdown labels and order (December 19, 2026)

The Current Section dropdown and Database Summary use the 52 user-specified entries below in this exact order rather than applying a fresh alphabetical sort. The application hides unavailable tables if the selected MDB lacks them. This is an interface label and ordering change only, not a schema migration or implementation of the individual editors.

1. Alliance Members: `tblAllianceMembership`.
2. Alliance: `tblAlliance`.
3. Alter Egos: `tblAlternative`.
4. Brands: `tblCommercialBrand`.
5. Broadcaster: `tblBroadcaster`.
6. Broadcasting Agreement: `tblBroadcastingAgreement`.
7. Chemistry: `tblChemistry`.
8. Company Experience: `tblCommentaryExperience`.
9. Company Relationship: `tblCompanyRelationship`.
10. Contracts: `tblContract`.
11. End Of Year Awards: `tblEndOfYearAwards`.
12. End Of Year Company Awards: `tblEndOfYearCompanyAwards`.
13. Events: `tblEvent`.
14. Excursions: `tblExcursion`.
15. Free Pictures: `tblFreePics`.
16. Gimmick Ideas: `tblGimmick`.
17. Graduates: `tblGraduate`.
18. Hall of Immortals: `tblHallOfImmortals`.
19. Hall of Fame: `tblHallOfFame`.
20. Injuries: `tblInjury`.
21. Injury History: `tblInjuryHistory`.
22. Mask And Hair History: `tblMaskHairHistory`.
23. Match Types: `tblMatchType`.
24. Media Group: `tblMediaGroup`.
25. Movesets: `tblMoveSet`.
26. Moves: `tblWrestlingMove`.
27. Narrative: `tblNarrative`.
28. On This Day: `tblOnThisDay`.
29. Podcast: `tblPodcast`.
30. Podcast Agreement: `tblPodcastAgreement`.
31. Power 500: `tblPower500`.
32. Scandals: `tblScandal`.
33. Show History: `tblShowHistory`.
34. Show Names: `tblGenerateShow`.
35. Sponsorship: `tblCompanySponsorship`.
36. Stables: `tblStable`.
37. Stable Names: `tblGenerateStable`.
38. Starting Absences: `tblStartAway`.
39. Starting Injuries: `tblStartInjury`.
40. Starting Morale: `tblStartingMorale`.
41. Starting Storylines: `tblStartStoryline`.
42. Tag Teams: `tblTagTeam`.
43. Tag Team Names: `tblGenerateTeam`.
44. Title: `tblTitleBelt`.
45. Title Lineage: `tblTitleLineage`.
46. Training Facilities: `tblTrainingFacility`.
47. Tribute Shows: `tblTribute`.
48. TV Show: `tblTVShow`.
49. Venues and Location: `tblVenuesAndLocations`.
50. Worker Names: `tblGenerateName`.
51. Worker Relationship: `tblWorkerRelationship`.
52. Worker: `tblWorker`.

The user provided the label "Company Experience". This currently maps to `tblCommentaryExperience` because that is the existing experience table and the list does not include Commentary Experience separately. This association remains subject to explicit review before its dedicated editor is implemented.

The revised list does not include Companies (`tblCompany`), Tag Team Experience (`tblTagTeamExperience`), or Title Names (`tblGenerateTitle`). Their independent-table classifications are retained in `DeferredSections`, but they are not displayed or summarized until the user requests them again. Attached tables retain their previously approved parent assignments and do not appear in the dropdown. `tblInfo` and `tblGameAreaStatus` remain in Database Details, not Current Section.

Minor spelling errors in the provided list have been normalized for UI readability: Excursions, Sponsorship, Starting Absences, and Training Facilities. No other entry was renamed beyond the supplied names.

## Interface typography

Brunson remains the heading and button font. The informational/body font is Archivo, bundled as static Regular, Medium, and SemiBold OpenType faces in `System/Fonts` and embedded into the WPF application's `Fonts` resources. `BodyFont` and `HeaderFont` are defined in `PWR/Resources/Styles.xaml`. Window-level font inheritance supplies Archivo to database rows, dropdowns, summaries, labels, data entry, and other text that does not explicitly select Brunson. The release must include the accompanying Archivo SIL Open Font License notice at `System/Fonts/Archivo-OFL.txt`. This typography update does not modify skins, dimensions, or button imagery.
