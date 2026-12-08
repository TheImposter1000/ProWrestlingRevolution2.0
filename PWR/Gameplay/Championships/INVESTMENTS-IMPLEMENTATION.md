# 011G Investments: Championships

Rule-first implementation of the supplied specification. ChampionshipInvestmentAsset is a transient projection of the existing authoritative title, not a duplicate record or management system. Legacy TitleBeltEditorLookups.cs confirms Status Active=1, Retired=2; TitleBeltEditorView.xaml.cs has OwnedByUid and OriginalOwner, Prestige and PicturePath; TitleLineageDraft.cs references original belt identity in tblTitleLineage. The physical MDB schema and creation date source are unverified.

The rules provide an eligible catalogue, all six prestige-based price brackets, affordability and purchase, preserving the original title UID, original owner, name, image, creation date, prestige and retired status. Purchase deducts the price from the returned balance immediately and produces an ownership transfer record. No company size restriction or purchase quota. No automatic audience or worker effects. Takeovers transfer every currently owned title, active or retired, including previously acquired titles, without additional charge or status changes. Lineage is not modified. Reactivation, renaming, redesign and unification remain responsibilities of the existing Championships system.

Technical conventions: unknown company status is not proof of defunct status; absent current owner permitted, absent original owner ineligible. History of an individual acquisition permanently excludes that identity from the purchase catalogue; a takeover alone is not an individual acquisition. Confirm these edge cases and legacy missing-owner handling at final review. The caller supplies approved company takeover context and a unique history ID allocator. Duplicate transaction IDs and prior acquisition history are checked; actual persistence requires atomic updates of the authoritative current owner, ownership history and finance entry. All other title fields must remain intact. No UI, MDB, or editor changes; no new prestige or AI formulas. AI uses the same purchase rules with its future creative/financial decision policy.

## Proposed save-only history

Reuse an existing ownership-history structure if adequate; otherwise reconcile the proposed tblChampionshipOwnershipHistory:

| Field | Proposed Access type |
|---|---|
| UID | Long Integer |
| ChampionshipUID | Existing compatible identifier type |
| PreviousCompanyUID | Long Integer |
| NewCompanyUID | Long Integer |
| TransferDate | Date/Time |
| TransferType | Byte |
| AcquisitionCost | Currency |

TransferType 1 Championship Acquisition; 2 Company Takeover. PreviousCompanyUID is nullable in the domain projection pending verification of null semantics. No new unapproved fields, no changes to PWRDefault.mdb. See [PENDING-DECISIONS.md](../PENDING-DECISIONS.md), PWR-CI-01 through 05 and corresponding TODOs. Four automated tests supplied; compilation and execution not verified.
