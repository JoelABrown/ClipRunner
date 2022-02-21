using System;
using System.Windows;
using System.Windows.Threading;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// Extension methods of general utility
    /// </summary>
    public static class ExtensionMethods
    {
        // NOTE: Ignore the IDE's advice to make this readonly
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage","IDE0044")]
        private static Action EmptyDelegate = delegate () { };

        /// <summary>
        /// Encourage a refresh of a UI element (e.g. a Label) even though the thread is busy
        /// </summary>
        /// <param name="uiElement"></param>
        public static void Refresh(this UIElement uiElement)
        {
            uiElement.Dispatcher.Invoke(DispatcherPriority.Background, EmptyDelegate);
        }
    }
}
