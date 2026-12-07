# 011B. Investments: Child Companies

Approved specification supplied December 7, 2026. This module implements gameplay functions first; interfaces, persistence and orchestration will be connected later.

## Implemented
- National or larger parent, Local/Territorial/Regional starting size, costs $250,000/$1,000,000/$5,000,000; no cap on child count. Establishment immediately opens an AI-operated promotion, deducts cost, and starts with zero cash. Starting popularity is supplied by the existing Company Size system, never inherited.
- Four direct management areas only. Finance consolidation transfers net monthly result (profit or loss) and resets child balance, with caller-supplied processing marker. Other company statistics remain independent.
- Immediate developmental roster assignment preserves the original contract. Call Ups are dated one calendar month ahead, cancellable before due, with lead-time-parameterized notification and booking departure flags. Completion changes ownership and availability of that same contract, provides titles to vacate, and preserves reign end date.
- Closure returns all remaining child-employed contracts and parent-employed workers assigned there, immediately and without new contracts. Pending Call Ups resolve without another transfer. No sale or release method. Company closure persistence must preserve every history and parent-owned facility.
- Shared parent training facility access and direct graduate recruitment eligibility, separate from roster membership. Main roster training optional.
- Shared SeminarRules in TrainingFacilities: rare/occasional frequency classification, occurrence gate using supplied probability, six proposed outcomes, participant evaluation, experience-only result, public news/private email, deduplicated owner/child recipients. No fixed multiplier.
 
All pending gameplay calculations and decisions are tracked in [the permanent decision register](../PENDING-DECISIONS.md) and corresponding TODO(PWR-ID) comments. Defer unresolved calculations until final balancing.

## Future connections, not missing prerequisites for coding
Company Size supplies exact minimum regional popularity; contracts supply complete terms and eligibility; finance persists atomic monthly markers and balances while retaining company histories. Company/AI services handle independent recruitment, decision policies, business operations, morale/Attributes and ownership closure. Worker reaction has three possible outcomes; reaction probabilities and morale adjustments remain unresolved, so no fixed evaluator is imposed. Booking handles pending Call Ups and title history. Seminar probabilities, quality thresholds, participant evaluation, maximum Experience multiplier (0.1 vs 0.01) and exact Assistant Notification timing remain unresolved. Shared seminar reports carry one list of experience gains regardless of recipient count. Apply once and persist event identity before delivery.

No company purpose classification, starting operating fund, child cash reserves, manual hiring approvals, shared company statistics, duplicate training facilities, manual seminars, sale/release, or establishment waiting period.

No MDB changes, migrations or user interface changes. C# records are transient gameplay inputs/results, not database schema definitions. Existing parent/child editor records must be supported when persistence is connected. Tests are provided; Windows execution is not verified.
