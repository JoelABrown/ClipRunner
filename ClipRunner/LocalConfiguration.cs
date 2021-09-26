using System;
using System.Collections.Generic;
using System.Text;

namespace Mooseware.ClipRunner
{
    public class LocalConfiguration : SettingsManager<LocalConfiguration>
    {
        public string VlcBaseUri { get; set; }
        public string VlcApiCreds { get; set; }
        public double VlcCountdownDelay { get; set; }
        public int CountdownWarning { get; set; }
        public string AtemIpAddress { get; set; }
        public string Input1Name { get; set; }
        public string Input2Name { get; set; }
        public string InputMP1Name { get; set; }
        public string InputMP2Name { get; set; }
        public string InputClipName { get; set; }
        public double SpoolupDelay { get; set; }
        public bool CueNextVideo { get; set; }
        public bool UsePreviewWindow { get; set; }
        public bool PreviewShowStatus { get; set; }
        public bool PreviewShowFile { get; set; }
        public bool PreviewShowDetails { get; set; }

        //public LocalSettings()
        //{
        //    Load();
        //}

        //public new void Load()
        //{
        //    base..Load();
        //}

        //public new void Save()
        //{
        //    SettingsManager<LocalSettings>.Save();
        //}
    }
}
