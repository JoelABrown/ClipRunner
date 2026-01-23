////using System;
////using System.Collections.Generic;
////using System.Text;
////using System.Windows;

////namespace Mooseware.ClipRunner
////{
////    /// <summary>
////    /// Application settings structure
////    /// </summary>
////    public class LocalConfiguration : SettingsManager<LocalConfiguration>
////    {
////        /// <summary>
////        /// Number of seconds prior to the end of a clip at which to switch the visual properties of tht countdown to "warning" mode
////        /// </summary>
////        public int CountdownWarning { get; set; }
////        /// <summary>
////        /// IP Address of the ATEM switcher being controlled
////        /// </summary>
////        public string AtemIpAddress { get; set; } = "192.168.0.240";
////        /// <summary>
////        /// Short name used to identify the ATEM input for the first (camera) input
////        /// </summary>
////        public string Input1Name { get; set; } = "CAM1";
////        /// <summary>
////        /// Short name used to identify the ATEM input for the second (camera) input
////        /// </summary>
////        public string Input2Name { get; set; } = "CAM2";
////        /// <summary>
////        /// Short name used to identify the ATEM input for the first Media Player
////        /// </summary>
////        public string InputMP1Name { get; set; } = "MP1Fill";
////        /// <summary>
////        /// Short name used to identify the ATEM input for the second Media Player
////        /// </summary>
////        public string InputMP2Name { get; set; } = "MP2Fill";
////        /// <summary>
////        /// Short name used to identify the ATEM input for the video clip playback
////        /// </summary>
////        public string InputClipName { get; set; } = "Cam6";
////        /// <summary>
////        /// Number of seconds to delay the countdown timer to allow for VLC playback launch latency
////        /// </summary>
////        public double SpoolupDelay { get; set; }
////        /// <summary>
////        /// Whether or not to cue the next video automatically at the end of a video clip
////        /// </summary>
////        public bool CueNextVideo { get; set; }
////        /// <summary>
////        /// Whether or not to preview clips in the Preview Window as opposed to the main Viewer window
////        /// </summary>
////        public bool UsePreviewWindow { get; set; }
////        /// <summary>
////        /// Whether or not to overlay status information (cued, next) on the previewed clip in the Preview Window
////        /// </summary>
////        public bool PreviewShowStatus { get; set; }
////        /// <summary>
////        /// Whether or not to overlay video file information on the previewed clip in the Preview Window
////        /// </summary>
////        public bool PreviewShowFile { get; set; }
////        /// <summary>
////        /// Whether or not to overlay video file statistics and playback handling information over the previewed clip in the Preview Window 
////        /// </summary>
////        public bool PreviewShowDetails { get; set; }
////        /// <summary>
////        /// Full path and filespec of the most recently saved playlist file. Used for reloading the last playlist on startup.
////        /// </summary>
////        public string MruPlaylistFilespec { get; set; } = string.Empty;
////        /// <summary>
////        /// Whether or not to load the most recently saved playlist file at application start (assuming one is available)
////        /// </summary>
////        public bool LoadMruPlaylistAtStart { get; set; }
////        /// <summary>
////        /// Whether or not to load the last position of windows the next time the application starts
////        /// </summary>
////        public bool RestoreWindowPositionAtStart { get; set; }
////        /// <summary>
////        /// The location of the top of the MainWindow, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double MainWindowTop { get; set; }
////        /// <summary>
////        /// The location of the left side of the MainWindow, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double MainWindowLeft { get; set; }
////        /// <summary>
////        /// The vertical size of the MainWindow, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double MainWindowHeight { get; set; }

////        // Note: MainWindow Width is constrained, so no need to manage this.

////        /// <summary>
////        /// The location of the top of the PreviewViewer window, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double PreviewWindowTop { get; set; }
////        /// <summary>
////        /// The location of the left side of the PreviewViewer window, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double PreviewWindowLeft { get; set; }
////        /// <summary>
////        /// The vertical size of the PreviewViewer window, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double PreviewWindowHeight { get; set; }
////        /// <summary>
////        /// The horizontal size of the PreviewViewer window, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double PreviewWindowWidth { get; set; }
////        /// <summary>
////        /// The window state (restored, maximized, minimized) of the PreviewViewer window.
////        /// </summary>
////        public WindowState PreviewWindowState { get; set; }

////        /// <summary>
////        /// The location of the top of the Viewer window, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double ViewerWindowTop { get; set; }
////        /// <summary>
////        /// The location of the left side of the Viewer window, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double ViewerWindowLeft { get; set; }
////        /// <summary>
////        /// The vertical size of the Viewer window, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double ViewerWindowHeight { get; set; }
////        /// <summary>
////        /// The horizontal size of the Viewer window, for restoring on startup, if that is the configuration
////        /// </summary>
////        public double ViewerWindowWidth { get; set; }
////        /// <summary>
////        /// The window state (restored, maximized, minimized) of the Viewer window.
////        /// </summary>
////        public WindowState ViewerWindowState { get; set; }
////    }
////}
