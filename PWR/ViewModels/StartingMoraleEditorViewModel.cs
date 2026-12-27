using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

/// <summary>
/// Solo Database Editor ViewModel for Starting Morale (tblStartingMorale).
/// Dropdowns map directly to PWR/Gameplay/Morale (WorkerMoraleRules, MoraleSourceRules, MoraleManagementRules):
///   - MoraleType : Morale source category (1..26)
///   - Level 1    : MoraleClass (0 = Furious .. 9 = Ecstatic)
///   - Level 2    : IncidentSignificance (0 = Insignificant .. 6 = Phenomenal)
///   - Level 3    : Specific circumstance within the selected MoraleType (1..N)
///   - Level 4    : MoraleSeriousAction / grievance state (0 = None .. 6 = Sit Out)
/// </summary>
public sealed class StartingMoraleEditorViewModel : ViewModelBase
{
    public sealed record CircumstanceOption(int Code, string Label, int Points, int SuggestedSignificance);

    public static readonly IReadOnlyList<WorkerOption> MoraleTypeOptions =
    [
        new(1, "Booking"),
        new(2, "Storyline"),
        new(3, "Push & Omissions"),
        new(4, "Gimmick, Turns & Signatures"),
        new(5, "Employment & Compensation"),
        new(6, "Personal"),
        new(7, "Romantic"),
        new(8, "Professional & Mentoring"),
        new(9, "Relationship (Hire)"),
        new(10, "Relationship (Release)"),
        new(11, "Discipline"),
        new(12, "Leave"),
        new(13, "Injury"),
        new(14, "Development"),
        new(15, "Appointment"),
        new(16, "Management Feedback"),
        new(17, "Release Request"),
        new(18, "Video Games"),
        new(19, "Performance (Match / Angle)"),
        new(20, "Championship"),
        new(21, "Sustained Momentum"),
        new(22, "Perception / Push Change"),
        new(23, "Discretionary Bonus"),
        new(24, "Promise (Fulfilled / Broken)"),
        new(25, "Locker Room Isolation"),
        new(26, "Company Size / Countdown")
    ];

    // Matches PWR.Gameplay.Morale.WorkerMoraleRules.MoraleClass (0..9, midpoint = 5 + 10 * index)
    public static readonly IReadOnlyList<WorkerOption> MoraleClassOptions =
    [
        new(0, "Furious (5)"),
        new(1, "Miserable (15)"),
        new(2, "Very Unhappy (25)"),
        new(3, "Unhappy (35)"),
        new(4, "Discontent (45)"),
        new(5, "Neutral (55)"),
        new(6, "Content (65)"),
        new(7, "Happy (75)"),
        new(8, "Very Happy (85)"),
        new(9, "Ecstatic (95)")
    ];

    // Matches PWR.Gameplay.Morale.WorkerMoraleRules.IncidentSignificance (0..6)
    public static readonly IReadOnlyList<WorkerOption> SignificanceOptions =
    [
        new(0, "Insignificant (0 pts / 0d)"),
        new(1, "Minor (±2 pts / 14d)"),
        new(2, "Moderate (±5 pts / 30d)"),
        new(3, "Significant (±10 pts / 60d)"),
        new(4, "Major (±20 pts / 90d)"),
        new(5, "Exceptional (±35 pts / 180d)"),
        new(6, "Phenomenal (±50 pts / 365d)")
    ];

    // Matches PWR.Gameplay.Morale.MoraleManagementRules.MoraleSeriousAction
    public static readonly IReadOnlyList<WorkerOption> SeriousActionOptions =
    [
        new(0, "None"),
        new(1, "Informal Complaint"),
        new(2, "Formal Complaint"),
        new(3, "Demand Resolution"),
        new(4, "Release Request"),
        new(5, "Notice"),
        new(6, "Sit Out")
    ];

