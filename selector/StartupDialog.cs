using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace KillNetSelector
{
    // Unity has not started its frame loop yet. A modal Win32 dialog supplies the message
    // pump, keyboard navigation and real buttons on both Windows and Proton.
    internal static class StartupDialog
    {
        private const int FirstButton = 100;
        internal const int Width = 396, Left = 18, ButtonHeight = 38, ButtonWidth = Width - 2 * Left;
        internal const int SkipWidth = 192, SkipHeight = 22;
        private const int ButtonTop = 89, ButtonStep = 44;
        internal static int Height(int count) => ButtonTop + count * ButtonStep + 26;
        private const int WM_SETCURSOR = 0x20, WM_MOUSEMOVE = 0x200;
        private const int WM_CLOSE = 0x10, WM_ERASEBKGND = 0x14, WM_DRAWITEM = 0x2b, WM_COMMAND = 0x111;

        internal static string Show(string[] options)
        {
            var text = MenuText.ForSystem();
            string[] names = options.Select(Selection.Name).ToArray();
            int height = Height(names.Length);
            byte[] template = Template(names, height, text);
            using var art = new MenuArt(text);
            Exception failure = null;

            IntPtr Handle(IntPtr window, int message, IntPtr wParam, IntPtr lParam)
            {
                try
                {
                    switch (message)
                    {
                        case WM_SETCURSOR:
                            // Native buttons forward this to their parent. Keep hover and Enter in sync.
                            if (wParam != window && GetActiveWindow() == window)
                            {
                                int control = GetDlgCtrlID(wParam);
                                if (control == 2 || control >= FirstButton && control < FirstButton + names.Length)
                                {
                                    if ((lParam.ToInt64() >> 16) == WM_MOUSEMOVE && GetFocus() != wParam)
                                        SetFocus(wParam);
                                    SetCursor(LoadCursorW(IntPtr.Zero, new IntPtr(32649))); // IDC_HAND
                                    return new IntPtr(1);
                                }
                            }
                            return IntPtr.Zero;
                        case WM_ERASEBKGND:
                            GetClientRect(window, out Rect bounds);
                            art.Background(wParam, bounds.Right, bounds.Bottom, height);
                            return new IntPtr(1);
                        case WM_DRAWITEM:
                            var item = Marshal.PtrToStructure<DrawItem>(lParam);
                            int index = item.Id - FirstButton;
                            if (item.Id != 2 && (index < 0 || index >= names.Length)) return IntPtr.Zero;
                            art.Button(item.Dc, item.Bounds.Right, item.Bounds.Bottom, item.Id == 2 ? null : names[index],
                                (item.State & 0x10) != 0, (item.State & 1) != 0);
                            return new IntPtr(1);
                        case WM_COMMAND:
                            if ((wParam.ToInt64() >> 16) != 0) return IntPtr.Zero; // BN_CLICKED
                            int id = (int)(wParam.ToInt64() & 0xffff);
                            if (id == 1) id = GetDlgCtrlID(GetFocus()); // Enter
                            if (id != 2 && (id < FirstButton || id >= FirstButton + names.Length))
                                return IntPtr.Zero;
                            EndDialog(window, new IntPtr(id));
                            return new IntPtr(1);
                        case WM_CLOSE:
                            EndDialog(window, IntPtr.Zero);
                            return new IntPtr(1);
                    }
                }
                catch (Exception error)
                {
                    // Never unwind managed exceptions through the system dialog procedure.
                    failure = error;
                    EndDialog(window, IntPtr.Zero);
                }
                return IntPtr.Zero;
            }

            int choice = DialogBoxIndirectParamW(IntPtr.Zero, template, GetActiveWindow(), Handle, IntPtr.Zero).ToInt32();
            if (choice == -1) throw new Win32Exception(Marshal.GetLastWin32Error());
            if (failure != null) throw failure;
            return choice >= FirstButton && choice < FirstButton + options.Length ? options[choice - FirstButton] : null;
        }

        // DLGTEMPLATE, in dialog units. The system scales the controls with the dialog font.
        private static byte[] Template(string[] names, int height, MenuText text)
        {
            using var stream = new MemoryStream();
            using var w = new BinaryWriter(stream, Encoding.Unicode);
            void Text(string value) => w.Write(Encoding.Unicode.GetBytes(value + "\0"));
            void Box(int x, int y, int width, int h)
            {
                w.Write((short)x); w.Write((short)y); w.Write((short)width); w.Write((short)h);
            }

            w.Write(0x82000840u); // WS_POPUP | WS_CLIPCHILDREN | DS_CENTER | DS_SETFONT
            w.Write(0u);
            w.Write((ushort)(names.Length + 1));
            Box(0, 0, Width, height);
            w.Write(0u); // no menu, default dialog class
            Text(text.Caption);
            w.Write((ushort)9);
            Text("Segoe UI");
            void Button(int id, string label, int x, int y, int width, int h)
            {
                while (stream.Position % 4 != 0) w.Write((byte)0);
                w.Write(0x5001000bu); // WS_CHILD | WS_VISIBLE | WS_TABSTOP | BS_OWNERDRAW
                w.Write(0u);
                Box(x, y, width, h);
                w.Write((ushort)id);
                w.Write((ushort)0xffff);
                w.Write((ushort)0x0080); // system button
                Text(label);
                w.Write((ushort)0);
            }
            for (int i = 0; i < names.Length; i++)
                Button(FirstButton + i, names[i], Left, ButtonTop + i * ButtonStep, ButtonWidth, ButtonHeight);
            Button(2, text.Skip, Width - Left - SkipWidth, height - 28, SkipWidth, SkipHeight);
            return stream.ToArray();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct DrawItem
        {
            public int Type, Id, ItemId, Action, State;
            public IntPtr Window, Dc;
            public Rect Bounds;
            public UIntPtr Data;
        }

        private delegate IntPtr DialogProc(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr DialogBoxIndirectParamW(IntPtr instance, byte[] template, IntPtr owner, DialogProc proc, IntPtr param);
        [DllImport("user32.dll")] private static extern bool EndDialog(IntPtr window, IntPtr result);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect bounds);
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetFocus();
        [DllImport("user32.dll")] private static extern IntPtr SetFocus(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr SetCursor(IntPtr cursor);
        [DllImport("user32.dll", ExactSpelling = true)] private static extern IntPtr LoadCursorW(IntPtr instance, IntPtr resource);
        [DllImport("user32.dll")] private static extern int GetDlgCtrlID(IntPtr window);
    }
}
