# 011A. Investments: Video Game Development

Approved 43-section design supplied by the user. Gameplay rule-first stage; no UI, MDB migration or starting world data changes.

## Implemented functions
- Regional company unlock, ten game types with specified UIDs, five developer levels determined per specialization. Developer and platform availability, compatibility, date/genre-specific agreement and exclusivity checks. No release or active project caps.
- Provisional funding brackets, developer level base costs, size and investment factors, global developer popularity modifiers, platform/contract adjustments and contribution quote, duration ranges, expected release date. Console exclusivity acceptance/rejection returns restrictions and compensation.
- Individual project creation, upfront charge, cumulative monthly payments, supplied progress, updated expected date and locked roster six months before release (immediate for short projects). Multiple cover stars, previous game ID, release snapshot and automatic release eligibility. No repeated project payment for identical persisted installment count.
- Separate reception ratings and labels, expected first-month sales ranges, commercial multipliers, actual copy calculation, revenue-per-copy ranges, lifetime sales fractions through and beyond year ten, monthly sales and negotiated company revenue, lifetime history and project profit.
- Release popularity caps with no stacking and one distinct award per worker, evaluator-based gain, release news and worldwide Records candidate data for both human and AI companies.

## Deferred for final decisions
See [permanent decision register](../PENDING-DECISIONS.md), PWR-VG-01 through PWR-VG-15, and matching C# TODOs. Historical developer/platform proposals are preserved in [PROPOSED-SYSTEM-DATA.md](PROPOSED-SYSTEM-DATA.md) without unverified ratings or dates. Provisional numeric tables are implemented as given, not final balancing. Exact negotiation, rating, duration, progression, expected-sales, performance-selection, sequel, AI, company reputation and morale formulas still require approval. Policy inputs are explicit; no arbitrary numeric defaults. No automatic negative worker morale. Actual worker/company effects, milestone announcements, records ranking and finance category postings remain integration work.

Technical choices requiring final review: agreement and platform end dates treated as exclusive boundaries; additive quote adjustments; money rounded to cents away from zero; integer percentage and floor-to-whole-copy sales; monthly payments use cumulative reconciliation; roster snapshots remain immutable after lock even if delayed, release finalizes any still-unlocked roster. Monthly sales begin with period one and are processed sequentially. Direct project profit subtracts committed company contribution (separate agreement costs and compensation are not included). These decisions are documented, not final balancing.

## Integration
Company Office Investments only; no Database Editor or worldwide management screen. System data will provide developers/platforms. Saved game must persist agreement terms, projects, commitments/payments, release history, roster snapshot, monthly sales/revenue, finance postings and processing markers. Reuse existing finance, news, records, popularity and morale systems. Avoid duplicate processing by atomically persisting state and effects. AI uses same rules. No new tables or columns authorized here. Tests are supplied, compilation and execution have not been verified.
