
// GaGa.
// A minimal radio player for the Windows Tray.


using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Formatters.Binary;
using System.Windows.Forms;


namespace GaGa
{
    internal static class Util
    {
        ///
        /// IO
        ///

        /// <summary>
        /// Serialize an object to a binary file.
        /// </summary>
        /// <param name="value">Object to serialize.</param>
        /// <param name="filepath">Destination path.</param>
        public static void Serialize(Object value, String filepath)
        {
            WriteAtomic(filepath, SerializeToBytes(value));
        }

        /// <summary>
        /// Serialize an object to memory (to compare with what was saved last).
        /// </summary>
        public static Byte[] SerializeToBytes(Object value)
        {
            BinaryFormatter formatter = new BinaryFormatter();
            using (MemoryStream memory = new MemoryStream())
            {
                formatter.Serialize(memory, value);
                return memory.ToArray();
            }
        }

        /// <summary>
        /// Write a file so that it is either the old or the new one, never half of it,
        /// even when Windows shuts down or the process is killed meanwhile:
        /// write a temporary file next to it, flush it to disk, then swap them.
        /// </summary>
        public static void WriteAtomic(String filepath, Byte[] data)
        {
            String temporary = filepath + ".tmp";

            using (FileStream fs = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(data, 0, data.Length);
                fs.Flush(true);
            }

            if (!File.Exists(filepath))
            {
                File.Move(temporary, filepath);
                return;
            }

            try
            {
                File.Replace(temporary, filepath, null);
            }
            catch (Exception e)
            {
                if (!(e is IOException) && !(e is UnauthorizedAccessException))
                    throw;

                // some file systems (network shares, FAT) can't replace,
                // and a read-only file can't be replaced: copy over instead
                FileAttributes attributes = File.GetAttributes(filepath);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(filepath, attributes & ~FileAttributes.ReadOnly);

                File.Copy(temporary, filepath, true);
                File.Delete(temporary);
            }
        }

        /// <summary>
        /// Deserialize an object from a binary file.
        /// </summary>
        /// <param name="filepath">File path.</param>
        public static Object Deserialize(String filepath)
        {
            BinaryFormatter formatter = new BinaryFormatter();
            using (FileStream fs = new FileStream(filepath, FileMode.Open, FileAccess.Read))
            {
                return formatter.Deserialize(fs);
            }
        }

        ///
        /// MessageBoxes
        ///

        /// <summary>
        /// Show a MessageBox with Yes and No buttons.
        /// Return true when Yes is clicked, false otherwise.
        /// </summary>
        /// <param name="text">MessageBox text.</param>
        /// <param name="caption">MessageBox caption.</param>
        public static Boolean MessageBoxYesNo(String text, String caption)
        {
            return MessageBox.Show(text, caption, MessageBoxButtons.YesNo) == DialogResult.Yes;
        }

        ///
        /// NotifyIcon extensions
        ///

        /// <summary>
        /// Show the context menu for the icon at the given location.
        /// </summary>
        public static void ShowContextMenuStrip(this NotifyIcon notifyIcon, Point position)
        {
            ContextMenuStrip menu = notifyIcon.ContextMenuStrip;

            // bail out if there is no menu:
            if (menu == null)
                return;

            // we must make it a foreground window
            // otherwise, an icon is shown in the taskbar:
            SetForegroundWindow(new HandleRef(menu, menu.Handle));

            // ContextMenuStrip.Show(x, y) doesn't overlap the taskbar
            // we need "ShowInTaskbar" via reflection:
            MethodInfo mi = typeof(ContextMenuStrip).GetMethod("ShowInTaskbar",
                BindingFlags.Instance | BindingFlags.NonPublic);

            mi.Invoke(menu, new Object[] { position.X, position.Y });
        }

        ///
        /// OS information
        ///

        /// <summary>
        /// Get the path for the directory that contains
        /// the current application executable.
        /// </summary>
        public static String ApplicationFolder
        {
            get
            {
                return Path.GetDirectoryName(Application.ExecutablePath);
            }
        }

        /// <summary>
        /// Get the current mouse position.
        /// </summary>
        public static Point MousePosition
        {
            get
            {
                POINT pt;
                GetCursorPos(out pt);
                return new Point(pt.X, pt.Y);
            }
        }

        ///
        /// Private Windows API declarations
        ///

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public Int32 X;
            public Int32 Y;

            public POINT(Int32 x, Int32 y)
            {
                X = x;
                Y = y;
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern Boolean GetCursorPos(out POINT pt);

        [DllImport("user32.dll", CharSet = CharSet.Auto, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern Boolean SetForegroundWindow(HandleRef hWnd);
    }
}

