using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    // RichTextBox with dark-mode scrollbars, for the output log.
    public class darkRichTextBox : RichTextBox
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode, EntryPoint = "SetWindowTheme")]
        private static extern int setWindowTheme(IntPtr hwnd, string app, string id);

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            setWindowTheme(Handle, "DarkMode_Explorer", null);
            // Text set before the control had a window can come out in the default black
            if (TextLength == 0) return;
            SelectAll();
            SelectionColor = ForeColor;
            Select(0, 0);
        }
    }
}
