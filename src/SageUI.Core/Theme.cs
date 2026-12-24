namespace SageUI;

/// <summary>
/// Visual design tokens: palette colors, font sizes and control metrics. Widgets read these
/// while rendering, so swapping the theme re-skins the whole application.
/// </summary>
public sealed class Theme
{
    // ── Palette ──────────────────────────────────────────────────────────────

    /// <summary>Window background.</summary>
    public Color Background { get; set; } = Color.FromHex("#1E1F22");

    /// <summary>Default control surface (buttons, inputs, bars).</summary>
    public Color Surface { get; set; } = Color.FromHex("#2A2C31");

    /// <summary>Surface color while a control is hovered.</summary>
    public Color SurfaceHover { get; set; } = Color.FromHex("#34373D");

    /// <summary>Surface color while a control is pressed.</summary>
    public Color SurfaceActive { get; set; } = Color.FromHex("#3D4046");

    /// <summary>Border color of controls.</summary>
    public Color Border { get; set; } = Color.FromHex("#3E4149");

    /// <summary>Primary text color.</summary>
    public Color Text { get; set; } = Color.FromHex("#E8EAED");

    /// <summary>Secondary/muted text color.</summary>
    public Color TextMuted { get; set; } = Color.FromHex("#9AA0A6");

    /// <summary>Accent used for primary buttons, selection and focus.</summary>
    public Color Accent { get; set; } = Color.FromHex("#4C8D5B");

    /// <summary>Accent color while hovered.</summary>
    public Color AccentHover { get; set; } = Color.FromHex("#5AA26A");

    /// <summary>Text drawn on top of accent fills.</summary>
    public Color AccentText { get; set; } = Color.White;

    /// <summary>Danger color (destructive actions, error states).</summary>
    public Color Danger { get; set; } = Color.FromHex("#D64545");

    /// <summary>Success color.</summary>
    public Color Success { get; set; } = Color.FromHex("#3FA36B");

    /// <summary>Warning color.</summary>
    public Color Warning { get; set; } = Color.FromHex("#E0A63A");

    /// <summary>Selection highlight inside text inputs.</summary>
    public Color Selection { get; set; } = Color.FromHex("#3A5A44");

    /// <summary>Translucent shadow used behind dialogs and popups.</summary>
    public Color Shadow { get; set; } = Color.FromHex("#000000");

    /// <summary>Tooltip background.</summary>
    public Color TooltipBackground { get; set; } = Color.FromHex("#111214");

    /// <summary>Tooltip text color.</summary>
    public Color TooltipText { get; set; } = Color.FromHex("#E8EAED");

    // ── Typography ───────────────────────────────────────────────────────────

    /// <summary>Font family request; empty means the platform default stack.</summary>
    public string FontFamily { get; set; } = "";

    /// <summary>Default text size for body content.</summary>
    public double BodyFontSize { get; set; } = 14;

    /// <summary>Small text size (captions, status bar).</summary>
    public double SmallFontSize { get; set; } = 12;

    /// <summary>Large text size (dialog headings).</summary>
    public double LargeFontSize { get; set; } = 18;

    /// <summary>Header text size (H1).</summary>
    public double HeaderFontSize { get; set; } = 24;

    /// <summary>Sub-header text size (H2).</summary>
    public double SubHeaderFontSize { get; set; } = 18;

    // ── Metrics ──────────────────────────────────────────────────────────────

    /// <summary>Default corner radius of controls.</summary>
    public double CornerRadius { get; set; } = 6;

    /// <summary>Standard height of controls such as buttons and inputs.</summary>
    public double ControlHeight { get; set; } = 34;

    /// <summary>Standard gap between items in stacks.</summary>
    public double Spacing { get; set; } = 8;

    /// <summary>Standard inner padding of controls.</summary>
    public double ControlPadding { get; set; } = 12;

    /// <summary>Standard padding of layout panels.</summary>
    public double PanelPadding { get; set; } = 12;

    /// <summary>Height of the menu bar.</summary>
    public double MenuBarHeight { get; set; } = 28;

    /// <summary>Height of status bar rows.</summary>
    public double StatusBarHeight { get; set; } = 26;

    /// <summary>Height of list rows.</summary>
    public double RowHeight { get; set; } = 28;

    /// <summary>Font used for normal body text.</summary>
    public Font BodyFont => new(BodyFontSize);

    /// <summary>Font used for small text.</summary>
    public Font SmallFont => new(SmallFontSize);

    /// <summary>Font used for headers (bold).</summary>
    public Font HeaderFont => new(HeaderFontSize, FontWeight.Bold);

    /// <summary>Font used for sub-headers (semi-bold).</summary>
    public Font SubHeaderFont => new(SubHeaderFontSize, FontWeight.SemiBold);

    /// <summary>Creates a deep copy of the theme.</summary>
    public Theme Clone() => (Theme)MemberwiseClone();

    /// <summary>Creates a copy of the theme with a changed accent color.</summary>
    public Theme WithAccent(Color accent)
    {
        var t = Clone();
        t.Accent = accent;
        t.AccentHover = accent.Lighten(0.12);
        t.Selection = accent.WithAlphaF(0.35);
        return t;
    }

    /// <summary>The default dark theme (charcoal with a sage-green accent).</summary>
    public static Theme Dark() => new();

    /// <summary>A light theme.</summary>
    public static Theme Light() => new()
    {
        Background = Color.FromHex("#F5F6F7"),
        Surface = Color.FromHex("#FFFFFF"),
        SurfaceHover = Color.FromHex("#ECEEF0"),
        SurfaceActive = Color.FromHex("#DFE3E7"),
        Border = Color.FromHex("#C9CFD6"),
        Text = Color.FromHex("#1B1E22"),
        TextMuted = Color.FromHex("#6B7280"),
        Accent = Color.FromHex("#2F7D46"),
        AccentHover = Color.FromHex("#3B9155"),
        AccentText = Color.White,
        Danger = Color.FromHex("#C93B3B"),
        Success = Color.FromHex("#2F8F57"),
        Warning = Color.FromHex("#C98A1E"),
        Selection = Color.FromHex("#BFDCC9"),
        Shadow = Color.Black,
        TooltipBackground = Color.FromHex("#26282B"),
        TooltipText = Color.FromHex("#F2F3F4"),
    };

    /// <summary>A rich dark theme with a blue accent.</summary>
    public static Theme Ocean() => new()
    {
        Background = Color.FromHex("#161B26"),
        Surface = Color.FromHex("#1F2634"),
        SurfaceHover = Color.FromHex("#273043"),
        SurfaceActive = Color.FromHex("#303A50"),
        Border = Color.FromHex("#39445C"),
        Accent = Color.FromHex("#4C8DD6"),
        AccentHover = Color.FromHex("#5C9CE4"),
        Selection = Color.FromHex("#2C4A6E"),
    };
}