    // Matches PWR.Gameplay.Morale.MoraleSourceRules.MoraleCircumstance & dynamic sources
    private static readonly Dictionary<int, IReadOnlyList<CircumstanceOption>> CircumstancesByType = new()
    {
        [1] = // Booking
        [
            new(0, "(General Booking)", 0, 0),
            new(1, "Minor Objection (-2)", -2, 1),
            new(2, "Reluctant Acceptance (-5)", -5, 2),
            new(3, "Strong Objection (-10)", -10, 3),
            new(4, "Serious Objection (-20)", -20, 4),
            new(5, "Forced Burial / Humiliation (-35)", -35, 5),
            new(6, "Requested Opportunity (+5)", 5, 2),
            new(7, "Requested Character Development (+5)", 5, 2),
            new(8, "Accepted Suggestion (+10)", 10, 3),
            new(9, "Desired Career Opportunity (+20)", 20, 4)
        ],
        [2] = // Storyline
        [
            new(0, "(General Storyline)", 0, 0),
            new(1, "Requested Involvement (+5)", 5, 2),
            new(2, "Requested Partner (+5)", 5, 2),
            new(3, "Requested Direction (+10)", 10, 3),
            new(4, "Accepted Suggestion (+10)", 10, 3),
            new(5, "Desired Opportunity (+20)", 20, 4),
            new(6, "Unhappy Role (-5)", -5, 2),
            new(7, "Rejected Suggestion (-5)", -5, 2),
            new(8, "Unwanted Removal (-10)", -10, 3),
            new(9, "Unwanted Direction (-10)", -10, 3),
            new(10, "Desired Story Abandoned (-20)", -20, 4)
        ],
        [3] = // Push & Omissions
        [
            new(0, "(General Push / Omission)", 0, 0),
            new(1, "Push Dissatisfied (-2)", -2, 1),
            new(2, "Deserves Opportunity (-5)", -5, 2),
            new(3, "Overlooked (-10)", -10, 3),
            new(4, "Held Back (-20)", -20, 4),
            new(5, "Ordinary Live Omission (0)", 0, 0),
            new(6, "Television Omission (-2)", -2, 1),
            new(7, "Major Event Omission (-5)", -5, 2),
            new(8, "Prestigious Event Omission (-10)", -10, 3),
            new(9, "Season Finale Omission (-20)", -20, 4)
        ],
        [4] = // Gimmick, Turns & Signatures
        [
            new(0, "(General Gimmick / Turn)", 0, 0),
            new(1, "Gimmick Stale (-2)", -2, 1),
            new(2, "Gimmick Very Stale (-5)", -5, 2),
            new(3, "Strong Freshness Grievance (-10)", -10, 3),
            new(4, "Routine Agreed Change (0)", 0, 0),
            new(5, "Requested Adjustment (+2)", 2, 1),
            new(6, "Requested Replacement (+5)", 5, 2),
            new(7, "Accepted Idea (+10)", 10, 3),
            new(8, "Unwanted Minor Adjustment (-2)", -2, 1),
            new(9, "Unwanted Major Adjustment (-5)", -5, 2),
            new(10, "Unwanted Replacement (-10)", -10, 3),
            new(11, "Strongly Opposed Replacement (-20)", -20, 4),
            new(12, "Requested Turn (+5)", 5, 2),
            new(13, "Unwanted Turn (-5)", -5, 2),
            new(14, "Strong Turn Objection (-10)", -10, 3),
            new(15, "Forced Turn (-20)", -20, 4),
            new(16, "Requested Signature Revival (+10)", 10, 3),
            new(17, "Agreed Signature Retirement (0)", 0, 0),
            new(18, "Unwanted Signature Retirement (-20)", -20, 4),
            new(19, "Serious Signature Retirement Objection (-35)", -35, 5)
        ],
        [5] = // Employment & Compensation
        [
            new(0, "(General Employment)", 0, 0),
            new(1, "Routine Agreement (0)", 0, 0),
            new(2, "Requested Improvement (+5)", 5, 2),
            new(3, "Substantial Raise (+10)", 10, 3),
            new(4, "Desired Arrangement (+20)", 20, 4),
            new(5, "Dissatisfied Compensation (-5)", -5, 2),
            new(6, "Underpaid / Workload (-10)", -10, 3),
            new(7, "Strong Dissatisfaction (-20)", -20, 4),
            new(8, "Travel Violation (-5)", -5, 2),
            new(9, "Unpaid Bonus (-10)", -10, 3),
            new(10, "Missed Wages (-20)", -20, 4),
            new(11, "Serious Breach (-35)", -35, 5),
            new(12, "Deliberate Breach (-50)", -50, 6)
        ],
        [6] = // Personal
        [
            new(0, "(General Personal)", 0, 0),
            new(1, "Positive Interaction (+2)", 2, 1),
            new(2, "Friendship (+5)", 5, 2),
            new(3, "Reconciliation (+10)", 10, 3),
            new(4, "Minor Disagreement (-2)", -2, 1),
            new(5, "Serious Argument (-5)", -5, 2),
            new(6, "Friendship Breakdown (-10)", -10, 3),
            new(7, "Betrayal (-20)", -20, 4),
            new(8, "Severe Conflict (-35)", -35, 5)
        ],
        [7] = // Romantic
        [
            new(0, "(General Romantic)", 0, 0),
            new(1, "Romantic Relationship (+5)", 5, 2),
            new(2, "Engagement (+20)", 20, 4),
            new(3, "Marriage (+35)", 35, 5),
            new(4, "Amicable Separation (-2)", -2, 1),
            new(5, "Unwanted Breakup (-20)", -20, 4),
            new(6, "Infidelity (-35)", -35, 5),
            new(7, "Unwanted Divorce (-35)", -35, 5)
        ],
        [8] = // Professional & Mentoring
        [
            new(0, "(General Professional)", 0, 0),
            new(1, "Respect (+2)", 2, 1),
            new(2, "Trusted Partnership (+5)", 5, 2),
            new(3, "Assistance (+5)", 5, 2),
            new(4, "Disagreement (-2)", -2, 1),
            new(5, "Distrust (-5)", -5, 2),
            new(6, "Betrayal (-20)", -20, 4),
            new(7, "Mentoring (+5)", 5, 2),
            new(8, "Hired Mentor (+10)", 10, 3),
            new(9, "Protégé Accomplishment (+10)", 10, 3),
            new(10, "Released Mentor (-10)", -10, 3),
            new(11, "Mentoring Breakdown (-10)", -10, 3)
        ],
        [9] = // Relationship (Hire)
        [
            new(0, "(General Hire Reaction)", 0, 0),
            new(1, "Respect (+2)", 2, 1),
            new(2, "Friendship (+5)", 5, 2),
            new(3, "Strong Friendship (+10)", 10, 3),
            new(4, "Best Friends (+20)", 20, 4),
            new(5, "Loyalty (+10)", 10, 3),
            new(6, "Dislike (-2)", -2, 1),
            new(7, "Strong Dislike (-5)", -5, 2),
            new(8, "Hatred (-10)", -10, 3),
            new(9, "Bitter Rivals (-20)", -20, 4),
            new(10, "Distant Relative (+2)", 2, 1),
            new(11, "Close Relative (+5)", 5, 2),
            new(12, "Immediate Family (+10)", 10, 3),
            new(13, "Dating (+10)", 10, 3),
            new(14, "Engaged / Married (+20)", 20, 4)
        ],
        [10] = // Relationship (Release)
        [
            new(0, "(General Release Reaction)", 0, 0),
            new(1, "Friendship (-2)", -2, 1),
            new(2, "Strong Friendship (-5)", -5, 2),
            new(3, "Best Friends (-10)", -10, 3),
            new(4, "Loyalty (-10)", -10, 3),
            new(5, "Dislike (+2)", 2, 1),
            new(6, "Strong Dislike (+5)", 5, 2),
            new(7, "Hatred (+10)", 10, 3),
            new(8, "Bitter Rivals (+20)", 20, 4),
            new(9, "Close Family (-10)", -10, 3),
            new(10, "Romantic Partner (-20)", -20, 4)
        ],
        [11] = // Discipline
        [
            new(0, "(General Discipline)", 0, 0),
            new(1, "Understanding (+5)", 5, 2),
            new(2, "Leniency (+2)", 2, 1),
            new(3, "Accepted Responsibility (0)", 0, 0),
            new(4, "Reluctant (-2)", -2, 1),
            new(5, "Excessive (-5)", -5, 2),
            new(6, "Unfair (-10)", -10, 3),
            new(7, "Targeted (-20)", -20, 4),
            new(8, "Severe Mistreatment (-35)", -35, 5),
            new(9, "Satisfied Response (+2)", 2, 1),
            new(10, "Defended (+5)", 5, 2),
            new(11, "Appropriate Serious Response (+10)", 10, 3),
            new(12, "Inadequate Response (-5)", -5, 2),
            new(13, "Ignored Misconduct (-10)", -10, 3),
            new(14, "Permitted Mistreatment (-20)", -20, 4),
            new(15, "Minor Favouritism (-2)", -2, 1),
            new(16, "Inconsistent Punishment (-5)", -5, 2),
            new(17, "Preferential Treatment (-10)", -10, 3),
            new(18, "Systematic Mistreatment (-20)", -20, 4)
        ],
        [12] = // Leave
        [
            new(0, "(General Leave)", 0, 0),
            new(1, "Accepted Postponement (0)", 0, 0),
            new(2, "Minor Disappointment (-2)", -2, 1),
            new(3, "Rejected Reasonable Request (-5)", -5, 2),
            new(4, "Repeated Workload Rejection (-10)", -10, 3),
            new(5, "Serious Personal Refusal (-20)", -20, 4),
            new(6, "Disregarded Welfare (-35)", -35, 5),
            new(7, "Forced Unpaid Leave (-10)", -10, 3),
            new(8, "Paid Leave Granted (+2 to +35)", 10, 3)
        ],
        [13] = // Injury
        [
            new(0, "(General Injury)", 0, 0),
            new(1, "Accident Without Resentment (0)", 0, 0),
            new(2, "Serious Frustration (-5)", -5, 2),
            new(3, "Negligence (-10)", -10, 3),
            new(4, "Unsafe Decision (-20)", -20, 4),
            new(5, "Disregarded Injury (-35)", -35, 5),
            new(6, "Successful Surgery (+5)", 5, 2),
            new(7, "Unsuccessful Surgery (-5)", -5, 2),
            new(8, "Extended Recovery (-10)", -10, 3)
        ],
        [14] = // Development
        [
            new(0, "(General Development)", 0, 0),
            new(1, "Appreciates Opportunity (+2)", 2, 1),
            new(2, "Requested Assignment (+5)", 5, 2),
            new(3, "Reluctant Assignment (-2)", -2, 1),
            new(4, "Demotion (-10)", -10, 3),
            new(5, "Established Objection (-20)", -20, 4),
            new(6, "Deliberately Undermined (-35)", -35, 5),
            new(7, "Ready for Main Roster (-5)", -5, 2),
            new(8, "Overlooked (-10)", -10, 3),
            new(9, "Prevented Advancement (-20)", -20, 4),
            new(10, "Welcomed Call-Up (+5)", 5, 2),
            new(11, "Requested Call-Up (+10)", 10, 3),
            new(12, "Highly Anticipated Call-Up (+20)", 20, 4),
            new(13, "Prefer Developmental (-5)", -5, 2),
            new(14, "Unwanted Cancellation (-5)", -5, 2),
            new(15, "Repeated Cancellation (-20)", -20, 4),
            new(16, "Requested Training (+5)", 5, 2),
            new(17, "Insulting Training (-5)", -5, 2),
            new(18, "Strong Training Objection (-10)", -10, 3),
            new(19, "Preferred Position Lost (-10)", -10, 3)
        ],
        [15] = // Appointment
        [
            new(0, "(General Appointment)", 0, 0),
            new(1, "Appreciates Responsibility (+2)", 2, 1),
            new(2, "Requested Appointment (+5)", 5, 2),
            new(3, "Strongly Desired (+10)", 10, 3),
            new(4, "Significant Advancement (+20)", 20, 4),
            new(5, "Career Ambition (+35)", 35, 5),
            new(6, "Desired Rejection (-5)", -5, 2),
            new(7, "Overlooked (-10)", -10, 3),
            new(8, "Deliberate Exclusion (-20)", -20, 4),
            new(9, "Pressured Resignation (-10)", -10, 3),
            new(10, "Welcomed Figurehead (+20)", 20, 4),
            new(11, "Desired Figurehead (+35)", 35, 5),
            new(12, "Unwanted Figurehead Removal (-20)", -20, 4),
            new(13, "Established Figurehead Replacement (-35)", -35, 5),
            new(14, "Professional Jealousy (-5)", -5, 2),
            new(15, "Preferential Treatment (-10)", -10, 3),
            new(16, "Political Exclusion (-20)", -20, 4)
        ],
        [16] = // Management Feedback
        [
            new(0, "(General Feedback)", 0, 0),
            new(1, "Good Performance Praise (+2)", 2, 1),
            new(2, "Exceptional Performance Praise (+5)", 5, 2),
            new(3, "Outstanding Contribution Praise (+10)", 10, 3),
            new(4, "Disappointed Criticism (-2)", -2, 1),
            new(5, "Unfair Criticism (-5)", -5, 2),
            new(6, "Undermined (-10)", -10, 3),
            new(7, "Humiliated (-20)", -20, 4),
            new(8, "Appreciates Support (+2)", 2, 1),
            new(9, "Meaningful Reassurance (+5)", 5, 2),
            new(10, "Unsupported Reassurance (-5)", -5, 2),
            new(11, "Sincere Apology (+2)", 2, 1),
            new(12, "Insincere Apology (-2)", -2, 1),
            new(13, "Inspired / Motivated (+5)", 5, 2),
            new(14, "Exceptional Inspiration (+10)", 10, 3)
        ],
        [17] = // Release Request
        [
            new(0, "(General Release Request)", 0, 0),
            new(1, "Accepted Explanation (0)", 0, 0),
            new(2, "Reluctant Refusal (-5)", -5, 2),
            new(3, "Strong Objection (-10)", -10, 3),
            new(4, "Serious Grievance Refusal (-20)", -20, 4)
        ],
        [18] = // Video Games
        [
            new(0, "(General Video Game)", 0, 0),
            new(1, "Featured in Video Game (+2)", 2, 1),
            new(2, "Video Game Cover Star (+10)", 10, 3),
            new(3, "Prestigious Sole Cover Star (+20)", 20, 4)
        ],
        [19] = // Performance (Match / Angle)
        [
            new(0, "(General Performance)", 0, 0),
            new(1, "Very Poor Performance (<20, -10)", -10, 3),
            new(2, "Poor Performance (<40, -5)", -5, 2),
            new(3, "Great Performance (90–94, +2)", 2, 1),
            new(4, "Outstanding Performance (95+, +5)", 5, 2)
        ],
        [20] = // Championship
        [
            new(0, "(General Championship)", 0, 0),
            new(1, "Title Victory — Low Prestige (+2)", 2, 1),
            new(2, "Title Victory — Mid Prestige (+5)", 5, 2),
            new(3, "Title Victory — High Prestige (+10)", 10, 3),
            new(4, "Title Victory — Major Prestige (+20)", 20, 4),
            new(5, "Title Victory — Elite Prestige (+35)", 35, 5),
            new(6, "Title Loss — Low Prestige (-2)", -2, 1),
            new(7, "Title Loss — Mid Prestige (-5)", -5, 2),
            new(8, "Title Loss — High Prestige (-10)", -10, 3),
            new(9, "Title Loss — Elite Prestige (-20)", -20, 4)
        ],
        [21] = // Sustained Momentum
        [
            new(0, "(Neutral Momentum)", 0, 0),
            new(1, "Ice Cold (-10)", -10, 3),
            new(2, "Very Cold (-5)", -5, 2),
            new(3, "Cold (-2)", -2, 1),
            new(4, "Hot (+2)", 2, 1),
            new(5, "Red Hot (+5)", 5, 2),
            new(6, "White Hot (+10)", 10, 3)
        ],
        [22] = // Perception / Push Change
        [
            new(0, "(General Perception / Push)", 0, 0),
            new(1, "Minor Rise (+5)", 5, 2),
            new(2, "Major Rise (+10)", 10, 3),
            new(3, "Main Event / Massive Rise (+20)", 20, 4),
            new(4, "Minor Drop (-5)", -5, 2),
            new(5, "Major Drop (-10)", -10, 3),
            new(6, "Lost Main Event / Massive Drop (-20)", -20, 4)
        ],
        [23] = // Discretionary Bonus
        [
            new(0, "(General Bonus)", 0, 0),
            new(1, "Small Bonus (+2)", 2, 1),
            new(2, "Moderate Bonus (+5)", 5, 2),
            new(3, "Generous Bonus (+10)", 10, 3),
            new(4, "Large Bonus (+20)", 20, 4),
            new(5, "Huge Bonus (+35)", 35, 5),
            new(6, "Massive Bonus (+50)", 50, 6)
        ],
        [24] = // Promise (Fulfilled / Broken)
        [
            new(0, "(General Promise)", 0, 0),
            new(1, "Fulfilled Minor Promise (+2)", 2, 1),
            new(2, "Fulfilled Moderate Promise (+5)", 5, 2),
            new(3, "Fulfilled Significant Promise (+10)", 10, 3),
            new(4, "Fulfilled Major Promise (+20)", 20, 4),
            new(5, "Broken Minor Promise (-5)", -5, 2),
            new(6, "Broken Moderate Promise (-10)", -10, 3),
            new(7, "Broken Significant Promise (-20)", -20, 4),
            new(8, "Broken Major Promise (-35)", -35, 5),
            new(9, "Broken Exceptional Promise (-50)", -50, 6)
        ],
        [25] = // Locker Room Isolation
        [
            new(0, "(General Isolation)", 0, 0),
            new(1, "Isolated (2–3 Negative Colleagues, -5)", -5, 2),
            new(2, "Severely Isolated (4+ Negative Colleagues, -10)", -10, 3)
        ],
        [26] = // Company Size / Countdown
        [
            new(0, "(General Company Event)", 0, 0),
            new(1, "Company Size Increased (+10)", 10, 3),
            new(2, "Company Size Decreased (-10)", -10, 3),
            new(3, "Countdown Programme Boost (+4)", 4, 2),
            new(4, "Countdown Programme Drop (-5)", -5, 2)
        ]
    };

