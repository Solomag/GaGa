// GaGa.
// A minimal radio player for the Windows Tray.


using System;
using System.Windows.Forms;

using GaGa.Controls;
using GaGa.Search;


namespace GaGa
{
    /// <summary>
    /// Settings are saved as soon as they change, not only on Exit:
    /// GaGa is usually ended by Windows shutting down, a laptop going off,
    /// the task manager or a crash, and then the last station, the volume
    /// and the options used to be lost.
    /// </summary>
    internal partial class GaGa
    {
        // how often to look for changes (only changed settings are written):
        private const Int32 SettingsSaveInterval = 2000;

        private Timer settingsSaveTimer;
        private SessionEndWindow sessionEndWindow;

        // what is on disk now, to write only when something changed:
        private Byte[] settingsSaved;

        // the last background save failed: don't keep showing errors
        private Boolean settingsSaveFailed;

        // Exit saves by itself (after stopping the player)
        private Boolean settingsAutoSaveStopped;

        /// <summary>
        /// Start saving changes in the background. Call once everything is set up.
        /// </summary>
        private void SettingsAutoSaveInit()
        {
            settingsSaveTimer = new Timer(container);
            settingsSaveTimer.Interval = SettingsSaveInterval;
            settingsSaveTimer.Tick += (s, e) => SettingsSaveIfChanged();
            settingsSaveTimer.Start();

            // a new station is saved right away:
            player.StateChanged += (s, e) => SettingsSaveIfChanged();

            // Windows shutting down or logging off:
            sessionEndWindow = new SessionEndWindow(SettingsSaveIfChanged);
        }

        private void SettingsAutoSaveStop()
        {
            settingsAutoSaveStopped = true;

            if (settingsSaveTimer != null)
                settingsSaveTimer.Stop();

            if (sessionEndWindow != null)
            {
                sessionEndWindow.DestroyHandle();
                sessionEndWindow = null;
            }
        }

        /// <summary>
        /// Copy the current state of the menu and the player into the settings.
        /// </summary>
        private void SettingsCollect()
        {
            settings.LastVolumePercent = playerPanel.VolumeBar.Value;
            settings.LastVolumeTrackBarValue = (playerPanel.VolumeBar.Value + 2) / 5;
            settings.LastPlayerStream = player.Source;
            settings.OptionsEnableAutoPlayChecked = optionsEnableAutoPlayItem.Checked;
            settings.OptionsEnableMultimediaKeysChecked = optionsEnableMultimediaKeysItem.Checked;
            settings.OptionsEnableTrackNotificationsChecked = optionsEnableTrackNotificationsItem.Checked;
            settings.OptionsCheckForUpdatesChecked = optionsCheckUpdatesItem.Checked;
            settings.OptionsTheme = (Int32) Theme.Mode;
            settings.RecordingKeepRawAac = !recordM4aItem.Checked;
            settings.VolumeStep = volumeStep;
            settings.SearchMode = SearchDialog.LastMode;
            settings.SearchCountry = SearchDialog.LastCountry;
            settings.SearchWindowWidth = SearchDialog.LastSize.Width;
            settings.SearchWindowHeight = SearchDialog.LastSize.Height;
            ExtrasSave();
        }

        /// <summary>
        /// Save the settings when they differ from what was saved last.
        /// Errors are not shown here (this runs every few seconds);
        /// Exit reports them.
        /// </summary>
        private void SettingsSaveIfChanged()
        {
            if (settingsAutoSaveStopped)
                return;

            try
            {
                SettingsCollect();
                Byte[] data = Util.SerializeToBytes(settings);

                if (settingsSaved != null && !settingsSaveFailed && SameBytes(data, settingsSaved))
                    return;

                Util.WriteAtomic(settingsFilepath, data);
                settingsSaved = data;
                settingsSaveFailed = false;
            }
            catch (Exception)
            {
                // read-only folder, disk full...: try again next time
                settingsSaveFailed = true;
            }
        }

        private static Boolean SameBytes(Byte[] a, Byte[] b)
        {
            if (a.Length != b.Length)
                return false;

            for (Int32 i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                    return false;
            }
            return true;
        }

        /// <summary>
        /// A hidden window that hears Windows ending the session
        /// (message-only windows don't get these broadcasts).
        /// </summary>
        private class SessionEndWindow : NativeWindow
        {
            private const Int32 WM_QUERYENDSESSION = 0x0011;
            private const Int32 WM_ENDSESSION = 0x0016;

            private readonly Action onEnding;

            public SessionEndWindow(Action onEnding)
            {
                this.onEnding = onEnding;
                CreateHandle(new CreateParams());
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_QUERYENDSESSION || (m.Msg == WM_ENDSESSION && m.WParam != IntPtr.Zero))
                {
                    try
                    {
                        onEnding();
                    }
                    catch (Exception)
                    {
                        // never hold up the shutdown
                    }
                }

                base.WndProc(ref m);
            }
        }
    }
}
