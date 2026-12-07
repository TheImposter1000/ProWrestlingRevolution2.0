# PWR permanent gameplay decision register

Established December 7, 2026 at the user's direction. This file is the durable source of truth for unresolved gameplay decisions across conversations. Do not rely on conversation memory.

## Development procedure

Implement approved gameplay functions in C# first. Do not stop rule implementation because interfaces, databases or related systems are unfinished. Record every unresolved calculation, probability, modifier, threshold, balancing value and gameplay decision here with a stable ID and a matching `TODO(PWR-ID)` comment in the relevant C# file. Defer all unresolved calculations and balancing decisions until the final gameplay development stage. Never silently choose a default or treat provisional values as final. Use caller-supplied inputs or evaluators where appropriate. Keep integration work separate from balancing decisions. Update this register whenever new gameplay specifications arrive. Mark a decision resolved only after explicit user approval; record the approved value, date and implementation location. Preserve resolved entries as history.

## Open decisions

- [ ] **PWR-TF-01** — Finalize provisional establishment costs, starting ratings, rating upgrade costs and independent downgrade increments; preserve approved mechanics.
- [ ] **PWR-TF-02** — Finalize monthly operating expense formula by type, Training and Facilities; Training upgrades have greater recurring effect, Facilities greater initial cost. Affiliation remains 25%.
- [ ] **PWR-TF-03** — Finalize fluid graduation probability/timing and selected-month processing; predefined and generated graduates share annual entitlement.
- [ ] **PWR-TF-04** — Finalize random graduate generation: names, age, nationality, height, weight, physique, personality, Attributes, skill distributions, independent natural potential, gender weights, geography/languages, wrestling style and other-sport background probabilities. Review provisional PC role distribution (70/8/8/5/5/4).
- [ ] **PWR-TF-05** — Finalize graduate AI recruitment probability for existing Normal/Likely/Very Likely/Automatic settings, first-refusal handling and randomized True Born loyalty strength (0–100) with personality/Attributes influence.
- [ ] **PWR-TF-06** — Finalize AI facility establishment, upgrade and closure decision policies using finance, company size and developmental need.
- [ ] **PWR-TF-07** — Resolve downgrade behavior when coaching or worker training occupancy exceeds newly reduced capacity; do not invent automatic dismissals.
- [ ] **PWR-TF-08** — Finalize role-specific assignment eligibility, coach contributions, regular skill improvement rates, training quality impact, attendance effects, ring rust reduction and individualized achievable body types/weight ranges.
- [ ] **PWR-TF-09** — Finalize training assignment reaction probabilities and morale effects, physique acceptance/reluctant acceptance/decline, using age, experience, personality, Attributes, ambition, abilities, company relationship and reason.
- [ ] **PWR-TF-10** — Finalize small style-dependent body type modifiers and exact bonuses in Worker Development and Match Rating. Replace previous active modifiers; do not permanently accumulate base skills or impose automatic penalties.
- [ ] **PWR-TF-11** — Define meaningful monthly development report threshold and report grouping; completion email is immediate, coach/facility sender follows approved rules.
- [ ] **PWR-TF-12** — Resolve Soft Close and Hard Close semantics against existing codes and scheduled closure settings; preserve history and terminate only applicable appointments/assignments.
- [ ] **PWR-CC-01** — Connect minimum starting regional popularity to Company Size rules for Local, Territorial and Regional. Never inherit parent popularity or invent a separate scale.
- [ ] **PWR-CC-02** — Finalize AI child company investment, independent recruitment, developmental assignment and Call Up decision policies using roster needs, company size, product and finances.
- [ ] **PWR-CC-03** — Finalize positive/neutral/negative reactions to developmental assignments and Call Ups using personality, experience, ambition, roster position and Attributes; define morale effects.
- [ ] **PWR-CC-04** — Finalize Assistant Notification lead time for pending Call Ups; define booking AI departure planning and championship reign conclusion behavior.
- [ ] **PWR-CC-05** — Review pending Call Up conflict/expiry/closure processing and title history handling; preserve original contract and one-calendar-month rule, immediate closure transfers.
- [ ] **PWR-SEM-01** — Finalize rare versus occasional seminar frequency, probabilities, experienced mentor eligibility, personality/Attributes influence, and scheduling policy. Seminars automatic, not player-organized.
- [ ] **PWR-SEM-02** — Finalize outcome probabilities and quality thresholds for Terrible/Poor/Average/Good/Very Good/Excellent. Participant benefits independently evaluated; not all benefit.
- [ ] **PWR-SEM-03** — Choose Experience gain multiplier (0.1 or 0.01 proposed; neither approved). Finalize participant gain formula and cap with mentor Experience, quality, individual Attributes and willingness to learn. Experience only.
- [ ] **PWR-INT-01** — Inspect actual Default and Save MDB schemas, preserve existing lookup IDs, approve any additions and migration/backfill before applying. No database modifications during rule-first stage.
- [ ] **PWR-INT-02** — Connect save lifecycle, game date, company/worker/contract/finance/AI/booking/development/morale/news/mail services and approved interfaces; persist transactional state and idempotent processing markers for transfers, graduates, seminar gains, charges and reports. Preserve all histories.
- [ ] **PWR-INT-03** — Verify Windows compilation, run automated tests, and perform end-to-end smoke tests after integration. Distinguish rule implementation from playable feature.

