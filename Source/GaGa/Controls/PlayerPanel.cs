// GaGa.
// A minimal radio player for the Windows Tray.


using System;
using System.Drawing;
using System.Windows.Forms;


namespace GaGa.Controls
{
    /// <summary>
    /// One line of text that ends with "..." when it doesn't fit.
    /// No mnemonics: '&amp;' in a track title is shown as is.
    /// </summary>
    [System.ComponentModel.DesignerCategory("")]
    internal class EllipsisLabel : Control
    {
        public EllipsisLabel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
              | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        /// <summary>
        /// Whether the whole text fits, without the "...".
        /// </summary>
        public Boolean Fits
        {
            get
            {
                Size size = TextRenderer.MeasureText(Text, Font, new Size(Int32.MaxValue, Height),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                return size.Width <= Width;
            }
        }
    }

    /// <summary>
    /// The player block on top of the tray menu:
    ///   [play/stop]  Station (bold)          [star]
    ///                Track title...
    ///   [Mute]  ===========o========  75%
    /// The buttons work without closing the menu.
    /// </summary>
    [System.ComponentModel.DesignerCategory("")]
    internal class PlayerPanel : ToolStripControlHost
    {
        public readonly Button PlayButton;
        public readonly Button StarButton;
        public readonly Button MuteButton;
        public readonly EllipsisLabel StationLabel;
        public readonly EllipsisLabel TrackLabel;
        public readonly TrackBar VolumeBar;
        public readonly Label PercentLabel;

        private readonly Panel panel;
        private readonly ToolTip toolTip;
        private readonly Font symbolFont;
        private readonly Font boldFont;
        private readonly Single scale;
        private Boolean hasStation;

        // the narrowest the block gets (logical pixels), wider when the menu is:
        private const Int32 MinimumWidth = 300;

        /// <summary>
        /// Raised when the track line is clicked (to copy the title).
        /// </summary>
        public event EventHandler TrackClicked;

        public PlayerPanel() : base(new Panel())
        {
            panel = (Panel) Control;
            AutoSize = false;
            Margin = Padding.Empty;
            Padding = Padding.Empty;

            using (Graphics g = panel.CreateGraphics())
                scale = g.DpiX / 96f;

            toolTip = new ToolTip();
            toolTip.ShowAlways = true;

            Font font = SystemFonts.MenuFont ?? Control.DefaultFont;
            panel.Font = font;
            boldFont = new Font(font, FontStyle.Bold);
            symbolFont = new Font("Segoe UI Symbol", font.SizeInPoints * 1.15f, FontStyle.Regular, GraphicsUnit.Point);

            PlayButton = new Button();
            PlayButton.Font = symbolFont;
            PlayButton.TabStop = false;

            StarButton = new Button();
            StarButton.Font = symbolFont;
            StarButton.TabStop = false;

            MuteButton = new Button();
            MuteButton.Text = "Mute";
            MuteButton.TabStop = false;
            MuteButton.AccessibleName = "Mute";

            StationLabel = new EllipsisLabel();
            StationLabel.Font = boldFont;

            TrackLabel = new EllipsisLabel();
            TrackLabel.Cursor = Cursors.Hand;
            TrackLabel.MouseClick += (s, e) =>
            {
                EventHandler handler = TrackClicked;
                if (handler != null && e.Button == MouseButtons.Left)
                    handler(this, e);
            };

            VolumeBar = new TrackBar();
            VolumeBar.AutoSize = false;
            VolumeBar.TickStyle = TickStyle.None;
            VolumeBar.Minimum = 0;
            VolumeBar.Maximum = 100;
            VolumeBar.SmallChange = 1;
            VolumeBar.LargeChange = 10;
            VolumeBar.TabStop = false;
            VolumeBar.AccessibleName = "Volume";

            PercentLabel = new Label();
            PercentLabel.TextAlign = ContentAlignment.MiddleRight;
            PercentLabel.AutoSize = false;

            panel.Controls.AddRange(new Control[] { PlayButton, StationLabel, TrackLabel, StarButton, MuteButton, VolumeBar, PercentLabel });
            toolTip.SetToolTip(VolumeBar, "Volume (Ctrl+Plus / Ctrl+Minus)");
            LayOut(S(MinimumWidth));
        }

        private Int32 S(Int32 logical)
        {
            return (Int32) Math.Round(logical * scale);
        }

