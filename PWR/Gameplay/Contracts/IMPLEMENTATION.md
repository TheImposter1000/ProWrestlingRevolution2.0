# Contracts gameplay implementation

Source: PWR_Contracts_Gameplay_Implementation(1).md, approved 28 stages and eight implementation requirements.

## Implemented in this pass

* ContractRules: approved local popularity wage anchors and interpolation; date and renewal limits; exclusive signing and approach rules; separate pay and bonus categories; employment priority projection; proration, monthly and downside calculations; Iron Clad fee; once-per-show calculation and appearance consumption; merchandise, travel and wage matching; roster and show restrictions.
* ContractNegotiationRules: all ten interest inputs, exact interest labels, capped relative relationship effects, provisional response thresholds, fatigue, rival offer comparison, cooldown and consideration timing.
* ContractSaveService: typed tblContract row projection, random term initialization and blank wage initialization against the selected employer's actual game area and worker popularity, management wage demand on offer evaluation, current-save offer storage, response processing transaction entry point, revalidation and atomic replacement, signing bonus and wage matching. Ordinary release uses a fresh quote, closes known job history and debits company's Money before removing the contract in one transaction. Unverified data or unresolved fee/dependency situations fail closed.
* Office roster: the existing three summary cards now use numeric pay and actual exclusive expiry date, with key contract terms in sentences. The existing Negotiate and Release buttons are wired; the bottom Contracts button opens the same roster directly on its Contract tab. The new XAML offer dialog edits terms and persists a pending offer. Existing contracts are unchanged until the authoritative PM source processes acceptance.
* Indie Hero UID 469: updated gameplay wording to increased likelihood of refusal, never automatic refusal.
* Tests/ContractGameplayTests.cs exercises anchors, local region mapping, expiry, wage calculations, appearance counts, clause rules, restrictions, interest, and typed display.

## Migration and modeling decisions requiring verification

The actual installed MDB and ACE provider are not available in the Linux workspace. The editor's existing physical ShowsControl codes 0–3 are explicitly translated to logical approved codes 1–4; 4/5 are flagged, never silently converted. The offer UI excludes removed choices. The existing editor catalogue is intentionally preserved until a versioned migration of the source database and existing saves can be approved; an unmarked persisted value 1–4 is otherwise ambiguous. No template or existing save file was edited in the development environment.

Blank/null wages are initialized; a manually entered numeric zero is preserved. Random durations are selected deterministically and uniformly from permissible fixed terms that cover the game date. A missing contract start date uses the game start/current initialization date. The popularity <=10 floor and currency rounding are provisional. The existing physical contract fields must be numeric or known Boolean flags; Boolean wage data is rejected rather than misrepresented as money.

The offer adapter reuses tblContractOffer if it has the compatible required runtime fields. If it is absent, it creates that table only in the selected save after making a uniquely named .bak copy. An incompatible existing table is reported without destructive migration. Offers use JSON only for the proposed term payload, not current contract rows; the contract remains in tblContract. The offer table shape is a proposed runtime schema, not a verified installed MDB schema.

Release uses the provisional monthly proration policy up to the departure day (exclusive). Downside releases and ongoing Iron Clad guaranteed commitments cannot be settled without authoritative appearance/financial records or an approved remaining-duration policy. Current release action guards ownership, figurehead, appointments and title holders; additional active team/stable/storyline/advance-booking consequences and verified absence settlement are not yet integrated. History expects known tblJobHistory key, date, employer and record name fields; unknown format fails without deletion or debit.

Initial response thresholds, attribute adjustments and consideration rounding are provisional; no simulated balancing results are claimed. Actual negotiation source currently has the current contract, attributes, local market and current morale; remaining contextual projections (perception, size, relationships, age, roster, opportunities) must come from authoritative source data. Pure ten-input interest helper does not imply that all ten source projections are wired.

## Required runtime integration still open

The repository has no authoritative IAdvancementWorld implementation, no live show completion/financial transaction pipeline, and no playable booking/AI/Decisions execution pipeline. ContractSaveService.ProcessDueOffers accepts the PM transaction and actual earned-compensation settlement callback; it is not a fake clock or a screen-load payment trigger. No negotiation is forced to resolve on the day the player clicks Submit. The remaining 032C runtime integration must call this stage and deliver responses/alerts through source-owned Decisions/Mail. Automatic calendar and appearance expiration, monthly payroll, actual show appearance payment, travel/insurance, royalty, loan routing and annual source reconciliation must use durable idempotent transaction identifiers in the existing finance/booking systems. They are not yet persisted by the domain calculation helpers. No fake AI hires, no silent departure of incompatible employees, and no pretend bookable shows.

Further work: source-backed creative control/hiring veto grievances, intended role long-term fulfillment, worker requests, AI weekly recruitment, rival offer persistence, no-stealing/war and authorized assignment restrictions, actual region adjacency and economy, full history opening/closing across hires/returns, all existing save schema reconciliation, isolated ACE tests in two database folders, and seeded numerical balancing after end-to-end integration.

This implementation is a partial playable contract management vertical slice, not completion of all 28 stages. Treat pending items as real work, not claims of finished gameplay.
