using System.Text.RegularExpressions;

namespace YasiruMotorsPOS.Core;

public static class Validators
{
    private static readonly Regex PhoneRx = new Regex(@"^\+?[0-9]{9,12}$", RegexOptions.Compiled);
    private static readonly Regex EmailRx = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    public static string CleanPhone(string s) =>
        new string((s ?? "").Where(ch => char.IsDigit(ch) || ch == '+').ToArray());

    public static bool IsPhone(string s) => PhoneRx.IsMatch(CleanPhone(s));
    public static bool IsEmail(string s) => EmailRx.IsMatch((s ?? "").Trim());

    public static bool TryMoney(string s, out decimal value)
    {
        s = (s ?? "").Replace(",", "").Trim();
        if (s.Length == 0) { value = 0; return true; }
        return decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out value) && value >= 0;
    }

    public static decimal Money(string s) => TryMoney(s, out var v) ? v : 0m;
}

/// <summary>Collects validation messages and shows them together.</summary>
public sealed class ValidationList
{
    private readonly List<string> _errors = new List<string>();
    private Control _firstControl;

    public void Required(Control c, string fieldName)
    {
        var empty = c switch
        {
            ComboBox cb => cb.SelectedIndex < 0 && string.IsNullOrWhiteSpace(cb.Text),
            _ => string.IsNullOrWhiteSpace(c.Text)
        };
        if (empty) Add(c, $"{fieldName} is required.");
    }

    public void RequiredSelection(ComboBox c, string fieldName)
    {
        if (c.SelectedValue == null) Add(c, $"Please select a {fieldName}.");
    }

    public void Add(Control c, string message)
    {
        _errors.Add(message);
        if (_firstControl == null) _firstControl = c;
    }

    public bool Ok
    {
        get
        {
            if (_errors.Count == 0) return true;
            MessageBox.Show("Please correct the following:\n\n• " + string.Join("\n• ", _errors),
                "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            _firstControl?.Focus();
            return false;
        }
    }
}