    private readonly string _databasePath;
    private readonly Action _back;
    private int? _uid;
    private string _recordName = "";
    private int _selectedWorkerUid;
    private int _selectedCompanyUid;
    private int _moraleType = 1;
    private int _level1 = 5; // Neutral (55)
    private int _level2 = 2; // Moderate (±5 / 30d)
    private int _level3 = 0; // Specific circumstance
    private int _level4 = 0; // None (MoraleSeriousAction)
    private DateTime? _moraleDate;
    private string _showName = "";
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";
    private IReadOnlyList<WorkerOption> _circumstanceOptions = [];

    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> MoraleTypes => MoraleTypeOptions;
    public IReadOnlyList<WorkerOption> MoraleClasses => MoraleClassOptions;
    public IReadOnlyList<WorkerOption> Significances => SignificanceOptions;
    public IReadOnlyList<WorkerOption> SeriousActions => SeriousActionOptions;

    public IReadOnlyList<WorkerOption> CircumstanceOptions
    {
        get => _circumstanceOptions;
        private set => Set(ref _circumstanceOptions, value);
    }

    public int? Uid
    {
        get => _uid;
        private set
        {
            if (Set(ref _uid, value))
            {
                OnPropertyChanged(nameof(IsExistingRecord));
                OnPropertyChanged(nameof(ScreenSubtitle));
            }
        }
    }

