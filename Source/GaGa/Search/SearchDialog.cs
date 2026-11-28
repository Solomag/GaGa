
// GaGa.
// A minimal radio player for the Windows Tray.


using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

using GaGa.NotifyIconPlayer;
using GaGa.StreamsFile;


namespace GaGa.Search
{
    /// <summary>
    /// Search the radio-browser.info directory by name, country and genre,
    /// listen to stations and add them to the favorites or the streams file.
    /// </summary>
    internal class SearchDialog : Form
    {
        /// <summary>
        /// Section of the streams file that "Add to streams file" writes to.
        /// </summary>
        public const String StreamsFileSection = "Found stations";

        /// <summary>
        /// Section of the streams file for favorites (the star in the tray menu too).
        /// </summary>
        public const String FavoritesSection = "Favorites";

        private const String Hint = "Type a station name, or pick a country or a genre (or both).";
        private const String StatusIdle = "Stations from radio-browser.info.";
        private const String StatusFiltersFailed = "Unable to get the list of countries or genres (open it to try again).";

        private readonly String streamsFilepath;

        private readonly TextBox queryTextBox;
        private readonly ComboBox countryComboBox;
        private readonly ComboBox genreComboBox;
        private readonly System.Windows.Forms.Timer typingTimer;
        private readonly ListView resultsListView;
        private readonly Label hintLabel;
        private readonly Label statusLabel;
        private readonly Button listenButton;
        private readonly Button favoriteButton;
        private readonly Button addButton;
        private readonly Button closeButton;
        private readonly Label nowLabel;

        // what the selected station plays, looked up after a short pause
        // on the selection (one station at a time, a few seconds at most):
        private readonly System.Windows.Forms.Timer nowTimer;
        private Int32 nowNumber;
        private Boolean refitting;

        /// <summary>
        /// Window size, kept between openings (and saved in the settings by GaGa).
        /// </summary>
        public static Size LastSize = Size.Empty;

        /// <summary>
        /// Kept in the settings for older versions, not used any more.
        /// </summary>
        public static Int32 LastMode;
        public static String LastCountry;

        // the results, most popular first (exact names on top), as shown:
        private List<RadioStation> loaded = new List<RadioStation>();
        private List<RadioStation> shown = new List<RadioStation>();
        private Int32 sortColumn = -1;
        private Boolean sortDescending;

        // results of an older search that finish late are ignored:
        private Int32 searchNumber;

        /// <summary>
        /// Raised when the user wants to listen to a station.
        /// </summary>
        public event Action<String, Uri> PlayRequested;

        private const String AnyCountry = "Any country";
        private const String AnyGenre = "Any genre";

