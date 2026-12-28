# PWR Insider interface

The reusable gameplay frame is `GameShellView.xaml`. The content page is `NewsView.xaml`. Both have in-memory design data and use the five supplied, unscaled PNG skin assets converted from the user's WebP files. The 1444 × 768 reference layout is scaled as a single composition in the native 1672 × 941 game host.

New Game opens this read-only page after the player chooses a company or unemployment; Load Game opens it directly. No player appointment, role permission, save conversion or daily processing is performed. The pending choice is retained in the session, and Escape/PWR returns to the preceding screen.

The date comes from the existing `tblGameInfo` date fields where present, or the starting database date. Logical AM/PM values are not inferred from physical codes (PWR-GA-01). The two skin bars are present as provided. Show results use the verified editor field names for `tblShowHistory` and `tblMatchHistory` with worker names resolved by UID. No result is fabricated. When a recorded final main-card match has a verified victory result, the result shows the victor and defeated worker; otherwise the recorded match name or show date is used.

The welcome story is static application copy with verified world counts when available. Other example headlines, dates and results are strictly design-time data. The live news and ticker field/record mapping, generation, publication rules, and other Insider sections require their own approved integration. No MDB changes are included. Existing management and advancement controls are visible but disabled until their source systems have a verified persistent implementation. Tour/profile navigation is not a full management workflow.