    public bool IsExistingRecord => _uid.HasValue && _uid.Value > 0;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING MORALE #{_uid}" : "NEW STARTING MORALE";

    public string RecordName
    {
        get => _recordName;
        set { if (Set(ref _recordName, value ?? "")) MarkDirty(); }
    }

    public int SelectedWorkerUid
    {
        get => _selectedWorkerUid;
        set { if (Set(ref _selectedWorkerUid, value)) MarkDirty(); }
    }

    public int SelectedCompanyUid
    {
        get => _selectedCompanyUid;
        set { if (Set(ref _selectedCompanyUid, value)) MarkDirty(); }
    }

    public int MoraleType
    {
        get => _moraleType;
        set
        {
            if (!Set(ref _moraleType, value)) return;
            RefreshCircumstances(resetSelection: !_isLoading);
            OnPropertyChanged(nameof(GameplaySummary));
            MarkDirty();
        }
    }

    /// <summary>Stored in [Level 1]: MoraleClass (0 = Furious .. 9 = Ecstatic).</summary>
    public int Level1
    {
        get => _level1;
        set
        {
            var clamped = Math.Clamp(value, 0, 9);
            if (Set(ref _level1, clamped))
            {
                OnPropertyChanged(nameof(GameplaySummary));
                OnPropertyChanged(nameof(ConsequenceSummary));
                MarkDirty();
            }
        }
    }