        public SearchDialog(String streamsFilepath)
        {
            this.streamsFilepath = streamsFilepath;

            Text = "GaGa - Search stations";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(760, 480);
            MinimumSize = new Size(560, 320);
            if (!LastSize.IsEmpty)
                Size = LastSize;
            ShowInTaskbar = true;
            KeyPreview = true;

            // search row: [name.............] [Country v] [Genre v]
            TableLayoutPanel top = new TableLayoutPanel();
            top.Dock = DockStyle.Top;
            top.AutoSize = true;
            top.ColumnCount = 3;
            top.RowCount = 1;
            top.Padding = new Padding(8, 8, 8, 4);
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            queryTextBox = new TextBox();
            queryTextBox.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            queryTextBox.Margin = new Padding(0, 0, 6, 0);
            queryTextBox.AccessibleName = "Station name";

            countryComboBox = new ComboBox();
            countryComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            countryComboBox.Width = 180;
            countryComboBox.MaxDropDownItems = 25;
            countryComboBox.Anchor = AnchorStyles.Left;
            countryComboBox.Margin = new Padding(0, 0, 6, 0);
            countryComboBox.AccessibleName = "Country";
            countryComboBox.Items.Add(AnyCountry);
            countryComboBox.SelectedIndex = 0;

            genreComboBox = new ComboBox();
            genreComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            genreComboBox.Width = 150;
            genreComboBox.MaxDropDownItems = 25;
            genreComboBox.Anchor = AnchorStyles.Left;
            genreComboBox.Margin = new Padding(0);
            genreComboBox.AccessibleName = "Genre";
            genreComboBox.Items.Add(AnyGenre);
            genreComboBox.SelectedIndex = 0;

            top.Controls.Add(queryTextBox, 0, 0);
            top.Controls.Add(countryComboBox, 1, 0);
            top.Controls.Add(genreComboBox, 2, 0);

            // a pause in typing starts the search, Enter right away:
            typingTimer = new System.Windows.Forms.Timer();
            typingTimer.Interval = 450;
            typingTimer.Tick += (sender, e) => SearchNow();

            // results:
            resultsListView = new ListView();
            resultsListView.Dock = DockStyle.Fill;
            resultsListView.View = View.Details;
            resultsListView.FullRowSelect = true;
            resultsListView.HideSelection = false;
            resultsListView.MultiSelect = false;
            resultsListView.ShowItemToolTips = true;

            // virtual: only the visible rows exist:
            resultsListView.VirtualMode = true;
            resultsListView.VirtualListSize = 0;
            resultsListView.RetrieveVirtualItem += OnRetrieveItem;
            resultsListView.ColumnClick += OnColumnClick;

            resultsListView.Columns.Add("Station", 360);
            resultsListView.Columns.Add("Country", 150);
            resultsListView.Columns.Add("Genre", 220);
            resultsListView.ClientSizeChanged += (sender, e) => ColumnsFit();

            // shown instead of the list while there is nothing to search for:
            hintLabel = new Label();
            hintLabel.Dock = DockStyle.Fill;
            hintLabel.TextAlign = ContentAlignment.MiddleCenter;
            hintLabel.UseMnemonic = false;
            hintLabel.Text = Hint;

            // the list sits in a panel, for even margins around it:
            Panel middle = new Panel();
            middle.Dock = DockStyle.Fill;
            middle.Padding = new Padding(8, 4, 8, 0);
            middle.Controls.Add(resultsListView);
            middle.Controls.Add(hintLabel);

            // the selected station: format, bitrate and what it plays:
            nowLabel = new Label();
            nowLabel.Dock = DockStyle.Bottom;
            nowLabel.Height = 26;
            nowLabel.Padding = new Padding(10, 0, 10, 0);
            nowLabel.TextAlign = ContentAlignment.MiddleLeft;
            nowLabel.AutoEllipsis = true;
            nowLabel.UseMnemonic = false;

            nowTimer = new System.Windows.Forms.Timer();
            nowTimer.Interval = 700;
            nowTimer.Tick += (sender, e) => { nowTimer.Stop(); NowLookUp(); };

            // bottom row: status ...... [Listen] [☆ Add to favorites] [Add to streams file] [Close]
            TableLayoutPanel bottom = new TableLayoutPanel();
            bottom.Dock = DockStyle.Bottom;
            bottom.AutoSize = true;
            bottom.ColumnCount = 5;
            bottom.RowCount = 1;
            bottom.Padding = new Padding(8, 4, 8, 8);
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (Int32 i = 0; i < 4; i++)
                bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            statusLabel = new Label();
            statusLabel.Dock = DockStyle.Fill;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.AutoEllipsis = true;
            statusLabel.UseMnemonic = false;
            statusLabel.Margin = new Padding(2, 0, 6, 0);
            statusLabel.Text = StatusIdle;

            listenButton = new Button();
            listenButton.Text = "&Listen";
            listenButton.Size = new Size(90, 27);
            listenButton.Margin = new Padding(0, 0, 6, 0);

            favoriteButton = new Button();
            favoriteButton.AutoSize = true;
            favoriteButton.MinimumSize = new Size(0, 27);
            favoriteButton.Margin = new Padding(0, 0, 18, 0);

            // secondary: the whole streams file, in its own section:
            addButton = new Button();
            addButton.Text = "Add to streams file";
            addButton.AutoSize = true;
            addButton.MinimumSize = new Size(0, 27);
            addButton.Margin = new Padding(0, 0, 6, 0);

            closeButton = new Button();
            closeButton.Text = "Close";
            closeButton.Size = new Size(90, 27);
            closeButton.Margin = new Padding(0);
            closeButton.DialogResult = DialogResult.Cancel;

            bottom.Controls.Add(statusLabel, 0, 0);
            bottom.Controls.Add(listenButton, 1, 0);
            bottom.Controls.Add(favoriteButton, 2, 0);
            bottom.Controls.Add(addButton, 3, 0);
            bottom.Controls.Add(closeButton, 4, 0);

            // fill must be added first to be laid out last:
            Controls.Add(middle);
            Controls.Add(top);
            Controls.Add(nowLabel);
            Controls.Add(bottom);

            CancelButton = closeButton;

            queryTextBox.TextChanged += (sender, e) => { typingTimer.Stop(); typingTimer.Start(); };
            queryTextBox.KeyDown += OnQueryKeyDown;
            countryComboBox.SelectionChangeCommitted += (sender, e) => SearchNow();
            genreComboBox.SelectionChangeCommitted += (sender, e) => SearchNow();
            countryComboBox.DropDown += OnFilterDropDown;
            genreComboBox.DropDown += OnFilterDropDown;
            listenButton.Click += OnListenClick;
            favoriteButton.Click += OnFavoriteClick;
            addButton.Click += OnAddClick;
            closeButton.Click += (sender, e) => Close();
            resultsListView.ItemActivate += OnListenClick;
            resultsListView.SelectedIndexChanged += (sender, e) => { UpdateButtons(); NowScheduleLookUp(); };
            FormClosed += (sender, e) => { nowNumber++; searchNumber++; nowTimer.Dispose(); typingTimer.Dispose(); };

            ResizeEnd += (sender, e) => { if (WindowState == FormWindowState.Normal) LastSize = Size; };

            // the favorite may have changed from the tray meanwhile:
            Activated += (sender, e) => UpdateButtons();

            ShowHint(Hint);
            UpdateButtons();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);