- [ ] **PWR-VG-01** — Verify the proposed developer roster, historical identities, founding and closure dates; assign global 0–100 ratings (Popularity, Quality, Speed, Reliability, Distribution), specialty levels and supported platforms. Deduplicate developer identities across genres. Preserve proposed list in VideoGames/PROPOSED-SYSTEM-DATA.md; do not activate unverified records.
- [ ] **PWR-VG-02** — Verify platform historical availability dates, commercial lifespan, developer compatibility and platform-specific release eligibility; preserve proposed platform list in VideoGames/PROPOSED-SYSTEM-DATA.md.
- [ ] **PWR-VG-03** — Finalize negotiation of fully/co-funded/licensed contribution and royalty percentages, agreement fees, specialty exclusivity premiums, duration/expiry convention, concurrent obligations after expiry or developer closure, possible annual agreement payments, and console exclusivity offers, compensation and timing. No double development charge or release quotas.
- [ ] **PWR-VG-04** — Balance proposed developer base costs, size and investment multipliers, popularity brackets, platform incremental costs and contractual adjustments; calculate total project cost and company funding share transparently.
- [ ] **PWR-VG-05** — Finalize development duration using genre, size, budget, speed and platforms; review proposed level ranges (6–12, 8–16, 12–24, 18–30, 24–36 months).
- [ ] **PWR-VG-06** — Finalize progress policy, rare delays/budget complications, payment due dates, currency rounding, unpaid commitments/insufficient funds, revised estimates and cost changes. No separate developer management; monthly and upfront project payments must reconcile once.
- [ ] **PWR-VG-07** — Finalize eligible contracted wrestlers, cover-star eligibility and departed-cover-star handling, roster changes, and lock treatment for delays/accelerated completion. Approved lock is six calendar months before release, or at commissioning for shorter projects. Keep historical roster.
- [ ] **PWR-VG-08** — Finalize independent Critical Reception and Consumer Satisfaction formulas, expectation effects (including franchise history), investment/quality/reliability/complication impacts, and proposed reception bands. No automatic correlation with commercial outcome.
- [ ] **PWR-VG-09** — Finalize expected global first-month sales selection from approved size ranges, and commercial percentage selection from approved performance ranges based on reception and commercial factors. Apply to copies, not costs; no regional sales simulation.
- [ ] **PWR-VG-10** — Finalize proposed revenue-per-copy ranges, subsequent monthly sales fractions/fluctuations, platform lifespan and sequel effects. Indefinite possible revenue, never fixed cutoff. Contracted share governs company revenue.
- [ ] **PWR-VG-11** — Finalize one-time company popularity, prestige, momentum and fan loyalty effects, featured-worker popularity and positive morale reactions. Respect 5 ordinary/20 cover-star maximum (not stacked), no monthly popularity rewards and no automatic negative worker morale from poor reception.
- [ ] **PWR-VG-12** — Finalize limited same-developer sequel advantage, franchise expectations, predecessor sales reduction and sequel validation; no separate franchise management system.
- [ ] **PWR-VG-13** — Finalize AI negotiation, project commissioning, investment, platform and cover-star selection using size, finances, popularity, availability and past performance. Player and AI use same rules; no worldwide management interface.
- [ ] **PWR-VG-14** — Finalize finance category mapping, licensing/console compensation and agreement fees, overall profit accounting, announcement/reception/commercial milestone news triggers, and worldwide Records categories/ranking for AI and player releases. Current project profit excludes separate agreement fees and console income; candidate gross uses distributable revenue, not retail turnover.
- [ ] **PWR-VG-15** — Review technical conventions: whole-copy flooring, integer commercial percentages, currency rounding, sequential monthly sales accounting and release-month boundary. Persist payment/award/release/news/sales processing markers once; verify schema additions before integration.

## Source references

011A Video Game Development, 011B Child Companies and 011C Training Facilities specifications supplied by the user on December 7, 2026. See [Video Games](VideoGames/IMPLEMENTATION.md), [Child Companies](ChildCompanies/IMPLEMENTATION.md) and [Training Facilities](TrainingFacilities/IMPLEMENTATION.md) for existing implementation status and proposed schema requirements. Seminar rules are shared by both modules.

## Resolved decisions

None recorded in this register yet. Existing approved rules remain implemented in their respective C# files; do not reinterpret them as pending unless a specific provisional value or unresolved issue is identified above.