    /// <summary>Stored in [Level 2]: IncidentSignificance (0 = Insignificant .. 6 = Phenomenal).</summary>
    public int Level2
    {
        get => _level2;
        set
        {
            var clamped = Math.Clamp(value, 0, 6);
            if (Set(ref _level2, clamped))
            {
                OnPropertyChanged(nameof(GameplaySummary));
                MarkDirty();
            }
        }
    }

    /// <summary>Stored in [Level 3]: Specific circumstance code within the selected MoraleType.</summary>
    public int Level3
    {
        get => _level3;
        set
        {
            var clamped = Math.Clamp(value, 0, 255);
            if (!Set(ref _level3, clamped)) return;
            if (!_isLoading && CircumstancesByType.TryGetValue(_moraleType, out var list))
            {
                var match = list.FirstOrDefault(c => c.Code == clamped);
                if (match is not null && match.Code > 0)
                {
                    _level2 = match.SuggestedSignificance;
                    OnPropertyChanged(nameof(Level2));
                }
            }
            OnPropertyChanged(nameof(GameplaySummary));
            MarkDirty();
        }
    }

    /// <summary>Stored in [Level 4]: MoraleSeriousAction (0 = None .. 6 = Sit Out).</summary>
    public int Level4
    {
        get => _level4;
        set
        {
            var clamped = Math.Clamp(value, 0, 6);
            if (Set(ref _level4, clamped))
            {
                OnPropertyChanged(nameof(ConsequenceSummary));
                MarkDirty();
            }
        }
    }

