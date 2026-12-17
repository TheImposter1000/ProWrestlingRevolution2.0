# Database boundary

Only read-only table discovery is implemented. Keep all Access connections and approved future queries in this folder. Actual default and save MDB files are not included. They are intentionally ignored by Git until a deliberate decision is made about distributing the approved default and save template. Never use a player's live save as the template.

Next: obtain the original files, inspect table and column metadata, compare structures, and approve new save initialization. No schema change or game-world writes are implemented.


[Permanent database change register](PENDING-DATABASE-CHANGES.md): all 45 gameplay systems, including 026, 027, 016C, 016E and 016G, Default/Save/System storage requirements, proposed schema and reconciliation prerequisites. Maintain this alongside the gameplay decision register on every subsequent specification. No migration applied. Shared descriptive text storage reconciliation (PWR-DB-TEXT-01) requires verifying adequate existing Long Text/Memo storage for the approved 5,000-character editable text limit; no physical migration applied.

Producer/Senior Producer role names map to inspected original role and appointment identities; legacy physical mapping remains PWR-DB-TERM-01. No new role, lookup value or physical schema change.
