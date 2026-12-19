# Database boundary

Read-only Access table discovery and the editor database template-copy service are implemented. Keep all Access connections and approved future queries in this folder. The user-supplied master template belongs at `System/PWRDefault.mdb`, alongside the application icon; place it there in the local source/install. MDB files remain ignored by Git. Never use a player's live save as the template or edit the master template.

New Database in the editor must create a separate byte-for-byte copy of the master template before any editing. The caller supplies the destination MDB path in an existing directory; editor database folder/filename conventions and interfaces remain to be approved. Existing files must never be overwritten by creation. New Game is a separate workflow requiring an approved default-to-save mapping. The supplied MDB was identified as an Access file; physical table/column inspection via ACE and editor write operations remain pending. No schema changes.


[Permanent database change register](PENDING-DATABASE-CHANGES.md): all 45 gameplay systems, including 026, 027, 016C, 016E and 016G, Default/Save/System storage requirements, proposed schema and reconciliation prerequisites. Maintain this alongside the gameplay decision register on every subsequent specification. No migration applied. Shared descriptive text storage reconciliation (PWR-DB-TEXT-01) requires verifying adequate existing Long Text/Memo storage for the approved 5,000-character editable text limit; no physical migration applied.

Producer/Senior Producer role names map to inspected original role and appointment identities; legacy physical mapping remains PWR-DB-TERM-01. No new role, lookup value or physical schema change.