    public DateTime? MoraleDate
    {
        get => _moraleDate;
        set { if (Set(ref _moraleDate, value)) MarkDirty(); }
    }

    public string ShowName
    {
        get => _showName;
        set { if (Set(ref _showName, value ?? "")) MarkDirty(); }
    }

    public string GameplaySummary
    {
        get
        {
            var cls = MoraleClassOptions.FirstOrDefault(o => o.Code == _level1)?.Label ?? "Neutral (55)";
            var sig = SignificanceOptions.FirstOrDefault(o => o.Code == _level2)?.Label ?? "Moderate (±5 pts / 30d)";
            var cat = MoraleTypeOptions.FirstOrDefault(o => o.Code == _moraleType)?.Label ?? "Booking";
            var circ = _circumstanceOptions.FirstOrDefault(o => o.Code == _level3)?.Label ?? "(General)";
            return $"Class: {cls}  •  Significance: {sig}\nSource: {cat} — {circ}";
        }
    }

    public string ConsequenceSummary
    {
        get
        {
            var action = SeriousActionOptions.FirstOrDefault(o => o.Code == _level4)?.Label ?? "None";
            var risk = _level1 switch
            {
                0 => "Furious: 1d threshold, 30% release / 85% intervention, Sit Out eligible",
                1 => "Miserable: 7d threshold, 15% release / 60% intervention, Notice eligible",
                2 => "Very Unhappy: 14d threshold, 5% release / 35% intervention",
                3 => "Unhappy: 14d threshold, 15% intervention (Formal Complaint)",
                4 => "Discontent: 30d threshold, 5% intervention (Informal Complaint)",
                _ => "Neutral or Positive: No negative morale consequences"
            };
            return $"Active Action: {action}\n{risk}";
        }
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public StartingMoraleEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Workers = LoadWorkers();
        Companies = LoadCompanies();

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(RequestBack);

        RefreshCircumstances(resetSelection: false);

        if (recordKey is not null
            && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedUid)
            && parsedUid > 0)
        {
            LoadRecord(parsedUid);
        }
        else
        {
            ResetForNewEntry();
        }
    }

    private void RefreshCircumstances(bool resetSelection)
    {
        if (!CircumstancesByType.TryGetValue(_moraleType, out var items))
            items = [new CircumstanceOption(0, "(General)", 0, 0)];

        CircumstanceOptions = items.Select(c => new WorkerOption(c.Code, c.Label)).ToArray();

        if (resetSelection || CircumstanceOptions.All(o => o.Code != _level3))
        {
            _level3 = CircumstanceOptions[0].Code ?? 0;
            OnPropertyChanged(nameof(Level3));
        }
    }

    private void MarkDirty()
    {
        if (!_isLoading) _isDirty = true;
    }

    private OleDbConnection OpenConnection(bool readOnly)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _databasePath
        };
        if (readOnly) builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private IReadOnlyList<WorkerOption> LoadWorkers()
    {
        var list = new List<WorkerOption> { new(0, "(Select Worker)") };
        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var uid = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            var name = reader.IsDBNull(1) ? $"Worker #{uid}" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"Worker #{uid}";
            list.Add(new WorkerOption(uid, name));
        }
        return list.ToArray();
    }

    private IReadOnlyList<WorkerOption> LoadCompanies()
    {
        var list = new List<WorkerOption> { new(0, "None (General)") };
        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var uid = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            var name = reader.IsDBNull(1) ? $"Company #{uid}" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"Company #{uid}";
            list.Add(new WorkerOption(uid, name));
        }
        return list.ToArray();
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [Record Name], [WorkerUID], [FedUID], [MoraleType],
                       [Level 1], [Level 2], [Level 3], [Level 4], [MoraleDate], [ShowName]
                FROM [tblStartingMorale]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("?", uid);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                ResetForNewEntry();
                Status = $"Starting Morale #{uid} was not found. Creating a new record.";
                return;
            }

            Uid = uid;
            _recordName = reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "";
            _selectedWorkerUid = reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            _selectedCompanyUid = reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture);
            _moraleType = reader.IsDBNull(4) ? 1 : Math.Clamp(Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture), 1, 26);
            _level1 = reader.IsDBNull(5) ? 5 : Math.Clamp(Convert.ToInt32(reader.GetValue(5), CultureInfo.InvariantCulture), 0, 9);
            _level2 = reader.IsDBNull(6) ? 2 : Math.Clamp(Convert.ToInt32(reader.GetValue(6), CultureInfo.InvariantCulture), 0, 6);
            _level3 = reader.IsDBNull(7) ? 0 : Math.Clamp(Convert.ToInt32(reader.GetValue(7), CultureInfo.InvariantCulture), 0, 255);
            _level4 = reader.IsDBNull(8) ? 0 : Math.Clamp(Convert.ToInt32(reader.GetValue(8), CultureInfo.InvariantCulture), 0, 6);
            _moraleDate = reader.IsDBNull(9) ? null : Convert.ToDateTime(reader.GetValue(9), CultureInfo.InvariantCulture);
            _showName = reader.IsDBNull(10) ? "" : Convert.ToString(reader.GetValue(10), CultureInfo.InvariantCulture) ?? "";

            RefreshCircumstances(resetSelection: false);
            NotifyAllFields();
            _isDirty = false;
            Status = $"Loaded Starting Morale #{uid}.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void ResetForNewEntry()
    {
        _isLoading = true;
        try
        {
            Uid = null;
            _recordName = "";
            _selectedWorkerUid = 0;
            _selectedCompanyUid = 0;
            _moraleType = 1;
            _level1 = 5; // Neutral (55)
            _level2 = 2; // Moderate (±5 / 30d)
            _level3 = 0;
            _level4 = 0; // None
            _moraleDate = DateTime.Today;
            _showName = "";

            RefreshCircumstances(resetSelection: true);
            NotifyAllFields();
            _isDirty = false;
            Status = "Ready to create a new Starting Morale record.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void NotifyAllFields()
    {
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(SelectedWorkerUid));
        OnPropertyChanged(nameof(SelectedCompanyUid));
        OnPropertyChanged(nameof(MoraleType));
        OnPropertyChanged(nameof(Level1));
        OnPropertyChanged(nameof(Level2));
        OnPropertyChanged(nameof(Level3));
        OnPropertyChanged(nameof(Level4));
        OnPropertyChanged(nameof(MoraleDate));
        OnPropertyChanged(nameof(ShowName));
        OnPropertyChanged(nameof(GameplaySummary));
        OnPropertyChanged(nameof(ConsequenceSummary));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (_selectedWorkerUid <= 0)
        {
            PwrMessageBox.ShowWarning("Please select a Worker before saving.", "Missing Worker");
            return;
        }

        var workerLabel = Workers.FirstOrDefault(w => w.Code == _selectedWorkerUid)?.Label ?? $"Worker #{_selectedWorkerUid}";
        var moraleLabel = MoraleTypeOptions.FirstOrDefault(m => m.Code == _moraleType)?.Label ?? "Morale";
        var finalRecordName = string.IsNullOrWhiteSpace(_recordName)
            ? $"{workerLabel} - {moraleLabel}"
            : _recordName.Trim();

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblStartingMorale]
                    SET [Record Name] = ?,
                        [WorkerUID] = ?,
                        [FedUID] = ?,
                        [MoraleType] = ?,
                        [Level 1] = ?,
                        [Level 2] = ?,
                        [Level 3] = ?,
                        [Level 4] = ?,
                        [MoraleDate] = ?,
                        [ShowName] = ?
                    WHERE [UID] = ?
                    """;
                AddParameters(cmd, finalRecordName);
                cmd.Parameters.AddWithValue("?", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = GetNextUid(connection);
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblStartingMorale]
                        ([UID], [Record Name], [WorkerUID], [FedUID], [MoraleType],
                         [Level 1], [Level 2], [Level 3], [Level 4], [MoraleDate], [ShowName])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.AddWithValue("?", nextUid);
                AddParameters(cmd, finalRecordName);
                cmd.ExecuteNonQuery();
                Uid = nextUid;
            }

            _recordName = finalRecordName;
            OnPropertyChanged(nameof(RecordName));
            _isDirty = false;
            Status = $"Saved Starting Morale '{finalRecordName}'.";

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved '{finalRecordName}'. Ready for next entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to save Starting Morale:\n{ex.Message}", "Save Error");
        }
    }

    private void AddParameters(OleDbCommand cmd, string finalRecordName)
    {
        cmd.Parameters.AddWithValue("?", finalRecordName);
        cmd.Parameters.AddWithValue("?", _selectedWorkerUid);
        cmd.Parameters.AddWithValue("?", _selectedCompanyUid);
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_moraleType, 0, 255));
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_level1, 0, 255));
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_level2, 0, 255));
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_level3, 0, 255));
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_level4, 0, 255));
        cmd.Parameters.AddWithValue("?", _moraleDate.HasValue ? _moraleDate.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("?", string.IsNullOrWhiteSpace(_showName) ? DBNull.Value : _showName.Trim());
    }

    private static int GetNextUid(OleDbConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblStartingMorale]";
        var result = cmd.ExecuteScalar();
        return result is null || result == DBNull.Value
            ? 1
            : Convert.ToInt32(result, CultureInfo.InvariantCulture) + 1;
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Starting Morale '{_recordName}'?", "Delete Starting Morale"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblStartingMorale] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("?", _uid!.Value);
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to delete Starting Morale:\n{ex.Message}", "Delete Error");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Starting Morale record?", "Unsaved Changes"))
            return;
        _back();
    }
}