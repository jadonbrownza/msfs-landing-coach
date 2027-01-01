namespace MsfsLandingCoach;

internal sealed class GradeOverlayForm : Form
{
    private readonly Label _kicker = new();
    private readonly Label _score = new();
    private readonly Label _grade = new();

    public GradeOverlayForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(23, 29, 37);
        Size = new Size(196, 132);
        Padding = new Padding(16, 12, 16, 12);
        DoubleBuffered = true;

        _kicker.Text = "Landing";
        _kicker.ForeColor = Color.FromArgb(147, 160, 173);
        _kicker.Font = new Font("Segoe UI", 9, FontStyle.Bold);
        _kicker.Dock = DockStyle.Top;
        _kicker.Height = 20;
        _kicker.TextAlign = ContentAlignment.MiddleLeft;

        _score.ForeColor = Color.FromArgb(231, 237, 242);
        _score.Font = new Font("Segoe UI", 28, FontStyle.Bold);
        _score.Dock = DockStyle.Top;
        _score.Height = 48;
        _score.TextAlign = ContentAlignment.MiddleLeft;

        _grade.ForeColor = Color.FromArgb(215, 164, 65);
        _grade.Font = new Font("Segoe UI", 12, FontStyle.Bold);
        _grade.Dock = DockStyle.Top;
        _grade.Height = 28;
        _grade.TextAlign = ContentAlignment.MiddleLeft;

        Controls.Add(_grade);
        Controls.Add(_score);
        Controls.Add(_kicker);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000000;
            cp.ExStyle |= 0x00000008;
            return cp;
        }
    }

    public void ShowGrade(string? loadingText, int? score, string? grade)
    {
        if (score == null)
        {
            _kicker.Text = "Landing";
            _score.Text = "…";
            _grade.Text = string.IsNullOrWhiteSpace(loadingText) ? "Grading the landing" : loadingText;
            _grade.ForeColor = Color.FromArgb(147, 160, 173);
        }
        else
        {
            _kicker.Text = "Landing";
            _score.Text = score.Value.ToString();
            _grade.Text = string.IsNullOrWhiteSpace(grade) ? "" : grade;
            _grade.ForeColor = score.Value >= 90 ? Color.FromArgb(111, 191, 115) : Color.FromArgb(215, 164, 65);
        }

        PlaceInCorner();
        if (!Visible) Show();
    }

    public void HideOverlay()
    {
        if (Visible) Hide();
    }

    private void PlaceInCorner()
    {
        Rectangle area;
        if (SimWindow.TryGetBounds(out var sim)) area = sim;
        else area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Left = area.Right - Width - 24;
        Top = area.Bottom - Height - 24;
    }
}
