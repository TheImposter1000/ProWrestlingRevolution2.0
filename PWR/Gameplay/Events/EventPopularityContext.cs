namespace PWR.Gameplay.Events;

// Actual occurrence and the permanent event's authoritative pre-show Importance, not a
// stale booking-date value. Associated television specials use only the Event Intent calculation.
public sealed record EventPopularityContext(EventNight Night,decimal PreShowImportance);
