using System.Globalization;

namespace TrainingDiary.Client;

internal static class DiaryUi
{
    public static readonly Color Background = Color.FromArgb(245, 247, 250);
    public static readonly Color Ink = Color.FromArgb(24, 38, 55);
    public static readonly Color Muted = Color.FromArgb(80, 96, 113);
    public static readonly Color Accent = Color.FromArgb(0, 106, 103);
    public static readonly Color Line = Color.FromArgb(221, 229, 236);
    public static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

    public static Button Button(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            FlatStyle = FlatStyle.Flat,
            Padding = new Padding(8, 3, 8, 3),
            BackColor = primary ? Accent : Color.White,
            ForeColor = primary ? Color.White : Ink,
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderColor = primary ? Accent : Line;
        return button;
    }

    public static Label Label(string text, bool heading = false) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = heading ? Ink : Muted,
        Font = new Font("Segoe UI", heading ? 13 : 10, heading ? FontStyle.Bold : FontStyle.Regular),
        Anchor = AnchorStyles.Left
    };

    public static FlowLayoutPanel Actions(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
        row.Controls.AddRange(controls);
        return row;
    }

    public static void ShowError(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, "Дневник тренировок", MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
