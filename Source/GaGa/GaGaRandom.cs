// GaGa.
// A simple radio player running on the Windows notification area.


using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

using GaGa.NotifyIconPlayer;
using GaGa.Search;


namespace GaGa
{
    internal partial class GaGa
    {
        private readonly Random random = new Random();

        // random stations of the whole directory, fetched a batch at a time,
        // one played per click:
        private readonly Queue<RadioStation> randomAllQueue = new Queue<RadioStation>();
        private Boolean randomAllLoading;
        private const Int32 RandomAllBatch = 20;

        /// <summary>
        /// Every station of the streams file, as it is in the menu now
        /// (the items before the recent/search part, submenus included).
        /// </summary>
        private List<ToolStripMenuItem> RandomCandidates()
        {
            List<ToolStripMenuItem> found = new List<ToolStripMenuItem>();

            foreach (ToolStripItem item in notifyIcon.ContextMenuStrip.Items)
            {
                if (item == dynamicMenuMarker)
                    break;

                RandomCollect(item, found);
            }

            return found;
        }

        private static void RandomCollect(ToolStripItem item, List<ToolStripMenuItem> found)
        {
            ToolStripMenuItem menuItem = item as ToolStripMenuItem;
            if (menuItem == null)
                return;

            if (menuItem.Tag is Uri)
                found.Add(menuItem);

            foreach (ToolStripItem child in menuItem.DropDownItems)
                RandomCollect(child, found);
        }

        /// <summary>
        /// Play a random station of the list, another one than the current
        /// when there is a choice. The station is saved like any other.
        /// </summary>
        private void OnRandomItemClick(Object sender, EventArgs e)
        {
            List<ToolStripMenuItem> candidates = RandomCandidates();
            if (candidates.Count == 0)
                return;

            PlayerStream current = player.Source;
            if (current != null && candidates.Count > 1)
            {
                List<ToolStripMenuItem> others = candidates.FindAll(
                    item => !((Uri) item.Tag).Equals(current.Uri));

                if (others.Count > 0)
                    candidates = others;
            }

            ToolStripMenuItem chosen = candidates[random.Next(candidates.Count)];
            PlayerStream stream = new PlayerStream(chosen.Text, (Uri) chosen.Tag);

            RecentAdd(stream);
            player.Play(stream);
        }

        /// <summary>
        /// Play a random station of the whole radio-browser directory.
        /// </summary>
        private void OnRandomAllItemClick(Object sender, EventArgs e)
        {
            if (randomAllQueue.Count > 0)
            {
                RandomAllPlay(randomAllQueue.Dequeue());
                return;
            }

            // a click while asking: the answer plays anyway
            if (randomAllLoading)
                return;

            randomAllLoading = true;
            randomAllItem.Text = "Random station (all radio): asking...";
            ContextMenuStrip ui = notifyIcon.ContextMenuStrip;

            Thread thread = new Thread(() =>
            {
                List<RadioStation> stations = null;
                Exception error = null;

                try
                {
                    stations = RadioBrowser.Random(RandomAllBatch);
                }
                catch (Exception exception)
                {
                    error = exception;
                }

                try
                {
                    ui.BeginInvoke(new Action(() => RandomAllDone(stations, error)));
                }
                catch (Exception)
                {
                    // exiting
                }
            });

            thread.IsBackground = true;
            thread.Start();
        }

        private void RandomAllDone(List<RadioStation> stations, Exception error)
        {
            randomAllLoading = false;
            randomAllItem.Text = "Random station (&all radio)";

            if (stations != null)
            {
                PlayerStream current = player.Source;
                foreach (RadioStation station in stations)
                {
                    if (current == null || !station.StreamUri.Equals(current.Uri))
                        randomAllQueue.Enqueue(station);
                }
            }

            if (randomAllQueue.Count == 0)
            {
                String text = (error != null)
                    ? "Radio directory is unreachable: " + error.Message
                    : "Radio directory returned no stations.";
                notifyIcon.ShowBalloonTip(5000, "Random station", text, ToolTipIcon.Warning);
                return;
            }

            RandomAllPlay(randomAllQueue.Dequeue());
        }

        private void RandomAllPlay(RadioStation station)
        {
            PlayerStream stream = new PlayerStream(station.Name, station.StreamUri);
            RecentAdd(stream);
            player.Play(stream);
            RadioBrowser.CountClick(station.Uuid);
        }
    }
}