        /// <summary>
        /// Place everything for a given width.
        /// </summary>
        private void LayOut(Int32 width)
        {
            Int32 pad = S(10);
            Int32 button = S(26);
            Int32 gap = S(10);

            PlayButton.SetBounds(pad, pad, button, button);
            StarButton.SetBounds(width - pad - button, pad, button, button);

            Int32 textLeft = PlayButton.Right + gap;
            Int32 textWidth = Math.Max(S(40), StarButton.Left - gap - textLeft);
            // the text lines grow with a larger menu font:
            Int32 stationHeight = Math.Max(button / 2, boldFont.Height);
            Int32 trackHeight = Math.Max(button - button / 2, panel.Font.Height);
            StationLabel.SetBounds(textLeft, pad, textWidth, stationHeight);
            TrackLabel.SetBounds(textLeft, pad + stationHeight, textWidth, trackHeight);

            Int32 rowTop = Math.Max(PlayButton.Bottom, TrackLabel.Bottom) + S(8);
            Int32 rowHeight = Math.Max(S(28), panel.Font.Height + S(10));
            Int32 muteWidth = Math.Max(S(64), TextRenderer.MeasureText("Unmute", panel.Font).Width + S(16));
            MuteButton.SetBounds(pad, rowTop, muteWidth, rowHeight);

            Int32 percentWidth = TextRenderer.MeasureText("100%", panel.Font).Width + S(4);
            PercentLabel.SetBounds(width - pad - percentWidth, rowTop, percentWidth, rowHeight);

            Int32 barLeft = MuteButton.Right + S(6);
            VolumeBar.SetBounds(barLeft, rowTop + (rowHeight - S(26)) / 2, Math.Max(S(40), PercentLabel.Left - S(4) - barLeft), S(26));

            Size = new Size(width, rowTop + rowHeight + pad);
            StationToolTipUpdate();
        }

        /// <summary>
        /// The full station name on hover, only when it doesn't fit.
        /// </summary>
        private void StationToolTipUpdate()
        {
            toolTip.SetToolTip(StationLabel, (hasStation && !StationLabel.Fits) ? StationLabel.Text : null);
        }

        /// <summary>
        /// Take the width of the menu, at least the minimum.
        /// </summary>
        public void FitWidth(Int32 menuWidth)
        {
            Int32 width = Math.Max(S(MinimumWidth), menuWidth);
            if (width != Width)
                LayOut(width);
        }

        /// <summary>
        /// The width the block needs on its own.
        /// </summary>
        public Int32 MinimumBlockWidth
        {
            get { return S(MinimumWidth); }
        }

        /// <summary>
        /// Show the player state.
        /// </summary>
        /// <param name="station">Station name, null when none was chosen yet.</param>
        /// <param name="track">Track title, null when unknown.</param>
        public void SetState(String station, String track, Boolean playing, Boolean favorite, Boolean muted)
        {
            Boolean any = station != null;
            hasStation = any;

            PlayButton.Enabled = any;
            PlayButton.Text = playing ? "■" : "▶";
            PlayButton.AccessibleName = playing ? "Stop" : "Play";
            toolTip.SetToolTip(PlayButton, (playing ? "Stop" : "Play") + " (Ctrl+P)");

            StationLabel.Text = any ? station : "No station selected";
            TrackLabel.Text = (track != null) ? track : (any ? (playing ? "" : "Stopped") : "Pick one below");
            TrackLabel.Cursor = (track != null) ? Cursors.Hand : Cursors.Default;
            toolTip.SetToolTip(TrackLabel, (track != null) ? (track + "\nClick (or Ctrl+C) to copy") : null);
            StationToolTipUpdate();

            StarButton.Enabled = any;
            StarButton.Text = favorite ? "★" : "☆";
            String action = favorite ? "Remove from favorites" : "Add to favorites";
            StarButton.AccessibleName = action;
            StarButton.AccessibleDescription = any ? (action + ": " + station) : null;
            toolTip.SetToolTip(StarButton, action + " (Ctrl+F)");

            MuteButton.Text = muted ? "Unmute" : "Mute";
            MuteButton.AccessibleName = MuteButton.Text;
            toolTip.SetToolTip(MuteButton, MuteButton.Text + " (Ctrl+M)");
            MuteButton.Enabled = playing;
        }

        /// <summary>
        /// The volume, as shown next to the bar.
        /// </summary>
        public void SetPercent(Int32 percent)
        {
            PercentLabel.Text = percent + "%";
        }

        /// <summary>
        /// A moment of feedback after copying the title.
        /// </summary>
        public void ShowCopied()
        {
            toolTip.Show("Copied", TrackLabel, 0, TrackLabel.Height + S(2), 1200);
        }

        /// <summary>
        /// Colors of the menu (light or dark).
        /// </summary>
        public void ApplyTheme(Color back, Color fore)
        {
            Boolean dark = Theme.IsDark;
            Color dim = dark ? Color.FromArgb(170, 170, 170) : SystemColors.GrayText;

            BackColor = back;
            panel.BackColor = back;
            foreach (Control control in panel.Controls)
            {
                control.BackColor = back;
                control.ForeColor = fore;
            }

            TrackLabel.ForeColor = dim;
            VolumeBar.BackColor = back;

            foreach (Button b in new Button[] { PlayButton, StarButton, MuteButton })
                Theme.Apply(b);
        }

        protected override void Dispose(Boolean disposing)
        {
            if (disposing)
            {
                toolTip.Dispose();
                symbolFont.Dispose();
                boldFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
