namespace YasiruMotorsPOS.UI;

public static class Theme
{
    public static readonly Color Sidebar = Color.FromArgb(15, 23, 42);
    public static readonly Color SidebarHover = Color.FromArgb(30, 41, 59);
    public static readonly Color SidebarText = Color.FromArgb(203, 213, 225);
    public static readonly Color Background = Color.FromArgb(241, 245, 249);
    public static readonly Color Surface = Color.White;
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static readonly Color Text = Color.FromArgb(15, 23, 42);
    public static readonly Color Muted = Color.FromArgb(100, 116, 139);

    public static readonly Color Primary = Color.FromArgb(37, 99, 235);
    public static readonly Color Accent = Color.FromArgb(220, 38, 38);     // Yasiru Motors red
    public static readonly Color Success = Color.FromArgb(22, 163, 74);
    public static readonly Color Warning = Color.FromArgb(217, 119, 6);
    public static readonly Color Danger = Color.FromArgb(220, 38, 38);
    public static readonly Color Neutral = Color.FromArgb(71, 85, 105);
    public static readonly Color Purple = Color.FromArgb(124, 58, 237);
    public static readonly Color Teal = Color.FromArgb(13, 148, 136);

    public static readonly Color GridHeader = Color.FromArgb(30, 41, 59);
    public static readonly Color GridAlt = Color.FromArgb(248, 250, 252);
    public static readonly Color GridSelect = Color.FromArgb(219, 234, 254);
    public static readonly Color LowStockBack = Color.FromArgb(254, 243, 199);
    public static readonly Color OutStockBack = Color.FromArgb(254, 226, 226);

    public static readonly Color[] ChartPalette =
    {
        Color.FromArgb(37, 99, 235), Color.FromArgb(220, 38, 38), Color.FromArgb(22, 163, 74),
        Color.FromArgb(217, 119, 6), Color.FromArgb(124, 58, 237), Color.FromArgb(13, 148, 136),
        Color.FromArgb(219, 39, 119), Color.FromArgb(101, 163, 13), Color.FromArgb(234, 88, 12),
        Color.FromArgb(71, 85, 105)
    };

    public const string FontName = "Segoe UI";
    public static Font F(float size, FontStyle style = FontStyle.Regular) => new Font(FontName, size, style);

    public static readonly Font Body = F(9.75f);
    public static readonly Font BodyBold = F(9.75f, FontStyle.Bold);
    public static readonly Font Small = F(8.5f);
    public static readonly Font H1 = F(16f, FontStyle.Bold);
    public static readonly Font H2 = F(12f, FontStyle.Bold);
    public static readonly Font H3 = F(10.5f, FontStyle.Bold);
}
