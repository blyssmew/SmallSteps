// Copyright (C) 2026 blyssmew - Licensed under the GNU GPL v3.
// See the LICENSE file in the project root for full license details.

namespace SmallSteps.Tests.DesktopTest;

using System;
using Avalonia;
using SmallSteps.Desktop;

/// <summary>
/// Initializes Avalonia once so tests that load compiled XAML resources have the same
/// platform services and asset loader as the running desktop application.
/// </summary>
internal static class AvaloniaTestApplication
{
    private static Application? _application;

    public static Application Instance
    {
        get
        {
            if (_application is not null)
            {
                return _application;
            }

            AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .SetupWithoutStarting();

            _application = Application.Current
                ?? throw new InvalidOperationException("Avalonia did not initialize the application.");

            return _application;
        }
    }
}
