
// GaGa.
// A minimal radio player for the Windows Tray.


using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

using GaGa.Controls;
using GaGa.NotifyIconPlayer;
using GaGa.Search;
using GaGa.StreamsFile;

using LowKey;


namespace GaGa
{
    internal partial class GaGa : ApplicationContext
    {
        // gui components:
        private readonly Container container;
        private readonly ToolStripAeroRenderer toolStripRenderer;
        private readonly NotifyIcon notifyIcon;

        // settings:
        private readonly String settingsFilepath;
        private readonly GaGaSettings settings;

        // streams:
        private readonly String streamsFilepath;
        private readonly StreamsFileLoader streamsFileLoader;

        // player:
        private readonly Player player;

        // constant menu items:
        // the player block on top: play/stop, station, track, star, volume and mute:
        private readonly PlayerPanel playerPanel;
        private readonly ToolStripSeparator playerSeparator;
        private readonly ToolStripMenuItem dynamicMenuMarker;
        private readonly ToolStripMenuItem errorOpenItem;
        private readonly ToolStripMenuItem errorReadItem;
        private readonly ToolStripMenuItem editItem;
        private readonly ToolStripMenuItem searchItem;
        private readonly ToolStripMenuItem randomItem;
        private readonly ToolStripMenuItem randomAllItem;
        private readonly ToolStripMenuItem exitItem;

        // recording submenu:
        private readonly ToolStripMenuItem recordMenuItem;
        private readonly ToolStripMenuItem recordToggleItem;
        private readonly ToolStripMenuItem recordOpenFolderItem;
        private readonly ToolStripMenuItem recordM4aItem;
        private readonly String recordingsFolder;

        // station search window, while open:
        private SearchDialog searchDialog;

        // volume (the bar is in the player block):
        private TrayIconWheel trayIconWheel;
        private readonly ToolStripMenuItem optionsVolumeStepItem;
        private static readonly Int32[] VolumeSteps = { 1, 2, 5, 10 };
        private Int32 volumeStep = 2;

        // options submenu:
        private readonly ToolStripMenuItem optionsMenuItem;
        private readonly ToolStripMenuItem optionsEnableAutoPlayItem;
        private readonly ToolStripMenuItem optionsEnableMultimediaKeysItem;
        private readonly ToolStripMenuItem optionsEnableTrackNotificationsItem;
        private readonly ToolStripMenuItem optionsStartWithWindowsItem;
        private readonly ToolStripMenuItem optionsCheckUpdatesItem;
        private readonly ToolStripMenuItem optionsCheckUpdatesNowItem;
        private readonly ToolStripMenuItem optionsThemeItem;
        private readonly ToolStripMenuItem[] optionsThemeItems;

        // updates:
        private readonly System.Windows.Forms.Timer updateCheckTimer;
        private Boolean updateCheckRunning;
        private Boolean updateCheckAnswerUser;

        /// <summary>Section of the streams file that "Add to favorites" writes to.</summary>
        private const String FavoritesSection = SearchDialog.FavoritesSection;