            // here, not in the constructor: the window must exist to get the
            // answer, and the lists are cached after the first time (instant)
            LoadFilters();
            ColumnsFit();
            queryTextBox.Focus();
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern Boolean ShowScrollBar(IntPtr hWnd, Int32 wBar, Boolean bShow);

        /// <summary>
        /// Columns share the width of the list: no empty column on the right.
        /// </summary>
        private void ColumnsFit()
        {
            // a few pixels short, so that no horizontal scrollbar shows up:
            Int32 width = resultsListView.ClientSize.Width - 4;
            if (width <= 0)
                return;

            resultsListView.Columns[0].Width = width * 48 / 100;
            resultsListView.Columns[1].Width = width * 20 / 100;
            // -2: the last column takes exactly what is left
            resultsListView.Columns[2].Width = -2;

            if (resultsListView.IsHandleCreated)
                ShowScrollBar(resultsListView.Handle, 0 /* SB_HORZ */, false);

            // the vertical scrollbar shows up after the items: fit again then
            if (resultsListView.VirtualListSize > 0 && !refitting)
            {
                refitting = true;
                BeginInvoke(new Action(() => { ColumnsFit(); refitting = false; }));
            }
        }

        ///
        /// Filters
        ///

        /// <summary>
        /// Fill the country and genre lists in the background.
        /// </summary>
        private Boolean filtersFailed;

        private void OnFilterDropDown(Object sender, EventArgs e)
        {
            if (filtersFailed)
            {
                filtersFailed = false;
                LoadFilters();
            }
        }

        private void LoadFilters()
        {
            ThreadPool.QueueUserWorkItem(state =>
            {
                List<RadioBrowser.Country> countries = null;
                List<RadioBrowser.Tag> genres = null;
                try { countries = RadioBrowser.Countries(); } catch (Exception) { }
                try { genres = RadioBrowser.Tags(); } catch (Exception) { }

                OnUiThread(() =>
                {
                    if (countries != null)
                        FillCombo(countryComboBox, countries.ToArray());
                    if (genres != null)
                        FillCombo(genreComboBox, genres.ToArray());

                    // tried again when the empty list is opened:
                    filtersFailed = countries == null || genres == null;

                    // say it only when nothing else is going on, and take it back after a retry:
                    if (filtersFailed && statusLabel.Text == StatusIdle)
                        statusLabel.Text = StatusFiltersFailed;
                    else if (!filtersFailed && statusLabel.Text == StatusFiltersFailed)
                        statusLabel.Text = StatusIdle;
                });
            });
        }

