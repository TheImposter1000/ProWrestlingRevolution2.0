# Editor
The future editor will edit only explicitly selected default databases using approved rules. No editor writes are implemented yet.

All editable long-form biographies, profiles, descriptions and notes use `PWR.Validation.DescriptiveTextRules` with the 5,000 character maximum per field. Bind WPF input length and validation to the shared limit, provide a length indicator where useful, reject over-limit words/paste/import at the write boundary without silently truncating, retain normal optional/required rules, and allow multiple paragraphs. Keep shorter name/identifier/path field restrictions. Existing over-limit source text must be preserved and flagged for explicit review. Worker and company profile editor and MDB writes remain pending.

## Current Section dropdown labels and order (December 19, 2026)

The Current Section dropdown and Database Summary use the 53 user-specified entries below in this exact order rather than applying a fresh alphabetical sort. The application hides unavailable tables if the selected MDB lacks them. This is an interface label and ordering change only, not a schema migration or implementation of the individual editors.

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
44. Tag Team Names: `tblGenerateTeam`.
45. Title: `tblTitleBelt`.
46. Title Lineage: `tblTitleLineage`.
47. Training Facilities: `tblTrainingFacility`.
48. Tribute Shows: `tblTribute`.
49. TV Show: `tblTVShow`.
50. Venues and Location: `tblVenuesAndLocations`.
51. Worker Names: `tblGenerateName`.
52. Worker Relationship: `tblWorkerRelationship`.
53. Worker: `tblWorker`.

The revised list omits Tag Team Experience (`tblTagTeamExperience`) and Title Names (`tblGenerateTitle`). Their previously independent classifications remain in `DeferredSections`, but neither is displayed or summarized unless explicitly requested. `tblCompany` is included as Company and `tblCommentaryExperience` is included as Commentary Experience. Attached tables retain their approved parent assignments and do not appear in the dropdown. `tblInfo` and `tblGameAreaStatus` remain part of Database Details, outside Current Section.

Minor spelling errors in the provided list have been normalized for UI readability: Excursions, Sponsorship, Starting Absences, and Training Facilities. No other entry was renamed beyond the supplied names.

## Interface typography

Brunson remains the heading and button font. The informational/body font is Archivo, bundled as static Regular, Medium, and SemiBold OpenType faces in `System/Fonts` and embedded into the WPF application's `Fonts` resources. `BodyFont` and `HeaderFont` are defined in `PWR/Resources/Styles.xaml`. Window-level font inheritance supplies Archivo to database rows, dropdowns, summaries, labels, data entry, and other text that does not explicitly select Brunson. The release must include the accompanying Archivo SIL Open Font License notice at `System/Fonts/Archivo-OFL.txt`. This typography update does not modify skins, dimensions, or button imagery.