        /// <summary>
        /// GaGa implementation.
        /// </summary>
        /// <param name="settingsFilepath">
        /// Path to the settings file to use.
        /// </param>
        /// <param name="streamsFilepath">
        /// Path to the streams file to use.
        /// </param>
        public GaGa(String settingsFilepath, String streamsFilepath)
        {
            // gui components:
            container = new Container();
            toolStripRenderer = new ToolStripAeroRenderer();

            notifyIcon = new NotifyIcon(container);
            notifyIcon.ContextMenuStrip = new ContextMenuStrip();
            notifyIcon.ContextMenuStrip.Renderer = toolStripRenderer;
            // the main menu has no checkmarks (the submenus do): the player
            // block and the items start at the left edge (see PlayerPanelFitWidth):
            notifyIcon.ContextMenuStrip.ShowImageMargin = false;
            notifyIcon.ContextMenuStrip.ShowCheckMargin = false;
            notifyIcon.Visible = true;

            // settings:
            this.settingsFilepath = settingsFilepath;
            settings = SettingsLoad();

            // streams:
            this.streamsFilepath = streamsFilepath;
            streamsFileLoader = new StreamsFileLoader(streamsFilepath);

            // player:
            player = new Player(notifyIcon);

            // constant menu items:
            playerPanel = new PlayerPanel();
            playerSeparator = new ToolStripSeparator();

            dynamicMenuMarker = new ToolStripMenuItem();
            dynamicMenuMarker.Visible = false;

            errorOpenItem = new ToolStripMenuItem();
            errorOpenItem.Text = "Error opening streams file (click for details)";

            errorReadItem = new ToolStripMenuItem();
            errorReadItem.Text = "Error reading streams file (click for details)";

            editItem = new ToolStripMenuItem();
            editItem.Text = EditItemText;

            searchItem = new ToolStripMenuItem();
            searchItem.Text = "&Search stations...";

            randomItem = new ToolStripMenuItem();
            randomItem.Text = "Ra&ndom station (my list)";

            randomAllItem = new ToolStripMenuItem();
            randomAllItem.Text = "Random station (&all radio)";

            // recording submenu:
            recordingsFolder = Path.Combine(Util.ApplicationFolder, "Recordings");

            recordMenuItem = new ToolStripMenuItem();
            recordMenuItem.Text = "Recording";

            recordToggleItem = new ToolStripMenuItem();
            recordToggleItem.Text = "&Record this station";

            recordOpenFolderItem = new ToolStripMenuItem();
            recordOpenFolderItem.Text = "Open recordings folder";

            recordM4aItem = new ToolStripMenuItem();
            recordM4aItem.Text = "Save AAC stations as .m4a";
            recordM4aItem.ToolTipText = "Same audio, no re-encoding.\nMore players and phones open .m4a than raw .aac.";
            recordM4aItem.CheckOnClick = true;

            recordMenuItem.DropDownItems.Add(recordToggleItem);
            recordMenuItem.DropDownItems.Add(recordOpenFolderItem);
            recordMenuItem.DropDownItems.Add(new ToolStripSeparator());
            recordMenuItem.DropDownItems.Add(recordM4aItem);

            exitItem = new ToolStripMenuItem();
            exitItem.Text = "E&xit";

            // the colors of the player block follow the renderer, see ThemeUpdate()

            // options submenu:
            optionsMenuItem = new ToolStripMenuItem();
            optionsMenuItem.Text = "Options";

            optionsEnableAutoPlayItem = new ToolStripMenuItem();
            optionsEnableAutoPlayItem.Text = "Enable auto play on startup";

            optionsEnableMultimediaKeysItem = new ToolStripMenuItem();
            optionsEnableMultimediaKeysItem.Text = "Enable multimedia keys";

            optionsEnableTrackNotificationsItem = new ToolStripMenuItem();
            optionsEnableTrackNotificationsItem.Text = "Notify when the track changes";

            optionsMenuItem.DropDownItems.Add(optionsEnableAutoPlayItem);
            optionsMenuItem.DropDownItems.Add(optionsEnableMultimediaKeysItem);
            optionsMenuItem.DropDownItems.Add(optionsEnableTrackNotificationsItem);

            optionsStartWithWindowsItem = new ToolStripMenuItem();
            optionsStartWithWindowsItem.Text = "Start with Windows";

            optionsCheckUpdatesItem = new ToolStripMenuItem();
            optionsCheckUpdatesItem.Text = "Check for updates on startup";

            optionsCheckUpdatesNowItem = new ToolStripMenuItem();
            optionsCheckUpdatesNowItem.Text = "Check for updates now";

            optionsThemeItem = new ToolStripMenuItem();
            optionsThemeItem.Text = "Theme";
            optionsThemeItems = new ToolStripMenuItem[]
            {
                new ToolStripMenuItem("Same as Windows"),
                new ToolStripMenuItem("Light"),
                new ToolStripMenuItem("Dark"),
            };
            for (Int32 i = 0; i < optionsThemeItems.Length; i++)
            {
                ThemeMode mode = (ThemeMode) i;
                optionsThemeItems[i].Click += (s, args) => ThemeSet(mode);
                optionsThemeItem.DropDownItems.Add(optionsThemeItems[i]);
            }

            optionsVolumeStepItem = new ToolStripMenuItem();
            optionsVolumeStepItem.Text = "Volume step (wheel and keys)";
            foreach (Int32 step in VolumeSteps)
            {
                Int32 value = step;
                ToolStripMenuItem item = new ToolStripMenuItem(value + "%");
                item.Tag = value;
                item.Click += (s, args) => volumeStep = value;
                optionsVolumeStepItem.DropDownItems.Add(item);
            }
            optionsVolumeStepItem.DropDownOpening += (s, args) =>
            {
                foreach (ToolStripMenuItem item in optionsVolumeStepItem.DropDownItems)
                    item.Checked = (Int32) item.Tag == volumeStep;
            };

            optionsMenuItem.DropDownItems.Add(optionsThemeItem);
            optionsMenuItem.DropDownItems.Add(optionsVolumeStepItem);
            optionsMenuItem.DropDownItems.Add(optionsStartWithWindowsItem);
            optionsMenuItem.DropDownItems.Add(new ToolStripSeparator());
            optionsMenuItem.DropDownItems.Add(optionsCheckUpdatesItem);
            optionsMenuItem.DropDownItems.Add(optionsCheckUpdatesNowItem);

            optionsMenuItem.DropDown.ShowItemToolTips = true;

            updateCheckTimer = new System.Windows.Forms.Timer(container);
            updateCheckTimer.Interval = 15000;

            // add multimedia keys:
            KeyboardHook.Hooker.Add("Toggle Play", Keys.MediaPlayPause);
            KeyboardHook.Hooker.Add("Stop", Keys.MediaStop);
            KeyboardHook.Hooker.Add("Toggle Mute", Keys.VolumeMute);
            KeyboardHook.Hooker.Add("Volume Up", Keys.VolumeUp);
            KeyboardHook.Hooker.Add("Volume Down", Keys.VolumeDown);

            // apply settings before wiring events:
            playerPanel.VolumeBar.Value = Math.Max(0, Math.Min(100, settings.VolumePercent));

            // the balance control is gone: always centered
            // (the old setting stays untouched in the settings file):
            player.Balance = 0;
            VolumeUpdate();

            player.Select(settings.LastPlayerStream);

            optionsEnableAutoPlayItem.Checked = settings.OptionsEnableAutoPlayChecked;
            optionsEnableMultimediaKeysItem.Checked = settings.OptionsEnableMultimediaKeysChecked;
            optionsEnableTrackNotificationsItem.Checked = settings.OptionsEnableTrackNotificationsChecked;
            optionsCheckUpdatesItem.Checked = settings.OptionsCheckForUpdatesChecked;
            recordM4aItem.Checked = !settings.RecordingKeepRawAac;
            SearchDialog.LastMode = settings.SearchMode;
            SearchDialog.LastCountry = settings.SearchCountry;
            if (Array.IndexOf(VolumeSteps, settings.VolumeStep) >= 0)
                volumeStep = settings.VolumeStep;
            if (settings.SearchWindowWidth > 0 && settings.SearchWindowHeight > 0)
                SearchDialog.LastSize = new Size(settings.SearchWindowWidth, settings.SearchWindowHeight);
            StreamRecorder.AacAsM4a = recordM4aItem.Checked;
            recordM4aItem.CheckedChanged += (s, args) => StreamRecorder.AacAsM4a = recordM4aItem.Checked;
            ExtrasInit();
            Theme.Mode = (ThemeMode) Math.Max(0, Math.Min(2, settings.OptionsTheme));
            ThemeUpdate();

            // wire events:
            notifyIcon.ContextMenuStrip.Opening += OnMenuOpening;
            notifyIcon.ContextMenuStrip.KeyDown += OnMenuKeyDown;
            notifyIcon.MouseClick += OnIconMouseClick;

            errorOpenItem.Click += OnErrorOpenItemClick;
            errorReadItem.Click += OnErrorReadItemClick;
            editItem.Click += OnEditItemClick;
            searchItem.Click += OnSearchItemClick;
            randomItem.Click += OnRandomItemClick;
            randomAllItem.Click += OnRandomAllItemClick;
            playerPanel.StarButton.Click += OnFavoriteItemClick;
            playerPanel.PlayButton.Click += (s, args) => { player.TogglePlay(); PlayerPanelUpdate(); };
            playerPanel.MuteButton.Click += (s, args) => { player.ToggleMute(); PlayerPanelUpdate(); };
            playerPanel.TrackClicked += OnNowPlayingItemClick;
            recordToggleItem.Click += OnRecordToggleItemClick;
            recordOpenFolderItem.Click += OnRecordOpenFolderItemClick;
            optionsStartWithWindowsItem.Click += OnStartWithWindowsItemClick;
            optionsCheckUpdatesItem.CheckOnClick = true;
            optionsCheckUpdatesNowItem.Click += (s, args) => UpdateCheck(true);
            updateCheckTimer.Tick += (s, args) => { updateCheckTimer.Stop(); UpdateCheck(false); };
            exitItem.Click += OnExitItemClick;
            player.TitleChanged += OnPlayerTitleChanged;
            player.StateChanged += (s, args) => PlayerPanelRefresh();

            playerPanel.VolumeBar.ValueChanged += OnVolumeTrackBarChanged;

            optionsEnableAutoPlayItem.CheckOnClick = true;
            optionsEnableTrackNotificationsItem.CheckOnClick = true;
            optionsEnableMultimediaKeysItem.Click += OnEnableMultimediaKeysItemClicked;

            KeyboardHook.Hooker.HotkeyDown += OnHotkeyDown;

            // handle options:
            if (optionsEnableAutoPlayItem.Checked)
            {
                player.Play();
            }

            if (optionsEnableMultimediaKeysItem.Checked)
            {
                MultimediaKeysHook();
            }

            // updates: tidy up after the last one, then check a bit after startup
            // (the network may not be up yet when starting with Windows):
            Updater.CleanUp();

            // the menu handle is used to get back to the UI thread, create it now:
            GC.KeepAlive(notifyIcon.ContextMenuStrip.Handle);

            // the mouse wheel over the tray icon changes the volume:
            trayIconWheel = new TrayIconWheel(notifyIcon);
            trayIconWheel.Wheel += OnTrayIconWheel;

            if (optionsCheckUpdatesItem.Checked)
            {
                updateCheckTimer.Start();
            }

            // unticked before the check ran: no check
            optionsCheckUpdatesItem.CheckedChanged += (s, args) =>
            {
                if (!optionsCheckUpdatesItem.Checked)
                    updateCheckTimer.Stop();
            };

            // from now on, every change is saved right away:
            SettingsAutoSaveInit();
        }