        private static void FillCombo(ComboBox combo, Object[] items)
        {
            // keep "Any ..." and whatever was picked meanwhile:
            Object picked = combo.SelectedItem;
            combo.BeginUpdate();
            while (combo.Items.Count > 1)
                combo.Items.RemoveAt(1);
            combo.Items.AddRange(items);
            combo.SelectedItem = picked;
            if (combo.SelectedIndex < 0)
                combo.SelectedIndex = 0;
            combo.EndUpdate();
        }

        private String SelectedCountryCode
        {
            get
            {
                RadioBrowser.Country country = countryComboBox.SelectedItem as RadioBrowser.Country;
                return (country != null) ? country.Code : null;
            }
        }

        private String SelectedGenre
        {
            get
            {
                RadioBrowser.Tag tag = genreComboBox.SelectedItem as RadioBrowser.Tag;
                return (tag != null) ? tag.Name : null;
            }
        }

        ///
        /// Searching
        ///

        private void OnQueryKeyDown(Object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SearchNow();
            }
            else if (e.KeyCode == Keys.Down && shown.Count > 0)
            {
                e.SuppressKeyPress = true;
                resultsListView.Focus();
            }
        }

        /// <summary>
        /// Search with what is typed and picked now. Anything older still
        /// on its way is ignored when it arrives.
        /// </summary>
        private void SearchNow()
        {
            typingTimer.Stop();

            String name = queryTextBox.Text.Trim();
            String country = SelectedCountryCode;
            String genre = SelectedGenre;

            if (name.Length == 0 && country == null && genre == null)
            {
                searchNumber++;
                loaded = new List<RadioStation>();
                ApplyResults();
                ShowHint(Hint);
                statusLabel.Text = StatusIdle;
                return;
            }

            Int32 number = ++searchNumber;
            statusLabel.Text = "Searching...";

            ThreadPool.QueueUserWorkItem(state =>
            {
                List<RadioStation> stations = null;
                String error = null;
                try
                {
                    stations = RadioBrowser.Search(name, country, genre);
                }
                catch (Exception exception)
                {
                    error = exception.Message;
                }

                OnUiThread(() => ShowResults(number, name, stations, error));
            });
        }

        private void OnUiThread(Action action)
        {
            try
            {
                if (!IsDisposed)
                    BeginInvoke(action);
            }
            catch (InvalidOperationException)
            {
                // closed meanwhile
            }
        }

        private void ShowResults(Int32 number, String name, List<RadioStation> stations, String error)
        {
            if (number != searchNumber || IsDisposed)
                return;

            if (error != null)
            {
                // don't leave the previous results looking like an answer:
                loaded = new List<RadioStation>();
                ShowHint("Search failed, try again.");
                ApplyResults();
                statusLabel.Text = "Search failed: " + error;
                return;
            }

            loaded = ExactFirst(stations, name);
            sortColumn = -1;

            // the list first, so that its first row counts as selected:
            if (loaded.Count == 0)
            {
                ShowHint("Nothing found.");
                statusLabel.Text = "Nothing found.";
            }
            else
            {
                ShowHint(null);
                statusLabel.Text = loaded.Count + " stations, most popular first. Double-click to listen.";
            }

            ApplyResults();
        }

        /// <summary>
        /// Stations named exactly like the search first, then the others,
        /// each in the directory order (most popular first).
        /// </summary>
        internal static List<RadioStation> ExactFirst(List<RadioStation> stations, String name)
        {
            List<RadioStation> exact = new List<RadioStation>();
            List<RadioStation> others = new List<RadioStation>();
            String wanted = (name ?? "").Trim();

            foreach (RadioStation station in stations)
            {
                if (wanted.Length > 0 && String.Equals((station.Name ?? "").Trim(), wanted, StringComparison.CurrentCultureIgnoreCase))
                    exact.Add(station);
                else
                    others.Add(station);
            }

            exact.AddRange(others);
            return exact;
        }

