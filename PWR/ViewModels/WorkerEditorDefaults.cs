using System;
using System.Collections.Generic;
using System.Linq;
using PWR.Editor;

namespace PWR.ViewModels;

/// <summary>
/// Editor-only defaults for new records. Never invent foreign keys, dates,
/// names, biographies, or narrative text. Existing saved data is authoritative.
/// </summary>
public static class WorkerEditorDefaults
{
    public static object? Resolve(string column, Type type,
        IReadOnlyList<WorkerOption>? approved = null)
    {
        if (type == typeof(bool)) return false;
        if (type == typeof(DateTime) || type == typeof(string)
            || type == typeof(byte[])) return null;

        // A reference must point to an actual record; do not generate an ID.
        if (approved is { Count: > 0 })
        {
            if (IsReference(column)) return null;
            return approved.FirstOrDefault(option => option.Code == 0)?.Code
                ?? approved.FirstOrDefault(option => option.Code.HasValue)?.Code;
        }
        if (IsReference(column)) return null;
        if (type == typeof(byte) || type == typeof(short) || type == typeof(int)
            || type == typeof(long) || type == typeof(float)
            || type == typeof(double) || type == typeof(decimal))
            return 0;
        return null;
    }

    private static bool IsReference(string column) =>
        column.Equals("Employer", StringComparison.OrdinalIgnoreCase)
        || column.Equals("Employee", StringComparison.OrdinalIgnoreCase)
        || column.Equals("Brand", StringComparison.OrdinalIgnoreCase)
        || column.Equals("Division", StringComparison.OrdinalIgnoreCase)
        || column.Equals("Manager", StringComparison.OrdinalIgnoreCase)
        || column.Equals("Hometown", StringComparison.OrdinalIgnoreCase)
        || column.Equals("Moveset", StringComparison.OrdinalIgnoreCase);
}