        ///
        /// Streams file
        ///

        /// <summary>
        /// Open the streams file with the default program
        /// associated to the extension.
        /// </summary>
        private void StreamsFileOpen()
        {
            try
            {
                Process.Start(streamsFilepath);
            }
            catch (Exception exception)
            {
                String text = exception.Message;
                String caption = "Error openning streams file";
                MessageBox.Show(text, caption);
            }
        }

        ///
        /// Settings file
        ///

        /// <summary>
        /// Load the settings from our settings filepath if it exists.
        /// Return default settings otherwise.
        /// </summary>
        private GaGaSettings SettingsLoad()
        {
            try
            {
                if (File.Exists(settingsFilepath))
                {
                    return (GaGaSettings) Util.Deserialize(settingsFilepath);
                }
            }
            catch (Exception exception)
            {
                // settings are saved within seconds now: keep the unreadable
                // file aside instead of overwriting it with the defaults
                String kept = settingsFilepath + ".bad";
                try
                {
                    File.Copy(settingsFilepath, kept, true);
                }
                catch (Exception)
                {
                    kept = null;
                    // no copy: don't overwrite the file before Exit
                    settingsAutoSaveStopped = true;
                }

                String text = String.Format(
                    "Unable to load settings: \n" +
                    "{0} \n\n" +
                    "This usually means that the file is corrupt, empty \n" +
                    "or incompatible with the current GaGa version. \n\n" +
                    "Exception message: \n" +
                    "{1} \n" +
                    "{2}",
                    settingsFilepath,
                    exception.Message,
                    (kept == null) ? "" : "\nA copy of it was kept as: \n" + kept + " \n"
                );

                String caption = "Error loading settings file";
                MessageBox.Show(text, caption);
            }

            // unable to load or doesn't exist, use defaults:
            return new GaGaSettings();
        }

