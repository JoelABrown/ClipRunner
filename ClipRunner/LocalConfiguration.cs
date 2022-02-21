using System;
using System.Collections.Generic;
using System.Text;

namespace Mooseware.ClipRunner
{
    /// <summary>
    /// Application settings structure
    /// </summary>
    public class LocalConfiguration : SettingsManager<LocalConfiguration>
    {
        /// <summary>
        /// Number of seconds prior to the end of a clip at which to switch the visual properties of tht countdown to "warning" mode
        /// </summary>
        public int CountdownWarning { get; set; }
        /// <summary>
        /// IP Address of the ATEM switcher being controlled
        /// </summary>
        public string AtemIpAddress { get; set; }
        /// <summary>
        /// Short name used to identify the ATEM input for the first (camera) input
        /// </summary>
        public string Input1Name { get; set; }
        /// <summary>
        /// Short name used to identify the ATEM input for the second (camera) input
        /// </summary>
        public string Input2Name { get; set; }
        /// <summary>
        /// Short name used to identify the ATEM input for the first Media Player
        /// </summary>
        public string InputMP1Name { get; set; }
        /// <summary>
        /// Short name used to identify the ATEM input for the second Media Player
        /// </summary>
        public string InputMP2Name { get; set; }
        /// <summary>
        /// Short name used to identify the ATEM input for the video clip playback
        /// </summary>
        public string InputClipName { get; set; }
        /// <summary>
        /// Number of seconds to delay the countdown timer to allow for VLC playback launch latency
        /// </summary>
        public double SpoolupDelay { get; set; }
        /// <summary>
        /// Whether or not to cue the next video automatically at the end of a video clip
        /// </summary>
        public bool CueNextVideo { get; set; }
        /// <summary>
        /// Whether or not to preview clips in the Preview Window as opposed to the main Viewer window
        /// </summary>
        public bool UsePreviewWindow { get; set; }
        /// <summary>
        /// Whether or not to overlay status information (cued, next) on the previewed clip in the Preview Window
        /// </summary>
        public bool PreviewShowStatus { get; set; }
        /// <summary>
        /// Whether or not to overlay video file information on the previewed clip in the Preview Window
        /// </summary>
        public bool PreviewShowFile { get; set; }
        /// <summary>
        /// Whether or not to overlay video file statistics and playback handling information over the previewed clip in the Preview Window 
        /// </summary>
        public bool PreviewShowDetails { get; set; }
        /// <summary>
        /// Full path and filespec of the most recently saved playlist file. Used for reloading the last playlist on startup.
        /// </summary>
        public string MruPlaylistFilespec { get; set; }
        /// <summary>
        /// Whether or not to load the most recently saved playlist file at application start (assuming one is available)
        /// </summary>
        public bool LoadMruPlaylistAtStart { get; set; }
    }
}
