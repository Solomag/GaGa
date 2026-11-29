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
    /// A button of the player block, drawn here in both themes:
    /// the native (light) look or a flat dark one, and a quiet look
    /// when disabled. The text "▶", "■", "☆" or "★" is drawn as a
    /// centered shape (font glyphs sit off center), any other as text.
    /// </summary>
    [System.ComponentModel.DesignerCategory("")]
    internal class PanelButton : Button
    {
        private Boolean hot;
        private Boolean pressed;

        public PanelButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hot = true;
            // back over the button while still holding it down:
            pressed = Capture && (MouseButtons & MouseButtons.Left) != 0;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hot = false;
            pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                pressed = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            // the menu may close under the mouse, with no MouseLeave:
            hot = false;
            pressed = false;
            Invalidate();
            base.OnVisibleChanged(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
            {
                pressed = true;
                Invalidate();
            }
            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
            {
                pressed = false;
                Invalidate();
            }
            base.OnKeyUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            hot = false;
            pressed = false;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Rectangle bounds = ClientRectangle;
            Color fore;
            // hot only while the mouse is really there:
            Boolean hot = this.hot && bounds.Contains(PointToClient(MousePosition));

            if (Theme.IsDark)
            {
                // disabled: the menu background with a faint outline:
                Color back = !Enabled ? Theme.DarkBack
                           : pressed ? Color.FromArgb(80, 80, 80)
                           : hot ? Color.FromArgb(68, 68, 68)
                           : Theme.DarkControl;
                Color border = Enabled ? Theme.DarkBorder : Color.FromArgb(58, 58, 58);

                using (SolidBrush brush = new SolidBrush(back))
                    g.FillRectangle(brush, bounds);
                using (Pen pen = new Pen(border))
                    g.DrawRectangle(pen, 0, 0, bounds.Width - 1, bounds.Height - 1);

                fore = Enabled ? Theme.DarkText : Theme.DarkDisabledText;
            }
            else
            {
                System.Windows.Forms.VisualStyles.PushButtonState state =
                    !Enabled ? System.Windows.Forms.VisualStyles.PushButtonState.Disabled
                  : pressed ? System.Windows.Forms.VisualStyles.PushButtonState.Pressed
                  : hot ? System.Windows.Forms.VisualStyles.PushButtonState.Hot
                  : System.Windows.Forms.VisualStyles.PushButtonState.Normal;

                ButtonRenderer.DrawParentBackground(g, bounds, this);
                ButtonRenderer.DrawButton(g, bounds, state);
                fore = Enabled ? SystemColors.ControlText : SystemColors.GrayText;
            }

            if (!DrawShape(g, bounds, fore))
            {
                TextRenderer.DrawText(g, Text, Font, bounds, fore,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                  | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(bounds, -3, -3), fore, Color.Empty);
        }

        /// <summary>
        /// Draw play, stop or a star, centered. False for any other text.
        /// </summary>
        private Boolean DrawShape(Graphics g, Rectangle bounds, Color color)
        {
            String text = Text;
            if (text != "▶" && text != "■" && text != "☆" && text != "★")
                return false;

            Single scale = g.DpiX / 96f;
            Single size = Math.Min(bounds.Width, bounds.Height) * 0.42f;
            Single cx = bounds.Left + bounds.Width / 2f;
            Single cy = bounds.Top + bounds.Height / 2f;

            System.Drawing.Drawing2D.SmoothingMode smoothing = g.SmoothingMode;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            using (SolidBrush brush = new SolidBrush(color))
            using (Pen pen = new Pen(color, Math.Max(1f, 1.2f * scale)))
            {
                pen.LineJoin = System.Drawing.Drawing2D.LineJoin.Round;

                if (text == "▶")
                {
                    // a bit right of the box center, so it looks centered:
                    Single left = cx - size * 0.38f;
                    g.FillPolygon(brush, new PointF[] {
                        new PointF(left, cy - size / 2f),
                        new PointF(left + size * 0.88f, cy),
                        new PointF(left, cy + size / 2f),
                    });
                }
                else if (text == "■")
                {
                    Single side = size * 0.8f;
                    g.FillRectangle(brush, cx - side / 2f, cy - side / 2f, side, side);
                }
                else
                {
                    // five points; the top point is higher than the lower
                    // ones are low, so shift it down to center its box:
                    Single outer = size * 0.62f;
                    Single inner = outer * 0.42f;
                    Single top = (Single) (outer * (1 - Math.Cos(Math.PI / 5)) / 2);
                    PointF[] points = new PointF[10];
                    for (Int32 i = 0; i < 10; i++)
                    {
                        Double angle = -Math.PI / 2 + i * Math.PI / 5;
                        Single radius = (i % 2 == 0) ? outer : inner;
                        points[i] = new PointF(
                            cx + (Single) (radius * Math.Cos(angle)),
                            cy + top + (Single) (radius * Math.Sin(angle)));
                    }

                    if (text == "★")
                        g.FillPolygon(brush, points);
                    else
                        g.DrawPolygon(pen, points);
                }
            }

            g.SmoothingMode = smoothing;
            return true;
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

            PlayButton = new PanelButton();
            PlayButton.TabStop = false;

            StarButton = new PanelButton();
            StarButton.TabStop = false;

            MuteButton = new PanelButton();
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
                boldFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
