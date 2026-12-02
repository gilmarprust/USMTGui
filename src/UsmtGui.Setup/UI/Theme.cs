using System.Drawing;
using System.Windows.Forms;
using UsmtGui.Setup.Components;

namespace UsmtGui.Setup.UI;

/// <summary>Cores do tema dark do UsmtGui (grafite com destaque azul).</summary>
internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(0x1E, 0x20, 0x24);
    public static readonly Color Surface = Color.FromArgb(0x27, 0x2A, 0x30);
    public static readonly Color Border = Color.FromArgb(0x3A, 0x3E, 0x46);
    public static readonly Color Text = Color.FromArgb(0xE6, 0xE8, 0xEB);
    public static readonly Color Muted = Color.FromArgb(0x9A, 0xA1, 0xAC);
    public static readonly Color Accent = Color.FromArgb(0x2F, 0x7D, 0xD6);
    public static readonly Color AccentHover = Color.FromArgb(0x3B, 0x8E, 0xEA);
    public static readonly Color Button = Color.FromArgb(0x33, 0x37, 0x3E);
    public static readonly Color ButtonHover = Color.FromArgb(0x40, 0x45, 0x4E);
    public static readonly Color Ok = Color.FromArgb(0x4C, 0xC3, 0x8A);
    public static readonly Color Warning = Color.FromArgb(0xE8, 0xB3, 0x39);
    public static readonly Color Error = Color.FromArgb(0xF0, 0x5D, 0x5D);

    public static readonly Font Body = new("Segoe UI", 9.75f);
    public static readonly Font Bold = new("Segoe UI Semibold", 10.5f);
    public static readonly Font Title = new("Segoe UI Semibold", 15f);
    public static readonly Font Mono = new("Consolas", 9f);

    public static Color For(StatusLevel level) => level switch
    {
        StatusLevel.Ok => Ok,
        StatusLevel.Warning => Warning,
        _ => Error,
    };

    public static Button MakeButton(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Button,
            ForeColor = Color.White,
            Font = Body,
            Padding = new Padding(10, 3, 10, 3),
            Margin = new Padding(6, 0, 0, 0),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.FlatAppearance.MouseOverBackColor = primary ? AccentHover : ButtonHover;
        return button;
    }
}
