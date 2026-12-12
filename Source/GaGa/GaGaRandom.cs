// GaGa.
// A simple radio player running on the Windows notification area.


using System;
using System.Collections.Generic;
using System.Windows.Forms;

using GaGa.NotifyIconPlayer;


namespace GaGa
{
    internal partial class GaGa
    {
        private readonly Random random = new Random();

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
    }
}
