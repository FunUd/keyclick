using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace KeyClick.AutomationHost.Uia;

internal static class RightClickInvoker
{
    private const uint InputMouse = 0;
    private const uint MouseEventRightDown = 0x0008;
    private const uint MouseEventRightUp = 0x0010;

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, [In] Input[] inputs, int inputSize);

    public static void Invoke(AutomationElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        Point target = GetTargetPoint(element.GetClickablePoint());
        if (!GetCursorPos(out Point original))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not read the current cursor position.");
        }

        if (!SetCursorPos(target.X, target.Y))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not move the cursor to the target element.");
        }

        try
        {
            Input[] click =
            [
                CreateMouseInput(MouseEventRightDown),
                CreateMouseInput(MouseEventRightUp)
            ];
            uint sent = SendInput((uint)click.Length, click, Marshal.SizeOf<Input>());
            if (sent != click.Length)
            {
                if (sent > 0)
                {
                    _ = SendInput(1, [CreateMouseInput(MouseEventRightUp)], Marshal.SizeOf<Input>());
                }

                throw new Win32Exception(
                    Marshal.GetLastWin32Error(),
                    "Windows did not accept the complete right-click input sequence.");
            }
        }
        finally
        {
            if (!SetCursorPos(original.X, original.Y))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not restore the cursor position.");
            }
        }
    }

    private static Point GetTargetPoint(System.Windows.Point point)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y) ||
            point.X < int.MinValue || point.X > int.MaxValue ||
            point.Y < int.MinValue || point.Y > int.MaxValue)
        {
            throw new InvalidOperationException("The target element has no valid clickable point.");
        }

        return new Point
        {
            X = (int)Math.Round(point.X),
            Y = (int)Math.Round(point.Y)
        };
    }

    private static Input CreateMouseInput(uint flags) =>
        new()
        {
            Type = InputMouse,
            Data = new InputUnion
            {
                Mouse = new MouseInput { Flags = flags }
            }
        };
}
