using System;
using System.Runtime.InteropServices;

namespace Kirurobo
{
    internal static class DwmApi
    {
        [StructLayout(LayoutKind.Sequential)]
        public sealed class Margins
        {
            public int cxLeftWidth;
            public int cxRightWidth;
            public int cyTopHeight;
            public int cyBottomHeight;

            public Margins(int left, int top, int right, int bottom)
            {
                cxLeftWidth = left;
                cyTopHeight = top;
                cxRightWidth = right;
                cyBottomHeight = bottom;
            }
        }

        [DllImport("dwmapi.dll", PreserveSig = false)]
        private static extern void DwmExtendFrameIntoClientArea(IntPtr hWnd, Margins margins);

        [DllImport("dwmapi.dll")]
        private static extern int DwmIsCompositionEnabled(out bool enabled);

        public static void ExtendIntoClientAll(IntPtr hWnd)
        {
            DwmExtendFrameIntoClientArea(hWnd, new Margins(-1, -1, -1, -1));
        }

        public static void DisableExtendIntoClient(IntPtr hWnd)
        {
            DwmExtendFrameIntoClientArea(hWnd, new Margins(0, 0, 0, 0));
        }

        public static bool IsCompositionEnabled()
        {
            try
            {
                bool enabled;
                int hr = DwmIsCompositionEnabled(out enabled);
                return hr == 0 && enabled;
            }
            catch
            {
                return false;
            }
        }
    }
}
