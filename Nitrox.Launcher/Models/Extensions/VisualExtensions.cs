using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Nitrox.Launcher.Models.Design;

namespace Nitrox.Launcher.Models.Extensions;

public static class VisualExtensions
{
    public static void ApplyPlatformWindowStyle(this Window window)
    {
        if (IsDesignMode)
        {
            return;
        }

        if (OperatingSystem.IsLinux())
        {
            // On Linux systems, Avalonia has trouble allowing windows to resize without "decorations". So we enable it in full, but hide the custom titlebar as it'll look bad.
            window.WindowDecorations = WindowDecorations.Full;
            NitroxAttached.SetUseCustomTitleBar(window, false);
        }
        else if (OperatingSystem.IsMacOS())
        {
            // On MacOS, it's uncommon to override the system titlebar
            window.WindowDecorations = WindowDecorations.Full;
            window.ExtendClientAreaToDecorationsHint = false;
            window.ExtendClientAreaTitleBarHeightHint = -1;
            NitroxAttached.SetUseCustomTitleBar(window, false);
        }
        else if (OperatingSystem.IsWindows())
        {
            window.WindowDecorations = WindowDecorations.Full;
            window.ExtendClientAreaToDecorationsHint = true;
            window.ExtendClientAreaTitleBarHeightHint = 28;
            WindowDrawnDecorations.SetTitleBarDecorations(window, TitleBarDecorations.None);
        }
    }

    public static Window? GetWindow(this Visual visual) => TopLevel.GetTopLevel(visual) as Window;
}
