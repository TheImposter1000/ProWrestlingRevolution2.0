# PWR Insider navigation and historical pages

The existing PWR Insider overview remains the game-shell landing page. All ten right-hand destinations navigate to separate pages; Back or the PWR Insider shell icon returns to the overview. Ranking, Most Popular and Records intentionally show a pending design message until their own designs and gameplay rules are approved.

The supplied nine 1314 × 649 WebP artworks are converted to PNG without changing their pixel dimensions, embedded for Visual Studio design-time use and deployed as skin content. All headings, selection states, lists, details, portraits, year selectors and Back controls are WPF controls. Hall of Fame and Hall of Immortals use the corresponding singles or tag artwork dynamically. No real-world game UI assets are used.

Power 500: latest completed recorded year defaults, selectable prior years, rank/worker search, selected worker's annual placement (including previous-year comparison only if recorded), wins/draws/losses/other, match-rating mean/high/low and chronological match history. History uses tblMatchHistoryCompetitors, tblMatchHistory and tblShowHistory, not contemporary popularity or fabricated statistics. Missing match history is explicitly absent. Annual Awards: all recorded valid global categories, year dropdown, no future editions.

Diary uses future/current entries in tblDailyShowSchedule and explicit next occurrences in active tblEvent when a schedule row is not present. Exact schedule status codes remain pending in DB-047/049; the page does not generate dates or assume unknown status codes. It is the world's calendar, not the player's personal reminders.

On This Day: birthdays of living workers, death anniversaries, title reign starts, historical Major/Flagship events (recorded occurrence intent when present, otherwise the linked event definition's recorded intent), matches with rating 95–100, promotion openings and dated closures. Only records matching the in-game calendar day and already reached are shown. For older records without occurrence intent, the event's definition is the only available classification; it can differ from its historical intent if edited. No threshold for company awards, other ranking systems or records is introduced.

Hall pages show only recorded inducted/posthumously inducted entries by date, use actual worker portraits, tag partners from the existing Partner1/Partner2 fields and recorded credential values. Missing pictures fall back to the standard placeholder. No invented career record, honor or biography.

All pages read the same save snapshot. No schema changes or writes; live refresh after advancement remains dependent on the actual game advancement adapter. Existing news article data remains intact, with optional publication date and related company logo exposed where known.