        /// <summary>
        /// A message in place of the list, or the list (null).
        /// </summary>
        private void ShowHint(String text)
        {
            hintLabel.Text = text ?? "";
            hintLabel.Visible = text != null;
            resultsListView.Visible = text == null;
        }

        ///
        /// The list: sort, rows on demand
        ///

        private void ApplyResults()
        {
            List<RadioStation> list = new List<RadioStation>(loaded);

            if (sortColumn >= 0)
            {
                // stable, so that equal ones keep the search order:
                Dictionary<RadioStation, Int32> rank = new Dictionary<RadioStation, Int32>();
                for (Int32 i = 0; i < loaded.Count; i++)
                    rank[loaded[i]] = i;

                Int32 column = sortColumn;
                Int32 sign = sortDescending ? -1 : 1;
                list.Sort((a, b) =>
                {
                    Int32 c = String.Compare(Cell(a, column), Cell(b, column), StringComparison.CurrentCultureIgnoreCase);
                    return (c != 0) ? sign * c : rank[a] - rank[b];
                });
            }

            shown = list;

            resultsListView.BeginUpdate();
            resultsListView.SelectedIndices.Clear();
            resultsListView.VirtualListSize = shown.Count;
            resultsListView.EndUpdate();
            resultsListView.Invalidate();

            if (shown.Count > 0)
            {
                resultsListView.SelectedIndices.Add(0);
                resultsListView.EnsureVisible(0);
            }

            UpdateButtons();
            NowScheduleLookUp();
        }

        private static String Cell(RadioStation station, Int32 column)
        {
            switch (column)
            {
                case 0: return station.Name;
                case 1: return station.Country ?? "";
                default: return (station.Tags ?? "").Replace(",", ", ");
            }
        }

        private void OnRetrieveItem(Object sender, RetrieveVirtualItemEventArgs e)
        {
            RadioStation station = (e.ItemIndex < shown.Count) ? shown[e.ItemIndex] : null;
            if (station == null)
            {
                e.Item = new ListViewItem(new String[] { "", "", "" });
                return;
            }

            ListViewItem item = new ListViewItem(station.Name);
            item.SubItems.Add(Cell(station, 1));
            item.SubItems.Add(Cell(station, 2));
            item.ToolTipText = station.StreamUri.AbsoluteUri;
            e.Item = item;
        }

        /// <summary>
        /// Header clicked: sort by that column, again to reverse,
        /// a third time back to the search order.
        /// </summary>
        private void OnColumnClick(Object sender, ColumnClickEventArgs e)
        {
            if (sortColumn != e.Column)
            {
                sortColumn = e.Column;
                sortDescending = false;
            }
            else if (!sortDescending)
            {
                sortDescending = true;
            }
            else
            {
                sortColumn = -1;
            }

            ApplyResults();
        }

        ///
        /// The selected station: format and what it plays
        ///

        private RadioStation SelectedStation
        {
            get
            {
                if (!resultsListView.Visible || resultsListView.SelectedIndices.Count == 0)
                    return null;

                Int32 index = resultsListView.SelectedIndices[0];
                return (index < shown.Count) ? shown[index] : null;
            }
        }

        /// <summary>
        /// "Station · MP3 128k": the format only when the directory knows it.
        /// </summary>
        private static String Describe(RadioStation station)
        {
            String format = station.Format;
            return String.IsNullOrEmpty(format) ? station.Name : (station.Name + "  ·  " + format);
        }

        private void NowScheduleLookUp()
        {
            nowNumber++;
            nowTimer.Stop();

            RadioStation station = SelectedStation;
            nowLabel.Text = (station == null) ? "" : (Describe(station) + "  ·  now playing: ...");

            if (station != null)
                nowTimer.Start();
        }

