namespace YasiruMotorsPOS.Printing;

/// <summary>Shared cell formatting for PDF / Excel / print output.</summary>
public static class ExportFormat
{
    public static bool IsNumeric(DataColumn c) =>
        c.DataType == typeof(decimal) || c.DataType == typeof(double) || c.DataType == typeof(float) ||
        c.DataType == typeof(int) || c.DataType == typeof(long) || c.DataType == typeof(short);

    public static string Cell(object v)
    {
        switch (v)
        {
            case null: return "";
            case DBNull _: return "";
            case decimal d: return d.ToString("N2", CultureInfo.InvariantCulture);
            case double d: return d.ToString("N2", CultureInfo.InvariantCulture);
            case float f: return f.ToString("N2", CultureInfo.InvariantCulture);
            case DateTime dt: return dt.TimeOfDay == TimeSpan.Zero ? dt.ToString("dd/MM/yyyy") : dt.ToString("dd/MM/yyyy hh:mm tt", CultureInfo.InvariantCulture);
            case bool b: return b ? "Yes" : "No";
            default: return Convert.ToString(v, CultureInfo.InvariantCulture);
        }
    }

    public static string SafeFileName(string s)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_');
    }
}
