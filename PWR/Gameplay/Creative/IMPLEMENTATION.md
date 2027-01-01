# Creative assessment implementation

Creative is an informational snapshot evaluated when the existing office view model opens. It uses the selected saved game's read-only connection and game clock, not the source editor database. No runtime columns, assets, XAML layout, simulation ticks or gameplay effects were added.

## Verified mappings

* Company: tblCompany.FedUID, Based_In; home area from the existing ContractSaveService.HomeArea and WorkerSpecializedLayouts.PopularityRegions. Legacy explicit area IDs outside the current region range are recognized; ambiguous overlapping legacy location IDs are not reinterpreted. Both worker and company averages use the same area's Over1 through Over72 subset and require complete valid values.
* Company product: tblCompanyProduct.FedUID, FaceHeelDivide.
* Worker: tblWorker.WorkerUID, Name, Picture, Born, Debut, Gender, Pronouns, Active, Retired, NonWrestler, LeftTheBusiness, Deceased, Wrestler, Part_Time and the eleven work-area flags. Existing optional GameStatus/InRingStatus codes are respected. Age is computed with the save date. Contract role flags determine current company roles; the global wrestler flags determine unsigned wrestler eligibility.
* Employment: tblContract.Employee, Employer, UID, ContractType, ContractBegins, ExpiresIn, Wrestler, PartTime, RoleManager, Personality, RosterUsage, Push, Alignment, Name, Picture. Written/handshake start and term determine activity. An unresolved agreement does not qualify a worker for a roster assessment and prevents a false free-agent recommendation. Finite legacy handshake terms use their stored dates. Wages are irrelevant to this read-only employment check.
* Skills: tblWorkerSkills.WorkerUID, Brawling, Puroresu, Hardcore, Technical, Aerial, Flashiness (the six existing PrimarySkill values), Psychology, StarQuality, Charisma, Microphone, Selling, Basics, Consistency. Missing rating rows or incomplete required values are not ranked as fabricated zeros. Explicit stored zero remains a valid rating. Franchise Players can still rank by popularity and omit unavailable descriptive skills.
* Popularity: tblWorkerPopularity.WorkerUID and tblCompanyPopularity.FedUID, both Over1..Over72.
* Momentum: use tblContract.LongTermMomentum when present, as the existing WorkerMomentumState.Classification reads LTM. Older rows with no newer presentation codes use their legacy raw Momentum score; newer ordinal 1..10 uses the existing configured starting score only when stored LTM is missing. Random/invalid values are unknown. No recalculation or new momentum progression.
* Existing MatchRatingRules.Description/Display supplies descriptive rating words. WorkerMomentumRules supplies momentum labels. No new descriptive thresholds; strong variants use the existing Great-or-better band.
* Management/player exclusion: the current company and other operating companies' tblCompanyPower.Owner and HeadBooker, every tblPlayerInfo.WorkerUID, and every tblWorker.User avatar flag are excluded from all nine candidate categories, regardless of additional roles. Former appointments at closed companies do not count as current management. Staff attribution remains independent of candidate eligibility.
* Staff attribution: verified active company contracts, Producer flag and tblCompanyPower HeadBooker, BookingTeam1..5, SeniorProducer, HeadMensTrainer, HeadWomensTrainer. Otherwise use direct assessments.
* History-specific streak, title, storyline causal, sustained trend, underutilization, and unconfirmed threshold wording is deliberately omitted unless a reliable authoritative history mapping is implemented later. Current classification, rankings, concrete skills and supported role/age distinctions provide deterministic alternatives. The assessment does not pretend a particular staff member expressed an opinion or guarantee outcomes.

## Data audit

The supplied PWRsave(1).mdb contains 2,205 workers, 1,384 contracts, 2,202 worker-popularity rows and just **one** tblWorkerSkills row (worker 2203). This is a data coverage issue independent of Creative; no database records have been changed. Skill-based rankings may therefore be empty in that save. The old import contains both raw Momentum scores and newer presentation codes; the saved LTM score takes precedence. Existing gameplay history tables cannot on their own prove causal momentum trends, so causal wording remains disabled.

## Verification

CreativeAssessmentTests covers nine formulas, strongest primary discipline, birthdays, promo roles, tie order and wording, alignment toggle, overlap, missing values, 49/50/51, active written and handshake contracts, other employers, unresolved employment, home-area averaging, signing refresh and exclusion of management and player identities across all nine categories. Runtime WPF and ACE testing requires Windows; the repository CI is the authoritative compilation/test check.
