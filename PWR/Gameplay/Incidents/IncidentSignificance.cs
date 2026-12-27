namespace PWR.Gameplay.Incidents;

// 024 universal semantic significance, independent of outcome direction.
// Original approved 024 and 026 specifications explicitly assign IDs 1..7.
// Import any affected legacy records by intended meaning, not by automatic numeric offset.
public enum IncidentSignificance : byte
{
    Insignificant=1,Minor=2,Moderate=3,Significant=4,Major=5,Exceptional=6,Phenomenal=7
}
