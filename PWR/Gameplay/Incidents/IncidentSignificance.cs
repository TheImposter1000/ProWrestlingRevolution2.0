namespace PWR.Gameplay.Incidents;

// 024 universal semantic significance, independent of outcome direction.
// Proposed numeric values only; reconcile actual legacy identifiers before storage.
// TODO(PWR-WP-10): Map existing incident types/significance and owning-system effects.
public enum IncidentSignificance : byte
{
    Insignificant=1,Minor=2,Moderate=3,Significant=4,Major=5,Exceptional=6,Phenomenal=7
}
