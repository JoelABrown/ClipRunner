using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Media;

namespace Mooseware.ClipRunner.Themes.Styles
{
    internal static class AppResources
    {
        internal enum StaticResource
        {
            BrightForegroundBrush,
            CountdownNormalBackgroundBrush,
            CountdownNormalBackgroundBorderBrush,
            CountdownWarningBrush,
            CountdownWarningBackgroundBrush,
            CountdownWarningBackgroundBorderBrush,
            CuedBackgroundBrush,
            CuedBackgroundBorderBrush,
            CuedContrastBrush,
            CuedMainBrush,
            PlayingBackgroundBrush,
            PlayingBackgroundBorderBrush,
            PlayingMainBrush,
            PlayingContrastBrush,
            DisabledMainBrush,
            DisabledContrastBrush
        }

        internal static Brush? DefinedColour(StaticResource colour)
        {
            // NOTE: This relies on the Enum name being the same as the StaticResource x:Key
            return Application.Current.Resources[colour.ToString()] as Brush;
        }  
    }
}