        /// <summary>
        /// Listen to the selected station for a few seconds, through the same
        /// relay the player uses (so ICY, Ogg and HLS titles all work),
        /// until it names the track. Nothing is played aloud.
        /// </summary>
        private void NowLookUp()
        {
            RadioStation station = SelectedStation;
            if (station == null || station.StreamUri == null)
                return;

            Int32 number = nowNumber;
            Uri uri = station.StreamUri;
            String described = Describe(station);

            ThreadPool.QueueUserWorkItem(state =>
            {
                String title = null;
                ManualResetEvent got = new ManualResetEvent(false);

                try
                {
                    using (HttpsRelay relay = new HttpsRelay(uri))
                    {
                        relay.TitleChanged += t => { if (title == null) { title = t; got.Set(); } };

                        System.Net.HttpWebRequest request = (System.Net.HttpWebRequest) System.Net.WebRequest.Create(relay.LocalUri);
                        request.Timeout = 10000;
                        request.ReadWriteTimeout = 10000;

                        using (System.Net.WebResponse response = request.GetResponse())
                        using (System.IO.Stream body = response.GetResponseStream())
                        {
                            Byte[] buffer = new Byte[16384];
                            DateTime until = DateTime.UtcNow.AddSeconds(12);

                            // read (and drop) audio until the title shows up:
                            while (!got.WaitOne(0) && DateTime.UtcNow < until && number == nowNumber)
                            {
                                if (body.Read(buffer, 0, buffer.Length) <= 0)
                                    break;
                            }
                        }
                    }
                }
                catch (Exception)
                {
                    // dead station, timeout: just no title
                }
                finally
                {
                    // the relay is gone, nothing sets it any more:
                    got.Close();
                }

                OnUiThread(() =>
                {
                    if (number != nowNumber)
                        return;

                    nowLabel.Text = described + "  ·  " + ((title != null) ? ("now playing: " + title) : "doesn't say what it plays");
                });
            });
        }

        private Boolean SelectedIsFavorite(RadioStation station)
        {
            try
            {
                return station != null && StreamsFileWriter.ContainsInSection(streamsFilepath, FavoritesSection, station.StreamUri);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void UpdateButtons()
        {
            RadioStation station = SelectedStation;
            Boolean selected = station != null;
            listenButton.Enabled = selected;
            addButton.Enabled = selected;
            favoriteButton.Enabled = selected;

            Boolean favorite = SelectedIsFavorite(station);
            favoriteButton.Text = favorite ? "★ Remove from favorites" : "☆ Add to favorites";
            favoriteButton.AccessibleName = favorite ? "Remove from favorites" : "Add to favorites";
        }

        ///
        /// Actions
        ///

        private void OnListenClick(Object sender, EventArgs e)
        {
            RadioStation station = SelectedStation;
            if (station == null)
                return;

            Action<String, Uri> handler = PlayRequested;
            if (handler != null)
                handler(station.Name, station.StreamUri);

            RadioBrowser.CountClick(station.Uuid);
            statusLabel.Text = "Playing " + station.Name + ".";
        }

        /// <summary>
        /// Into Favorites (or out of it): the tray menu shows it the next time
        /// it opens. What plays doesn't change.
        /// </summary>
        private void OnFavoriteClick(Object sender, EventArgs e)
        {
            RadioStation station = SelectedStation;
            if (station == null)
                return;

            try
            {
                if (SelectedIsFavorite(station))
                {
                    StreamsFileWriter.RemoveStream(streamsFilepath, FavoritesSection, station.StreamUri);
                    statusLabel.Text = "Removed " + station.Name + " from Favorites.";
                }
                else
                {
                    StreamsFileWriter.AddStream(streamsFilepath, FavoritesSection, station.Name, station.StreamUri, true);
                    statusLabel.Text = "Added " + station.Name + " to Favorites in the tray menu.";
                }
            }
            catch (Exception exception)
            {
                statusLabel.Text = "Unable to update the streams file: " + exception.Message;
            }

            UpdateButtons();
        }

        private void OnAddClick(Object sender, EventArgs e)
        {
            RadioStation station = SelectedStation;
            if (station == null)
                return;

            try
            {
                if (StreamsFileWriter.Contains(streamsFilepath, station.StreamUri))
                {
                    statusLabel.Text = station.Name + " is already in your streams file.";
                    return;
                }

                StreamsFileWriter.AddStream(streamsFilepath, StreamsFileSection, station.Name, station.StreamUri);
                statusLabel.Text = "Added " + station.Name + " to \"" + StreamsFileSection + "\" in the menu.";
            }
            catch (Exception exception)
            {
                statusLabel.Text = "Unable to update the streams file: " + exception.Message;
            }
        }
    }
}