        /// <summary>
        /// Save the current settings.
        /// </summary>
        private void SettingsSave()
        {
            try
            {
                Util.Serialize(settings, settingsFilepath);
            }
            catch (Exception exception)
            {
                String text = String.Format(
                    "Unable to save settings: \n" +
                    "{0} \n\n" +
                    "Exception message: \n" +
                    "{1} \n",
                    settingsFilepath,
                    exception.Message
                );

                String caption = "Error saving settings file";
                MessageBox.Show(text, caption);
            }
        }

        ///
        /// Menu updating
        ///

        /// <summary>
        /// Clear the current menu items, disposing
        /// the dynamic items.
        /// </summary>
        private void MenuClear()
        {
            // collect dynamic items up to the marker:
            List<ToolStripItem> disposable = new List<ToolStripItem>();

            foreach (ToolStripItem item in notifyIcon.ContextMenuStrip.Items)
            {
                if (item == dynamicMenuMarker)
                {
                    break;
                }
                else if (item != playerPanel && item != playerSeparator
                      && item != errorOpenItem && item != errorReadItem)
                {
                    disposable.Add(item);
                }
            }

            // dispose them:
            foreach (ToolStripItem item in disposable)
            {
                item.Dispose();
            }

            disposable.Clear();
            notifyIcon.ContextMenuStrip.Items.Clear();

            // at this point, all the menu items are dead
            // perform GC to make memory usage as deterministic/predictable
            // as possible (not while the menu is open: it would stall the click):
            if (notifyIcon.ContextMenuStrip.Visible)
                return;

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        /// <summary>
        /// Reload the context menu.
        /// </summary>
        private void MenuUpdate()
        {
            ContextMenuStrip menu = notifyIcon.ContextMenuStrip;

            // the streams file goes between the player block and the marker:
            //   Favorites, then the user groups and stations in the file order.
            ToolStripItem errorItem = null;
            try
            {
                MenuClear();
                menu.Items.Add(playerPanel);
                menu.Items.Add(playerSeparator);
                streamsFileLoader.LoadTo(menu, OnStreamItemClick);
                editItem.Enabled = true;
            }
            catch (StreamsFileReadError exception)
            {
                MenuClear();
                menu.Items.Add(playerPanel);
                menu.Items.Add(playerSeparator);

                errorReadItem.Tag = exception;
                errorItem = errorReadItem;
                editItem.Enabled = true;
            }
            catch (Exception exception)
            {
                MenuClear();
                menu.Items.Add(playerPanel);
                menu.Items.Add(playerSeparator);

                errorOpenItem.Tag = exception;
                errorItem = errorOpenItem;
                editItem.Enabled = false;
            }

            // the stations from the file (none when it couldn't be read):
            List<ToolStripItem> loaded = new List<ToolStripItem>();
            for (Int32 i = menu.Items.IndexOf(playerSeparator) + 1; i < menu.Items.Count; i++)
                loaded.Add(menu.Items[i]);

            // Favorites always comes first, also when it's not in the file yet:
            ToolStripMenuItem favorites = null;
            foreach (ToolStripItem item in loaded)
            {
                ToolStripMenuItem group = item as ToolStripMenuItem;
                if (IsGroup(group) && String.Equals(group.Text, FavoritesSection, StringComparison.OrdinalIgnoreCase))
                {
                    favorites = group;
                    break;
                }
            }

            if (favorites != null)
            {
                menu.Items.Remove(favorites);
                loaded.Remove(favorites);
            }
            else if (errorItem == null)
            {
                // (an unreadable file gets no "empty" Favorites, only the error)
                favorites = new ToolStripMenuItem(FavoritesSection);
                ToolStripMenuItem none = new ToolStripMenuItem("No favorites yet: click ☆ above");
                none.Enabled = false;
                favorites.DropDownItems.Add(none);
            }

            if (favorites != null)
                menu.Items.Insert(menu.Items.IndexOf(playerSeparator) + 1, favorites);

            // the user groups (sections of the file other than Favorites):
            List<ToolStripMenuItem> groups = new List<ToolStripMenuItem>();
            foreach (ToolStripItem item in loaded)
            {
                ToolStripMenuItem group = item as ToolStripMenuItem;
                if (IsGroup(group))
                    groups.Add(group);
            }

            if (errorItem != null)
                menu.Items.Add(errorItem);

            menu.Items.Add(dynamicMenuMarker);
            menu.Items.Add(recentMenuItem);
            menu.Items.Add(searchItem);
            menu.Items.Add(randomItem);
            menu.Items.Add(randomAllItem);

            // with a single group, "Edit streams file..." goes at the end of it,
            // whatever its name; otherwise (several, none, unreadable file) here:
            if (errorItem == null && groups.Count == 1)
            {
                ToolStripMenuItem groupEdit = new ToolStripMenuItem(EditItemText);
                groupEdit.Click += OnEditItemClick;
                groups[0].DropDownItems.Add(new ToolStripSeparator());
                groups[0].DropDownItems.Add(groupEdit);
            }
            else
            {
                menu.Items.Add(editItem);
            }

            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(historyMenuItem);
            menu.Items.Add(recordMenuItem);
            menu.Items.Add(sleepMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(optionsMenuItem);
            menu.Items.Add(exitItem);
        }

        private const String EditItemText = "&Edit streams file...";

        /// <summary>
        /// A group (section) from the streams file, as opposed to a station
        /// (stations keep their address in .Tag).
        /// </summary>
        private static Boolean IsGroup(ToolStripMenuItem item)
        {
            return item != null && !(item.Tag is Uri);
        }

        /// <summary>
        /// Put a checkmark on the current stream, and on the submenus
        /// that lead to it, so it's easy to see what's selected.
        /// </summary>
        private void MenuMarkCurrentStream()
        {
            PlayerStream current = player.Source;

            foreach (ToolStripItem item in notifyIcon.ContextMenuStrip.Items)
            {
                if (item == dynamicMenuMarker)
                    break;

                ToolStripMenuItem menuItem = item as ToolStripMenuItem;
                if (menuItem != null)
                    MenuMarkCurrentStream(menuItem, current);
            }
        }

        /// <summary>
        /// Check the current stream inside the lists (recursively); the groups
        /// themselves get no checkmark, only their arrow.
        /// A stream listed more than once (e.g. also in Favorites) is marked everywhere.
        /// </summary>
        private void MenuMarkCurrentStream(ToolStripMenuItem item, PlayerStream current)
        {
            if (IsGroup(item))
            {
                foreach (ToolStripItem child in item.DropDownItems)
                {
                    ToolStripMenuItem childItem = child as ToolStripMenuItem;
                    if (childItem != null)
                        MenuMarkCurrentStream(childItem, current);
                }
                return;
            }

            Uri uri = (Uri) item.Tag;
            // by address: the same station may have another name in Favorites
            item.Checked = current != null && uri == current.Uri;
        }

        /// <summary>
        /// When the menu is about to be opened, reload from the streams file
        /// and update the renderer colors when needed.
        /// </summary>
        private void OnMenuOpening(Object sender, CancelEventArgs e)
        {
            // get the mouse position *before* doing anything
            // because it can move while we are reloading the menu:
            Point position = Util.MousePosition;

            // suspend/resume layout before/after reloading:
            notifyIcon.ContextMenuStrip.SuspendLayout();

            if (streamsFileLoader.MustReload())
            {
                MenuUpdate();
            }

            toolStripRenderer.UpdateColors();
            ThemeUpdate();
            MenuMarkCurrentStream();
            MenuUpdateStates();
            ExtrasMenuUpdate();
            PlayerPanelUpdate();

            notifyIcon.ContextMenuStrip.ResumeLayout();
            PlayerPanelFitWidth();    // measures the menu: after resuming its layout
            e.Cancel = false;
            notifyIcon.ShowContextMenuStrip(position);
        }

        ///
        /// Now playing
        ///

        /// <summary>
        /// The stream announced a new track: show it on top of the menu
        /// and, when enabled, in a small notification over the tray.
        /// </summary>
        private void OnPlayerTitleChanged(Object sender, EventArgs e)
        {
            String title = player.Title;
            PlayerPanelRefresh();

            if (title == null)
                return;

            HistoryAdd(title, player.Source);

            if (optionsEnableTrackNotificationsItem.Checked && player.Source != null)
            {
                notifyIcon.ShowBalloonTip(5000, player.Source.Name, title, ToolTipIcon.None);
            }
        }

        /// <summary>
        /// The player block on top of the menu: station, track, play/stop,
        /// favorite star and mute, as they are now.
        /// </summary>
        private void PlayerPanelUpdate()
        {
            PlayerStream source = player.Source;

            Boolean favorite = false;
            try
            {
                favorite = source != null && StreamsFileWriter.ContainsInSection(streamsFilepath, FavoritesSection, source.Uri);
            }
            catch (Exception)
            {
            }

            playerPanel.SetState(
                (source != null) ? source.Name : null,
                player.Title,
                !player.IsIdle,
                favorite,
                player.IsMuted
            );
        }

        /// <summary>
        /// Update the player block when the menu is open
        /// (it is updated anyway each time the menu opens).
        /// </summary>
        private void PlayerPanelRefresh()
        {
            if (notifyIcon.ContextMenuStrip.Visible)
                PlayerPanelUpdate();
        }

        /// <summary>
        /// Keyboard for the player block, which has no menu mnemonics:
        /// Ctrl+P play/stop, Ctrl+M mute, Ctrl+F favorite,
        /// Ctrl+C copy the track, Ctrl+Plus / Ctrl+Minus volume.
        /// </summary>
        private void OnMenuKeyDown(Object sender, KeyEventArgs e)
        {
            // (Shift allowed: "+" needs it on many layouts)
            if (!e.Control || e.Alt)
                return;

            Button button = null;
            switch (e.KeyCode)
            {
                case Keys.P: button = playerPanel.PlayButton; break;
                case Keys.M: button = playerPanel.MuteButton; break;
                case Keys.F: button = playerPanel.StarButton; break;

                case Keys.C:
                    OnNowPlayingItemClick(sender, EventArgs.Empty);
                    break;

                case Keys.Oemplus:
                case Keys.Add:
                    VolumeChangeBy(volumeStep);
                    break;

                case Keys.OemMinus:
                case Keys.Subtract:
                    VolumeChangeBy(-volumeStep);
                    break;

                default:
                    return;
            }

            if (button != null && button.Enabled)
                button.PerformClick();

            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        /// <summary>
        /// The player block spans the whole menu width.
        /// </summary>
        private void PlayerPanelFitWidth()
        {
            ContextMenuStrip menu = notifyIcon.ContextMenuStrip;

            // stations outside any section sit in the main menu itself,
            // the playing one needs room for its checkmark:
            Boolean rootStations = false;
            foreach (ToolStripItem item in menu.Items)
            {
                if (item.Tag is Uri)
                    rootStations = true;
            }
            menu.ShowCheckMargin = rootStations;

            // how wide the menu is for its other items:
            playerPanel.FitWidth(0);
            menu.PerformLayout();
            Int32 itemsWidth = menu.Width;

            // what the menu adds around the block (block wider than the items here):
            playerPanel.FitWidth(itemsWidth);
            menu.PerformLayout();
            Int32 around = menu.Width - playerPanel.Width;

            playerPanel.FitWidth(itemsWidth - around);
            menu.PerformLayout();
        }

        /// <summary>
        /// The track line clicked, copy the track title to the clipboard.
        /// </summary>
        private void OnNowPlayingItemClick(Object sender, EventArgs e)
        {
            if (player.Title == null)
                return;

            try
            {
                Clipboard.SetText(player.Title);
                playerPanel.ShowCopied();
            }
            catch (Exception)
            {
                // clipboard busy, not worth an error message
            }
        }

        ///
        /// Volume updating
        ///

        /// <summary>
        /// Mouse wheel over the tray icon: one step per notch.
        /// </summary>
        private void OnTrayIconWheel(Int32 notches)
        {
            VolumeChangeBy(volumeStep * notches);
        }

        /// <summary>
        /// Move the volume by some percent and show it on the tray icon.
        /// </summary>
        private void VolumeChangeBy(Int32 percent)
        {
            VolumeSlider bar = playerPanel.VolumeBar;
            bar.Value = Math.Max(bar.Minimum, Math.Min(bar.Maximum, bar.Value + percent));
            player.ShowVolumeIcon();
        }

        /// <summary>
        /// Update the volume label
        /// and send the current value to the player.
        /// </summary>
        private void VolumeUpdate()
        {
            Double current = (Double) playerPanel.VolumeBar.Value;
            Double maximum = playerPanel.VolumeBar.Maximum;

            Double volume = current / maximum;
            Double percent = volume * 100;

            playerPanel.SetPercent((Int32) Math.Round(percent));
            player.Volume = volume;
        }

        ///
        /// Multimedia keys hook
        ///

        /// <summary>
        /// Start the multimedia keys hook.
        /// </summary>
        private void MultimediaKeysHook()
        {
            try
            {
                KeyboardHook.Hooker.Hook();
                optionsEnableMultimediaKeysItem.Checked = true;
            }
            catch (KeyboardHookException exception)
            {
                optionsEnableMultimediaKeysItem.Checked = KeyboardHook.Hooker.IsHooked;

                String text = exception.Message;
                String caption = "Error hooking multimedia keys";
                MessageBox.Show(text, caption, MessageBoxButtons.OK);
            }
        }

        /// <summary>
        /// Stop the multimedia keys hook.
        /// </summary>
        /// <param name="quiet">Ignore exceptions instead of showing a message.</param>
        private void MultimediaKeysUnhook(Boolean quiet = false)
        {
            try
            {
                KeyboardHook.Hooker.Unhook();
                optionsEnableMultimediaKeysItem.Checked = false;
            }
            catch (KeyboardHookException exception)
            {
                optionsEnableMultimediaKeysItem.Checked = KeyboardHook.Hooker.IsHooked;

                if (!quiet)
                {
                    String text = exception.Message;
                    String caption = "Error unhooking multimedia keys";
                    MessageBox.Show(text, caption, MessageBoxButtons.OK);
                }
            }
        }

        ///
        /// Events: icon
        ///

        /// <summary>
        /// Toggle play with the left mouse button.
        /// When no stream has been selected, show the context menu instead.
        /// </summary>
        private void OnIconLeftMouseClick()
        {
            if (player.Source == null)
            {
                notifyIcon.ShowContextMenuStrip(Util.MousePosition);
            }
            else
            {
                player.TogglePlay();
            }
        }

        /// <summary>
        /// Toggle mute with the wheel button.
        /// When not playing, show the context menu instead.
        /// </summary>
        private void OnIconMiddleMouseClick()
        {
            if (player.IsIdle)
            {
                notifyIcon.ShowContextMenuStrip(Util.MousePosition);
            }
            else
            {
                player.ToggleMute();
            }
        }

        /// <summary>
        /// Allow control via mouse.
        /// </summary>
        private void OnIconMouseClick(Object sender, MouseEventArgs e)
        {
            switch (e.Button)
            {
                case MouseButtons.Left:
                    OnIconLeftMouseClick();
                    break;

                case MouseButtons.Middle:
                    OnIconMiddleMouseClick();
                    break;

                case MouseButtons.Right:
                case MouseButtons.XButton1:
                case MouseButtons.XButton2:
                    break;
            }
        }

        ///
        /// Events: multimedia keys
        ///

        private void OnHotkeyDown(Object sender, KeyboardHookEventArgs e)
        {
            switch (e.Name)
            {
                case "Toggle Play":
                {
                    player.TogglePlay();
                    break;
                }
                case "Stop":
                {
                    player.Stop();
                    break;
                }
                case "Toggle Mute":
                {
                    player.ToggleMute();
                    break;
                }
                case "Volume Up":
                {
                    VolumeChangeBy(volumeStep);
                    break;
                }
                case "Volume Down":
                {
                    VolumeChangeBy(-volumeStep);
                    break;
                }
            }

            // the menu may be open meanwhile:
            PlayerPanelRefresh();
        }

        ///
        /// Events: menu
        ///

        /// <summary>
        /// Stream clicked, play it.
        /// </summary>
        private void OnStreamItemClick(Object sender, EventArgs e)
        {
            ToolStripMenuItem item = (ToolStripMenuItem) sender;
            PlayerStream stream = new PlayerStream(item.Text, (Uri) item.Tag);

            RecentAdd(stream);
            player.Play(stream);
        }

        /// <summary>
        /// Opening error clicked, show details.
        /// </summary>
        private void OnErrorOpenItemClick(Object sender, EventArgs e)
        {
            ToolStripMenuItem item = (ToolStripMenuItem) sender;
            Exception exception = (Exception) item.Tag;

            String text = exception.Message;
            String caption = "Error opening streams file";
            MessageBox.Show(text, caption, MessageBoxButtons.OK);
        }

        /// <summary>
        /// Reading error clicked, show details. Suggest editing.
        /// </summary>
        private void OnErrorReadItemClick(Object sender, EventArgs e)
        {
            ToolStripMenuItem item = (ToolStripMenuItem) sender;
            StreamsFileReadError exception = (StreamsFileReadError) item.Tag;

            String text = String.Format(
                "{0} \n" +
                "Error at line {1}: {2} \n\n" +
                "{3} \n\n" +
                "Do you want to open the streams file now?",
                exception.FilePath,
                exception.LineNumber,
                exception.Message,
                exception.Line
            );

            String caption = "Error reading streams file";
            if (Util.MessageBoxYesNo(text, caption))
            {
                StreamsFileOpen();
            }
        }

        /// <summary>
        /// Edit clicked, open the streams file.
        /// </summary>
        private void OnEditItemClick(Object sender, EventArgs e)
        {
            StreamsFileOpen();
        }

        /// <summary>
        /// Search clicked, open the station search window
        /// (or bring it to the front when it's already open).
        /// </summary>
        private void OnSearchItemClick(Object sender, EventArgs e)
        {
            if (searchDialog == null || searchDialog.IsDisposed)
            {
                searchDialog = new SearchDialog(streamsFilepath);
                searchDialog.PlayRequested += (name, uri) =>
                {
                    PlayerStream found = new PlayerStream(name, uri);
                    RecentAdd(found);
                    player.Play(found);
                };
                searchDialog.FormClosed += (s, args) => searchDialog = null;
                Theme.Apply(searchDialog);
                searchDialog.HandleCreated += (s, args) => Theme.ApplyTitleBar((Form) s);
                searchDialog.Show();
            }

            if (searchDialog.WindowState == FormWindowState.Minimized)
                searchDialog.WindowState = FormWindowState.Normal;

            searchDialog.Activate();
        }

        /// <summary>
        /// Volume changed, update label and send new value to the player.
        /// </summary>
        private void OnVolumeTrackBarChanged(Object sender, EventArgs e)
        {
            VolumeUpdate();
        }

        /// <summary>
        /// Multimedia keys clicked, toggle on or off.
        /// </summary>
        private void OnEnableMultimediaKeysItemClicked(Object sender, EventArgs e)
        {
            if (optionsEnableMultimediaKeysItem.Checked)
            {
                MultimediaKeysUnhook();
            }
            else
            {
                MultimediaKeysHook();
            }
        }

        /// <summary>
        /// Exit clicked, stop playing, save settings, hide icon and exit.
        /// </summary>
        private void OnExitItemClick(Object sender, EventArgs e)
        {
            Exit();
        }

        /// <summary>
        /// Stop playing, save settings, hide icon and exit.
        /// </summary>
        private void Exit()
        {
            // the station that was playing stays the last one:
            // stopping must not be what gets saved
            SettingsAutoSaveStop();
            updateCheckTimer.Stop();
            player.Stop();

            if (trayIconWheel != null)
                trayIconWheel.Dispose();

            SettingsCollect();
            SettingsSave();

            // unhook, but don't be annoying with error messages on shutdown:
            if (optionsEnableMultimediaKeysItem.Checked)
            {
                MultimediaKeysUnhook(true);
            }

            notifyIcon.Visible = false;
            Application.Exit();
        }
    }
}

